using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

// Quaker 3D - a tiny Quake-style arena shooter with solo, co-op and PvP over UDP, 24 levels, 3 difficulties.
// No scene setup needed: the bootstrap below builds everything at startup.
public static class QuakerBootstrap
{
    // "Quit to menu" reloads the scene, which is empty and destroys the game object, so the game is rebuilt after every scene load.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Hook()
    {
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += (scene, mode) => Init();
        foreach (var a in System.Environment.GetCommandLineArgs()) if (a == "-touch") QuakerTouch.On = true;      // show the tablet controls on a desktop (layout checks)
#if UNITY_ANDROID
        Application.targetFrameRate = 60; Screen.sleepTimeout = SleepTimeout.NeverSleep;
        // draw at most 800 px tall and let the tablet scale it up: the menus keep their size and the game runs lighter
        int h = Mathf.Min(Screen.height, 800);
        if (h < Screen.height) Screen.SetResolution(Mathf.RoundToInt(Screen.width * (h / (float)Screen.height)), h, true);
#endif
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Init()
    {
        if (Object.FindFirstObjectByType<QuakerGame>() != null) return;
        new GameObject("QuakerGame").AddComponent<QuakerGame>();
    }
}

public enum GameMode : byte { Coop = 0, Pvp = 1, Team = 2 }
public enum NetRole { Offline, Host, Client }
public enum Phase : byte { Playing = 0, Over = 1 }

public class PlayerState
{
    public int id; public string name = "Player";
    public Vector3 pos; public float yaw, pitch;
    public int health = 100, kills, deaths;
    public int[] ammos = new int[Weapons.Count]; public ushort owned;
    public int armor, armorTier = -1;
    public bool alive = true;
    public bool ghost;                          // dedicated server: the host's own stand-in, never alive, never sent to clients
    public bool isBot; public BotBrain brain;     // Team Battle: a computer player the host runs
    public int stance;                          // 0 standing, 1 sitting, 2 lying prone (pos stays where the standing body would be)
    public Vector3 Body => pos + Vector3.down * (stance == 1 ? .35f : stance == 2 ? .65f : 0f);      // where the body really is, for aiming and blasts
    public string lookStr = ""; QuakerLook lookCache; string lookCacheStr; public QuakerLook Look { get { if (lookCache == null || lookCacheStr != lookStr) { lookCache = QuakerLook.Parse(lookStr); lookCacheStr = lookStr; } return lookCache; } }
    public int team, cls, nextCls = 1;          // Team Battle: 0 red / 1 blue, current class, class for the next respawn
    public bool hasFlag, cloak, cloakWant, stealth; public Vector3 stealthPos; public bool Unseen => cloak || stealth;      // stealth: unseen after a spawn until you move or fire
    public float cloakE = 6f, acc; public int avTeam, avCls; public string avLook = "";
    public byte spawnSeq;
    public float respawnAt, lastFire, lastSeen, ignoreInputUntil;
    public int respawnIn;                       // client-side copy for the HUD
    public System.Net.IPEndPoint ep;            // host-side: where this player lives
    public PlayerAvatar avatar;
}

// Core: level, local player, host-side rules. Networking is in QuakerGame.Net.cs, UI in QuakerGame.UI.cs.
public partial class QuakerGame : MonoBehaviour
{
    const float Cell = 4f, WallH = 8f, UY = 8.5f;      // UY = height of the upper floor

    public NetRole role = NetRole.Offline;
    public GameMode mode = GameMode.Coop;
    public Difficulty difficulty = Difficulty.Normal;
    public int level;                           // 0..11
    public bool started;
    public int localId;
    public readonly Dictionary<int, PlayerState> players = new();
    public Phase phase; public int winnerId = -1; float phaseEnd, allDeadSince = -1;
    public readonly List<Enemy> enemies = new();
    readonly List<Pickup> pickups = new();
    readonly List<Vector3> spawns = new();

    string[] map, map2;                       // ground floor and (optional) upper floor
    GameObject levelRoot;
    Transform cam; CharacterController cc;
    float yaw, pitch, vy, nextFire, flash, hurt, nextLog;
    bool bot;
    Material baseMat, wallMat, floorMat, ceilMat;
    readonly Dictionary<int, Material> solidCache = new(), glowCache = new();
    int roofBot = -1; int rbState; float rbT0;
    bool autoClear, showcase, shotOnly, gore, goreDone, giveAll, autoFire, shotTaken, armorShow, pauseMenuTest, gunShow, fireShow, stairBot; float flameT; bool mapAll; int stairView = -1, sbState, closeIdx = -1, nzFrames; float sumMx; float sbStart; int menuShot = -1; int startArmor = -1; int startWeapon = -1; float autoClearAt, showcaseAt;

    string playerName = "Player", joinIp = "127.0.0.1";

    void Start()
    {
        Application.runInBackground = true;                  // a host keeps running (and announcing itself) when you alt-tab away
        QuakerSettings.Load(); nextPage = MenuPage.Main;
        playerName = PlayerPrefs.GetString("q_name", "Player" + Random.Range(10, 99));
        joinIp = PlayerPrefs.GetString("q_ip", joinIp);
        difficulty = (Difficulty)Mathf.Clamp(PlayerPrefs.GetInt("q_diff", 1), 0, 2);
        ParseArgs();
    }

    void ParseArgs()
    {
        var a = System.Environment.GetCommandLineArgs();
        int startLevel = 0;
        for (int i = 0; i < a.Length; i++)
        {
            string s = a[i].ToLowerInvariant();
            if (s == "-name" && i + 1 < a.Length) playerName = a[i + 1];
            else if (s == "-bot") bot = true;
            else if (s == "-autoclear") autoClear = true;
            else if (s == "-giveall") giveAll = true;
            else if (s == "-autofire") autoFire = true;
            else if (s == "-stairbot") stairBot = true;
            else if (s == "-mapmode" && i + 1 < a.Length) { int.TryParse(a[i + 1], out int mm); mapMode = mm; }
            else if (s == "-mapall") mapAll = true;
            else if (s == "-close" && i + 1 < a.Length) int.TryParse(a[i + 1], out closeIdx);
            else if (s == "-stairview" && i + 1 < a.Length) int.TryParse(a[i + 1], out stairView);
            else if (s == "-link" && i + 1 < a.Length) int.TryParse(a[i + 1], out testLink);
            else if (s == "-pausemenu") pauseMenuTest = true;
            else if (s == "-menupage" && i + 1 < a.Length) { int.TryParse(a[i + 1], out menuShot); page = (MenuPage)menuShot; }
            else if (s == "-opttab" && i + 1 < a.Length) int.TryParse(a[i + 1], out optTab);
            else if (s == "-armors") { showcase = true; armorShow = true; }
            else if (s == "-guns") { showcase = true; gunShow = true; }
            else if (s == "-fire") { showcase = true; fireShow = true; }
            else if (s == "-armor" && i + 1 < a.Length) int.TryParse(a[i + 1], out startArmor);
            else if (s == "-weapon" && i + 1 < a.Length) int.TryParse(a[i + 1], out startWeapon);
            else if (s == "-showcase") showcase = true;
            else if (s == "-gore") { showcase = true; gore = true; }
            else if (s == "-bosstest") bossTest = true;
            else if (s == "-genall") genAll = true;
            else if (s == "-savein" && i + 1 < a.Length) { saveTest = float.TryParse(a[i + 1], out saveTestIn); }
            else if (s == "-loadgame") loadGame = true;
            else if (s == "-quitmenu" && i + 1 < a.Length) float.TryParse(a[i + 1], out quitTestAt);
            else if (s == "-class" && i + 1 < a.Length) int.TryParse(a[i + 1], out botClass);
            else if (s == "-tmtest") tmTest = true;
            else if (s == "-rjtest") rjTest = true;
            else if (s == "-aimtest") aimTest = true;
            else if (s == "-roofbot" && i + 1 < a.Length) int.TryParse(a[i + 1], out roofBot);
            else if (s == "-stancetest") stanceTest = true;
            else if (s == "-uniformtest") { stanceTest = true; uniformTest = true; }
            else if (s == "-nobots") noBots = true;
            else if (s == "-padfake") QuakerPad.Fake = true;
            else if (s == "-opttab" && i + 1 < a.Length) int.TryParse(a[i + 1], out optTab);
            else if (s == "-botdebug") botDebug = true;
            else if (s == "-dedicated") { dedicated = true; BeginGame(NetRole.Host, ModeArg(a, i)); }
            else if (s == "-dsshot" && i + 1 < a.Length) float.TryParse(a[i + 1], out dsShot);
            else if (s == "-charpage") page = MenuPage.Character;
            else if (s == "-charlook" && i + 1 < a.Length) { QuakerLook.Mine.female = QuakerLook.Parse(a[i + 1]).female; var q = QuakerLook.Parse(a[i + 1]); var mm = QuakerLook.Mine; mm.skin = q.skin; mm.hairStyle = q.hairStyle; mm.hairCol = q.hairCol; mm.eyeCol = q.eyeCol; mm.f = q.f; }
            else if (s == "-second") secondWindow = true;                     // this copy is the second window of a host-and-join: it does not touch the saved name or IP
            else if (s == "-hostjoin") joinSelf = true;
            else if (s == "-shot") { showcase = true; shotOnly = true; }
            else if (s == "-level" && i + 1 < a.Length) { int.TryParse(a[i + 1], out startLevel); levelGiven = true; }
            else if (s == "-difficulty" && i + 1 < a.Length)
            {
                string d = a[i + 1].ToLowerInvariant();
                difficulty = d.StartsWith("e") ? Difficulty.Easy : d.StartsWith("h") ? Difficulty.Hard : Difficulty.Normal;
            }
        }
        if (!started) level = Mathf.Clamp(startLevel - 1, 0, QuakerLevels.Outdoor);          // level 25 is the Open Field
        for (int i = 0; i < a.Length; i++)
        {
            string s = a[i].ToLowerInvariant();
            if (s == "-solo") { if (loadGame) LoadGame(); else BeginGame(NetRole.Offline, GameMode.Coop); }
            else if (s == "-host") BeginGame(NetRole.Host, ModeArg(a, i));
            else if (s == "-join" && i + 1 < a.Length) { joinIp = a[i + 1]; BeginJoin(); }
        }
    }

    // ---------------------------------------------------------------- start / stop
    void BeginGame(NetRole r, GameMode m)
    {
        PlayerPrefs.SetString("q_name", playerName); PlayerPrefs.SetInt("q_diff", (int)difficulty);
        role = r; mode = m; localId = 0;
        if (r == NetRole.Host && !OpenHostSocket()) { role = NetRole.Offline; return; }
        dedicated = dedicated && r == NetRole.Host;
        players[0] = new PlayerState { id = 0, name = dedicated ? "Server" : CleanName(playerName), lookStr = QuakerLook.Mine.ToStr(), ghost = dedicated };
        if (m == GameMode.Team) players[0].team = 0;
        if (m == GameMode.Team && tmField && !levelGiven) level = QuakerLevels.Outdoor;
        else if (m != GameMode.Team && level >= QuakerLevels.Count) level = 0;
        StartWorld();
        Respawn(players[0]);
        if (dedicated) { Application.targetFrameRate = 30; QualitySettings.vSyncCount = 0; Debug.Log("[Quaker] dedicated server running on UDP " + Port); }
        if (giveAll) { players[0].owned = 1023; for (int k = 0; k < Weapons.Count; k++) players[0].ammos[k] = Weapons.All[k].maxAmmo; lastOwned = 1023; }
        if (startArmor >= 0) { players[0].armorTier = Mathf.Clamp(startArmor, 0, Armors.Count - 1); players[0].armor = Armors.All[players[0].armorTier].points; }
        if (startWeapon >= 0) SelectWeapon(Mathf.Clamp(startWeapon, 0, Weapons.Count - 1));
        if (pendingLoad != null) { ApplySave(pendingLoad); pendingLoad = null; }
        if (r == NetRole.Host && joinSelf) LaunchSecondWindow();
    }

    static GameMode ModeArg(string[] a, int i)
    {
        string m = i + 1 < a.Length ? a[i + 1].ToLowerInvariant() : "";
        return m == "pvp" ? GameMode.Pvp : m == "team" ? GameMode.Team : GameMode.Coop;
    }

    void StartWorld()
    {
        started = true;
        QuakerCursor.lockState = bot ? CursorLockMode.None : CursorLockMode.Locked;
        LoadLevel(level);
        CreateLocalPlayer();
        if (mode == GameMode.Team && !dedicated)
        {
            if (botClass >= 0) { myNextCls = botClass; if (role == NetRole.Client) ChooseClass(botClass, 255); else if (players.TryGetValue(localId, out var bp)) bp.nextCls = botClass; }
            else if (!bot) { classMenu = true; QuakerCursor.lockState = CursorLockMode.None; }
        }
    }

    void QuitToMenuPage(MenuPage p) { nextPage = p; QuitToMenu(); }

    public void QuitToMenu()
    {
        Time.timeScale = 1f;
        CloseNet();
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    static string CleanName(string n)
    {
        n = (n ?? "").Trim();
        if (n.Length == 0) n = "Player";
        return n.Length > 16 ? n.Substring(0, 16) : n;
    }

    // ---------------------------------------------------------------- level building
    static Texture2D Tex(Color a, Color b, int n, int cells)
    {
        var t = new Texture2D(n, n) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                bool brick = ((y / (n / cells)) % 2 == 0 ? x : x + n / cells / 2) % (n / cells) < 2 || y % (n / cells) < 2;
                t.SetPixel(x, y, (brick ? b : a) * Random.Range(0.85f, 1.05f));
            }
        t.Apply(); return t;
    }

    Material Mat(Color tint, Texture2D tex = null, Vector2? tile = null)
    {
        if (baseMat == null)
        {
            // Borrow the render pipeline's default material so we never depend on Shader.Find in a build.
            var tmp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            baseMat = tmp.GetComponent<Renderer>().sharedMaterial; Destroy(tmp);
        }
        var m = new Material(baseMat) { color = tint };
        if (tex) { m.mainTexture = tex; m.mainTextureScale = tile ?? Vector2.one; }
        if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.05f);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.05f);
        return m;
    }

    // Each level gets its own colour theme.
    void LoadLevel(int lvl)
    {
        level = lvl;
        if (levelRoot) Destroy(levelRoot);
        levelRoot = new GameObject("Level " + (lvl + 1));
        enemies.Clear(); pickups.Clear(); spawns.Clear();
        var data = QuakerLevels.Generate(lvl, mode != GameMode.Coop, difficulty);
        map = data.lower; map2 = data.stairs ? data.upper : null;
        map = VaultFilter(map); if (map2 != null) map2 = VaultFilter(map2); vaultDoors.Clear(); hasKey = false; vaultTestAt = 0;
        int h = map.Length, w = map[0].Length;
        stairsOn = data.stairs; outdoor = data.outdoor;
        outFlag[0] = outFlag[1] = Vector3.zero; outSpawn[0].Clear(); outSpawn[1].Clear(); crateList = null; botFields.Clear();
        if (cam) { var cmr = cam.GetComponent<Camera>(); if (cmr) { cmr.backgroundColor = Color.black; cmr.farClipPlane = 200; } }
        links.Clear();
        if (stairsOn) foreach (var L in data.links) links.Add(new RLink(L));
        var th = outdoor ? OutdoorTheme : LevelTheme.All[lvl < 12 ? lvl % 6 : 6 + (lvl - 12) % 6];
        wallMat = Mat(Color.white, QuakerTextures.Blocks(64, lvl * 31 + 1, th.wall, th.mortar, 8, 0));
        floorMat = Mat(Color.white, QuakerTextures.Blocks(64, lvl * 31 + 2, th.floor, th.mortar * .8f, 4, 32));
        ceilMat = Mat(Color.white, QuakerTextures.Rough(64, lvl * 31 + 3, th.ceil));
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = th.ambient * .85f + new Color(0f, 0.004f, 0.012f);     // much darker than before, with a cold tint
        RenderSettings.fog = true; RenderSettings.fogColor = th.fog;
        RenderSettings.fogMode = FogMode.ExponentialSquared; RenderSettings.fogDensity = 0.042f;
        QualitySettings.pixelLightCount = 6;
        var groundMat = outdoor ? Mat(Color.white, QuakerTextures.Rough(64, 91, new Color(.30f, .50f, .22f))) : floorMat;

        // ground floor in 16 m chunks so every chunk is lit by the torches near it
        const int Chunk = 4;
        for (int cz = 0; cz < h; cz += Chunk)
            for (int cx = 0; cx < w; cx += Chunk)
                Slab(new Vector3(cx * Cell, 0, cz * Cell), Mathf.Min(Chunk, w - cx) * Cell, Mathf.Min(Chunk, h - cz) * Cell, true, groundMat);

        // ceilings (and the upper floor) are laid cell by cell so the stairwell can stay open
        var lowCeil = new List<Vector2Int>();
        if (!outdoor) for (int z = 0; z < h; z++) for (int x = 0; x < w; x++) if (map[z][x] != '#' && map[z][x] != '=') lowCeil.Add(new Vector2Int(x, z));
        if (!outdoor) SlabCells(lowCeil, WallH, false, ceilMat, .5f);
        if (map2 != null)
        {
            var upFloor = new List<Vector2Int>(); var upCeil = new List<Vector2Int>();
            for (int z = 0; z < h; z++) for (int x = 0; x < w; x++)
            {
                char c2 = map2[z][x];
                if (c2 != '#') upCeil.Add(new Vector2Int(x, z));
                if (c2 != '#' && c2 != 'w') upFloor.Add(new Vector2Int(x, z));
            }
            SlabCells(upFloor, UY, true, floorMat, .5f);
            SlabCells(upCeil, UY + WallH, false, ceilMat, .5f);
            foreach (var rl in links) BuildLink(rl);
        }

        int layers = map2 != null ? 2 : 1;
        for (int layer = 0; layer < layers; layer++)
        {
            var m = layer == 0 ? map : map2; float by = layer == 0 ? 0f : UY;
            float wallTop = (layer == 0 && map2 != null) ? UY : outdoor ? WallH + RoofLift : WallH;          // ground-floor walls reach up to the upper floor
            for (int z = 0; z < h; z++)
                for (int x = 0; x < w; x++)
                {
                    char c = m[z][x];
                    Vector3 p = new Vector3((x + .5f) * Cell, by, (z + .5f) * Cell);
                    if (c == '#')
                    {
                        // only build walls that touch open floor (keeps big levels cheap)
                        bool edge = false;
                        for (int dz = -1; dz <= 1 && !edge; dz++)
                            for (int dx = -1; dx <= 1; dx++)
                            {
                                int nx = x + dx, nz = z + dz;
                                if (nx >= 0 && nz >= 0 && nx < w && nz < h && m[nz][nx] != '#') { edge = true; break; }
                            }
                        if (!edge) continue;
                        var wl = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        wl.transform.SetParent(levelRoot.transform);
                        wl.transform.position = p + Vector3.up * wallTop / 2;
                        wl.transform.localScale = new Vector3(Cell, wallTop, Cell);
                        wl.GetComponent<Renderer>().sharedMaterial = wallMat;
                    }
                    else if (c == 'D') SpawnVaultDoor(p, wallTop);
                    else if (c == 'k') SpawnKey(p);
                    else if (c == 'P' || c == 'S') spawns.Add(p + Vector3.up * 1.1f);
                    else if (c == 'E' && mode == GameMode.Coop) SpawnEnemy(p, false);
                    else if (c == 'B' && mode == GameMode.Coop) SpawnEnemy(p, true);
                    else if (outdoor && (c == 'R' || c == 'U')) outFlag[c == 'U' ? 1 : 0] = p;
                    else if (outdoor && (c == 'r' || c == 'u')) { outSpawn[c == 'u' ? 1 : 0].Add(p + Vector3.up * 1.1f); spawns.Add(p + Vector3.up * 1.1f); }
                    else if (c == 'H' || c == 'A') SpawnPickup(p, c == 'H');
                    else if (c >= '1' && c <= '9') { if (mode != GameMode.Team) SpawnWeaponPickup(p, c - '0'); }       // in Team Battle your class decides your weapons
                    else if (c >= 'a' && c <= 'f') { if (mode != GameMode.Team) SpawnArmorPickup(p, c - 'a'); }
                }
        }
        BuildDropPool(); BuildAutomap();
        if (spawns.Count == 0) spawns.Add(new Vector3(1.5f * Cell, 1.1f, 1.5f * Cell));

        // torches on the walls (a standing brazier where there is no wall nearby)
        var woodMat = Solid(new Color(.2f, .12f, .07f)); var flameMat = Glow(Color.Lerp(th.light, Color.white, .3f));
        int[] ddx = { 1, -1, 0, 0 }, ddz = { 0, 0, 1, -1 };
        for (int layer = 0; layer < layers && !outdoor; layer++)
        {
            var m = layer == 0 ? map : map2; float by = layer == 0 ? 0f : UY;
            for (int z = 2; z < h - 1; z += 4)
                for (int x = 2; x < w - 1; x += 4)
                {
                    if (m[z][x] == '#' || m[z][x] == '=' || m[z][x] == 'w' || m[z][x] == 'D') continue;
                    Vector3 c0 = new Vector3((x + .5f) * Cell, by, (z + .5f) * Cell);
                    int dir = -1; for (int k = 0; k < 4; k++) if (m[z + ddz[k]][x + ddx[k]] == '#') { dir = k; break; }
                    var tg = new GameObject("Torch"); tg.transform.SetParent(levelRoot.transform);
                    Transform flame;
                    if (dir >= 0)
                    {
                        Vector3 d = new Vector3(ddx[dir], 0, ddz[dir]);
                        tg.transform.position = c0 + d * (Cell / 2 - .12f) + Vector3.up * 2.6f;
                        var stick = GameObject.CreatePrimitive(PrimitiveType.Cube); Destroy(stick.GetComponent<Collider>());
                        stick.transform.SetParent(tg.transform, false); stick.transform.localScale = new Vector3(.12f, .6f, .12f); stick.transform.localPosition = -d * .02f;
                        stick.transform.localRotation = Quaternion.Euler(Vector3.Cross(Vector3.up, d) * -18f); stick.GetComponent<Renderer>().sharedMaterial = woodMat;
                        flame = MakeFlame(tg.transform, new Vector3(0, .42f, 0) - d * .1f, flameMat);
                        var lg = new GameObject("TorchLight"); lg.transform.SetParent(tg.transform, false); lg.transform.localPosition = new Vector3(0, .5f, 0) - d * .7f;
                        var l = lg.AddComponent<Light>(); l.type = LightType.Point; l.range = 11; l.intensity = 1.5f; l.color = th.light;
                        tg.AddComponent<TorchFlicker>().Init(l, flame, 2.1f);
                    }
                    else
                    {
                        tg.transform.position = c0;
                        var pot = GameObject.CreatePrimitive(PrimitiveType.Cylinder); Destroy(pot.GetComponent<Collider>());
                        pot.transform.SetParent(tg.transform, false); pot.transform.localScale = new Vector3(.6f, .5f, .6f); pot.transform.localPosition = new Vector3(0, .5f, 0); pot.GetComponent<Renderer>().sharedMaterial = woodMat;
                        flame = MakeFlame(tg.transform, new Vector3(0, 1.25f, 0), flameMat);
                        var lg = new GameObject("TorchLight"); lg.transform.SetParent(tg.transform, false); lg.transform.localPosition = new Vector3(0, 2.4f, 0);
                        var l = lg.AddComponent<Light>(); l.type = LightType.Point; l.range = 11; l.intensity = 1.5f; l.color = th.light;
                        tg.AddComponent<TorchFlicker>().Init(l, flame, 2.1f);
                    }
                }
        }
        // lamps over each staircase / ramp, at the bottom and at the top
        foreach (var rl in links)
        {
            var sl = new GameObject("LinkLight"); sl.transform.SetParent(levelRoot.transform);
            sl.transform.position = rl.origin + rl.dir * (Cell * .9f) + Vector3.up * 5f;
            var l2 = sl.AddComponent<Light>(); l2.type = LightType.Point; l2.range = 12; l2.intensity = 1.4f; l2.color = th.light;
            var sl2 = new GameObject("LinkLight2"); sl2.transform.SetParent(levelRoot.transform);
            sl2.transform.position = rl.origin + rl.dir * (rl.run + Cell * .7f) + Vector3.up * (UY + 1.6f);
            var l3 = sl2.AddComponent<Light>(); l3.type = LightType.Point; l3.range = 11; l3.intensity = 1.3f; l3.color = th.light;
        }
        if (outdoor) BuildOutdoor(data);
        SetupTeamLevel();
        Debug.Log($"[Quaker] level {lvl + 1} '{QuakerLevels.Names[lvl]}' {w}x{h} difficulty={difficulty} enemies={enemies.Count} links={links.Count}");
    }
    Transform MakeFlame(Transform parent, Vector3 pos, Material m) => MakeFire(parent, pos, pos.y > 1f ? 1.25f : .8f);
    Transform MakeFlameOld(Transform parent, Vector3 pos, Material m)
    {
        var f = new GameObject("flame"); f.AddComponent<MeshFilter>().sharedMesh = CreatureBuilder.Cone(); f.AddComponent<MeshRenderer>().sharedMaterial = m;
        f.transform.SetParent(parent, false); f.transform.localPosition = pos; f.transform.localScale = new Vector3(.2f, .38f, .2f);
        return f.transform;
    }

    // A flat rectangle (floor facing up or ceiling facing down) with UVs in world metres / Cell, plus a collider.
    void Slab(Vector3 corner, float sx, float sz, bool up, Material m)
    {
        var g = new GameObject(up ? "Floor" : "Ceiling"); g.transform.SetParent(levelRoot.transform); g.transform.position = corner;
        var mesh = new Mesh();
        mesh.vertices = new[] { Vector3.zero, new Vector3(0, 0, sz), new Vector3(sx, 0, sz), new Vector3(sx, 0, 0) };
        mesh.uv = new[] { Vector2.zero, new Vector2(0, sz / Cell), new Vector2(sx / Cell, sz / Cell), new Vector2(sx / Cell, 0) };
        mesh.triangles = up ? new[] { 0, 1, 2, 0, 2, 3 } : new[] { 0, 2, 1, 0, 3, 2 };
        mesh.RecalculateNormals(); mesh.RecalculateBounds();
        g.AddComponent<MeshFilter>().sharedMesh = mesh; g.AddComponent<MeshRenderer>().sharedMaterial = m;
        var bc = g.AddComponent<BoxCollider>(); bc.size = new Vector3(sx, 1, sz); bc.center = new Vector3(sx / 2, up ? -.5f : .5f, sz / 2);
    }

    AudioListener menuListener;
    void PlayLocal(int id) { Sfx.Play(id, cam ? cam.position : Vector3.zero); }

    void CreateLocalPlayer()
    {
        if (menuListener) { DestroyImmediate(menuListener); menuListener = null; }
        var pl = new GameObject("Player");
        pl.transform.position = spawns[0];
        cc = pl.AddComponent<CharacterController>();
        cc.height = 2f; cc.radius = 0.4f; cc.center = Vector3.zero; cc.stepOffset = .45f; cc.slopeLimit = 50f;
        var pa = pl.AddComponent<PlayerAvatar>(); pa.id = localId; pa.isLocal = true;
        var camGo = new GameObject("Camera"); camGo.tag = "MainCamera";
        camGo.AddComponent<AudioListener>();
        var cm = camGo.AddComponent<Camera>(); cm.fieldOfView = QuakerSettings.fov; cm.nearClipPlane = 0.05f; cm.farClipPlane = 200;
        cm.clearFlags = CameraClearFlags.SolidColor; cm.backgroundColor = outdoor ? SkyColor : Color.black; if (outdoor) cm.farClipPlane = 330;
        foreach (var old in Object.FindObjectsByType<Camera>(FindObjectsSortMode.None))
            if (old != cm) old.gameObject.SetActive(false);
        camGo.AddComponent<CamShake>(); cam = camGo.transform; cam.SetParent(pl.transform, false); cam.localPosition = new Vector3(0, 0.7f, 0);
        { var lan = new GameObject("Lantern").AddComponent<Light>(); lan.transform.SetParent(cam, false); lan.transform.localPosition = new Vector3(0, .1f, .3f); lan.type = LightType.Point; lan.range = 6.5f; lan.intensity = .55f; lan.color = new Color(1f, .78f, .5f); lan.shadows = LightShadows.None; }      // a faint glow around you so the dark is scary, not blind
        gun = new GameObject("Gun").AddComponent<GunView>(); gun.Init(this, cam); gun.Show(0);
    }

    public bool dedicated; float dsShot = -1;
    int RealPlayers { get { int n = 0; foreach (var p in players.Values) if (!p.ghost) n++; return n; } }
    float HpScale => 1f + 0.35f * Mathf.Max(0, RealPlayers - 1);      // tougher enemies with more players

    // Cached flat-colour materials (shared by every creature part).
    public Material Solid(Color c)
    {
        int key = ((Color32)c).GetHashCode();
        if (!solidCache.TryGetValue(key, out var m) || m == null) solidCache[key] = m = Mat(c);
        return m;
    }

    public Material Glow(Color c)
    {
        int key = ((Color32)c).GetHashCode();
        if (!glowCache.TryGetValue(key, out var m) || m == null)
        {
            m = Mat(c);
            if (m.HasProperty("_EmissionColor")) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", c * 2.2f); }
            glowCache[key] = m;
        }
        return m;
    }

    static CreatureType UndeadMix(int k) => k == 3 ? CreatureType.Undead : (CreatureType)k;

    void SpawnEnemy(Vector3 p, bool boss)
    {
        // creature species is derived from the enemy's index and level, so every client builds the same one
        var type = boss ? CreatureType.Boss : UndeadMix((enemies.Count + level) % (level >= 1 ? 4 : 3));
        float s = boss ? Mathf.Min(3.4f, 2.3f + .45f * (level / 4)) : type == CreatureType.Undead ? 1.6f : 1f;       // bosses are huge: 2.3 / 2.75 / 3.2 times normal size
        var g = new GameObject(boss ? "Boss" : type.ToString());
        g.transform.SetParent(levelRoot.transform);
        g.transform.position = p + Vector3.up * 1.1f * s;

        var col = g.AddComponent<CapsuleCollider>();
        if (type == CreatureType.Hound) { col.radius = .6f; col.height = 1.6f; col.center = new Vector3(0, -.2f, .2f); col.direction = 1; }
        else if (type == CreatureType.Floater) { col.radius = .85f; col.height = 1.9f; col.center = new Vector3(0, .35f, 0); }
        else { col.radius = .55f * s; col.height = 2.3f * s; }

        float hue = (level * 0.05f) % 1f;
        Color skin = type switch
        {
            CreatureType.Grunt => Color.HSVToRGB((0.02f + hue) % 1f, .75f, .7f),
            CreatureType.Hound => Color.HSVToRGB((0.08f + hue) % 1f, .5f, .38f),
            CreatureType.Floater => Color.HSVToRGB((0.75f + hue) % 1f, .6f, .6f),
            CreatureType.Undead => new Color(.45f, .55f, .4f),
            _ => Color.HSVToRGB(0.78f, .8f, .42f)
        };
        var rig = CreatureBuilder.Build(this, type, g.transform, skin, s);

        var e = g.AddComponent<Enemy>();
        e.game = this; e.rig = rig; e.boss = boss; e.yOff = 1.1f * s; e.scale = s; e.home = g.transform.position; e.netPos = e.home;
        float hpMul = QuakerLevels.HpMul(difficulty);
        float spd = type == CreatureType.Hound ? 1.35f : type == CreatureType.Floater ? 0.85f : type == CreatureType.Undead ? 0.8f : 1f;
        e.hp = Mathf.RoundToInt((boss ? QuakerLevels.BossHp(level) : QuakerLevels.EnemyHp(level)) * hpMul * HpScale * (type == CreatureType.Hound ? 0.7f : type == CreatureType.Undead ? 1.5f : 1f));
        e.speed = QuakerLevels.EnemySpeed(level) * QuakerLevels.SpeedMul(difficulty) * (boss ? 0.75f : spd);
        float dm = QuakerLevels.DamageMul(difficulty) * (boss ? 1.8f : 1f);
        e.dmgMin = Mathf.Max(1, Mathf.RoundToInt(QuakerLevels.DmgMin(level) * dm));
        e.dmgMax = Mathf.Max(e.dmgMin + 1, Mathf.RoundToInt(QuakerLevels.DmgMax(level) * dm));
        e.radius = boss ? Mathf.Min(1.5f, .48f * s) : type == CreatureType.Undead ? 0.85f : 0.5f; e.reach = boss ? 1.5f * s : type == CreatureType.Hound ? 2.4f : 2.2f;
        if (boss) e.hp = Mathf.RoundToInt(e.hp * (level == QuakerLevels.Count - 1 ? 5f : 3.5f));      // the last boss is the toughest
        e.maxHp = e.hp;
        if (type == CreatureType.Undead) { e.ranged = true; e.hp = Mathf.RoundToInt(e.hp * 1.6f); e.gunMin = Mathf.Max(1, Mathf.RoundToInt(e.dmgMin * .3f)); e.gunMax = Mathf.Max(e.gunMin + 1, Mathf.RoundToInt(e.dmgMax * .38f)); }
        enemies.Add(e);
    }

    public void SpawnGibs(Vector3 pos, Color c, float mult = 1f)
    {
        var m = Solid(c);
        Sfx.Play(Sfx.Death, pos, mult > 1f ? 1f : .8f);
        BloodBurst(pos, Vector3.up, Mathf.RoundToInt(55 * mult), 7f * Mathf.Sqrt(mult));
        BloodPool(pos, mult);
        for (int i = 0; i < Mathf.RoundToInt(16 * mult); i++)
        {
            var gb = GameObject.CreatePrimitive(i % 3 == 0 ? PrimitiveType.Sphere : PrimitiveType.Cube);
            Destroy(gb.GetComponent<Collider>());
            gb.transform.position = pos + Random.insideUnitSphere * .5f;
            gb.transform.localScale = Vector3.one * Random.Range(.15f, .35f);
            gb.GetComponent<Renderer>().sharedMaterial = i % 4 == 0 ? Glow(new Color(.9f, .1f, .05f)) : m;
            gb.AddComponent<Gib>().dripsBlood = i % 2 == 0;
        }
    }
    // Health box: a white first-aid kit with red crosses and a faint green glow. Walk over it to heal; it is then gone.
    void SpawnMedkit(Vector3 p)
    {
        var g = new GameObject("Health box"); g.transform.SetParent(levelRoot.transform);
        g.transform.position = p + Vector3.up * .75f;
        var bx = g.AddComponent<BoxCollider>(); bx.isTrigger = true; bx.size = Vector3.one * .8f;
        var white = PBR(new Color(.93f, .94f, .96f), null, 0f, .45f); var red = PBR(new Color(.85f, .06f, .06f), null, 0f, .35f); var grey = PBR(new Color(.25f, .26f, .3f), null, .6f, .5f);
        void Part(PrimitiveType t, Vector3 pos, Vector3 sc, Material m) { var o = GameObject.CreatePrimitive(t); Destroy(o.GetComponent<Collider>()); o.transform.SetParent(g.transform, false); o.transform.localPosition = pos; o.transform.localScale = sc; o.GetComponent<Renderer>().sharedMaterial = m; }
        Part(PrimitiveType.Cube, Vector3.zero, new Vector3(.7f, .46f, .46f), white);                         // case
        Part(PrimitiveType.Cube, new Vector3(0, .24f, 0), new Vector3(.72f, .04f, .48f), grey);               // lid rim
        Part(PrimitiveType.Cube, new Vector3(0, .27f, 0), new Vector3(.24f, .03f, .1f), grey);                // handle
        if (snakeBox == null) snakeBox = MakeSnakeIcon(Color.white, new Color(.8f, .08f, .08f), new Color(.8f, .08f, .08f), new Color(.25f, .26f, .3f), true);
        var decalM = PBR(new Color(.93f, .94f, .96f), snakeBox, 0f, .45f);
        void Decal(Vector3 pos, Vector3 euler, float size) { var o = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(o.GetComponent<Collider>()); o.transform.SetParent(g.transform, false); o.transform.localPosition = pos; o.transform.localEulerAngles = euler; o.transform.localScale = new Vector3(size, size, 1); o.GetComponent<Renderer>().sharedMaterial = decalM; }
        Decal(new Vector3(0, -.01f, .2355f), new Vector3(0, 180, 0), .38f); Decal(new Vector3(0, -.01f, -.2355f), Vector3.zero, .38f);   // health snake on the long faces
        Decal(new Vector3(.3555f, -.01f, 0), new Vector3(0, -90, 0), .36f); Decal(new Vector3(-.3555f, -.01f, 0), new Vector3(0, 90, 0), .36f); Part(PrimitiveType.Cube, new Vector3(-.2f, -.235f, 0), new Vector3(.12f, .02f, .4f), grey);            // feet
        Part(PrimitiveType.Cube, new Vector3(.2f, -.235f, 0), new Vector3(.12f, .02f, .4f), grey);
        var lg = new GameObject("HealthGlow"); lg.transform.SetParent(g.transform, false); lg.transform.localPosition = new Vector3(0, .5f, 0);
        var l = lg.AddComponent<Light>(); l.type = LightType.Point; l.range = 6; l.intensity = 1.1f; l.color = new Color(.4f, 1f, .5f);
        var pk = g.AddComponent<Pickup>(); pk.isHealth = true;
        pickups.Add(pk);
    }

    // Ammo box: an olive ammunition crate with the ammunition in view: brass bullets, red shotgun shells, a small rocket and a glowing blue energy cell.
    void SpawnAmmoCrate(Vector3 p)
    {
        var g = new GameObject("Ammo box"); g.transform.SetParent(levelRoot.transform);
        g.transform.position = p + Vector3.up * .8f;
        var bx = g.AddComponent<BoxCollider>(); bx.isTrigger = true; bx.size = Vector3.one * .8f;
        var olive = PBR(new Color(.22f, .28f, .13f), null, 0f, .4f); var dark = PBR(new Color(.1f, .13f, .07f), null, 0f, .4f); var yellow = PBR(new Color(.9f, .75f, .1f), null, 0f, .4f);
        var brass = PBR(new Color(.85f, .62f, .2f), null, .8f, .6f); var steel = PBR(new Color(.55f, .57f, .62f), null, .8f, .5f); var shell = PBR(new Color(.8f, .12f, .08f), null, 0f, .5f);
        void Part(PrimitiveType t, Vector3 pos, Vector3 sc, Material m, Vector3 euler = default) { var o = GameObject.CreatePrimitive(t); Destroy(o.GetComponent<Collider>()); o.transform.SetParent(g.transform, false); o.transform.localPosition = pos; o.transform.localScale = sc; o.transform.localEulerAngles = euler; o.GetComponent<Renderer>().sharedMaterial = m; }
        Part(PrimitiveType.Cube, Vector3.zero, new Vector3(.62f, .3f, .42f), olive);                                  // the crate
        Part(PrimitiveType.Cube, new Vector3(0, .16f, 0), new Vector3(.64f, .03f, .44f), dark);                       // lid rim
        Part(PrimitiveType.Cube, new Vector3(0, 0, .2105f), new Vector3(.4f, .07f, .004f), yellow);                   // stencilled stripe on the front
        Part(PrimitiveType.Cube, new Vector3(0, 0, -.2105f), new Vector3(.4f, .07f, .004f), yellow);
        Part(PrimitiveType.Cube, new Vector3(-.21f, 0, 0), new Vector3(.05f, .31f, .43f), dark); Part(PrimitiveType.Cube, new Vector3(.21f, 0, 0), new Vector3(.05f, .31f, .43f), dark);   // straps
        for (int i = 0; i < 4; i++)                                                                                   // bullets standing on the lid
        {
            float x = -.12f + i * .06f;
            Part(PrimitiveType.Cylinder, new Vector3(x, .245f, .1f), new Vector3(.045f, .06f, .045f), brass);
            Part(PrimitiveType.Sphere, new Vector3(x, .31f, .1f), new Vector3(.045f, .06f, .045f), steel);
        }
        for (int i = 0; i < 2; i++)                                                                                   // two shotgun shells
        {
            float x = .17f + i * .065f;
            Part(PrimitiveType.Cylinder, new Vector3(x, .245f, .1f), new Vector3(.055f, .055f, .055f), shell);
            Part(PrimitiveType.Cylinder, new Vector3(x, .195f, .1f), new Vector3(.058f, .02f, .058f), brass);
        }
        Part(PrimitiveType.Cylinder, new Vector3(0, .21f, -.08f), new Vector3(.065f, .24f, .065f), steel, new Vector3(0, 0, 90));    // a small rocket lying on the lid
        Part(PrimitiveType.Sphere, new Vector3(.27f, .21f, -.08f), new Vector3(.065f, .07f, .065f), shell);
        Part(PrimitiveType.Cylinder, new Vector3(-.23f, .22f, .1f), new Vector3(.075f, .05f, .075f), Glow(new Color(.2f, .5f, 1f)));   // an energy cell
        var pk = g.AddComponent<Pickup>();
        pickups.Add(pk);
    }

    void SpawnPickup(Vector3 p, bool hp)
    {
        if (hp) { SpawnMedkit(p); return; }
        if (!hp) { SpawnAmmoCrate(p); return; }
        var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        g.transform.SetParent(levelRoot.transform);
        g.transform.position = p + Vector3.up * 0.8f; g.transform.localScale = Vector3.one * .6f;
        g.GetComponent<Collider>().isTrigger = true;
        g.GetComponent<Renderer>().material = Mat(hp ? new Color(.2f, 1f, .3f) : new Color(1f, .8f, .2f));
        var pk = g.AddComponent<Pickup>(); pk.isHealth = hp;
        pickups.Add(pk);
    }

    // Test hook: line up one of each creature, take a screenshot, quit.
    void ShowcaseTick()
    {
        if (showcaseAt == 0 || (shotOnly && showcaseAt < 0))
        {
            showcaseAt = Time.time + 3f;
            if (shotOnly) return;
            Vector3 o = new Vector3(-80, 0, 0);
            var fl = GameObject.CreatePrimitive(PrimitiveType.Cube); fl.transform.position = o + Vector3.down * .5f; fl.transform.localScale = new Vector3(40, 1, 30);
            var fm = new Material(floorMat); fm.mainTextureScale = new Vector2(10, 7.5f); fl.GetComponent<Renderer>().sharedMaterial = fm;
            var lt = new GameObject("L").AddComponent<Light>(); lt.type = LightType.Directional; lt.transform.rotation = Quaternion.Euler(40, 160, 0); lt.intensity = 1.1f;
            var lt2 = new GameObject("L2").AddComponent<Light>(); lt2.type = LightType.Point; lt2.transform.position = o + new Vector3(0, 6, -4); lt2.range = 30; lt2.intensity = 2f;
            RenderSettings.fog = false; RenderSettings.ambientLight = new Color(.5f, .5f, .55f);
            var types = new[] { CreatureType.Grunt, CreatureType.Hound, CreatureType.Floater, CreatureType.Boss, CreatureType.Soldier, CreatureType.Undead };
            var skins = new[] { Color.HSVToRGB(.02f, .75f, .7f), Color.HSVToRGB(.08f, .5f, .38f), Color.HSVToRGB(.75f, .6f, .6f), Color.HSVToRGB(.78f, .8f, .42f), new Color(.2f, .5f, 1f), new Color(.45f, .55f, .4f) };
            for (int i = 0; i < types.Length; i++)
            {
                var g = new GameObject(types[i].ToString());
                float sc = types[i] == CreatureType.Boss ? 2.3f : types[i] == CreatureType.Undead ? 1.6f : 1f;
                g.transform.position = o + new Vector3((i - 2.5f) * 3.6f, 1.1f * sc, 8);
                g.transform.rotation = Quaternion.Euler(0, 180 + (i - 2) * -12f, 0);
                CreatureBuilder.Build(this, types[i], g.transform, skins[i], sc); showObjs.Add(g);
            }
            if (armorShow)
                for (int t = 0; t < Armors.Count; t++)
                {
                    var ag = new GameObject("armor" + t); ag.transform.position = o + new Vector3((t - 2.5f) * 2.4f, 1.6f, 4f); ag.transform.rotation = Quaternion.Euler(0, 200, 0);
                    ArmorModels.Build(this, t, ag.transform).localScale = Vector3.one * 1.5f;
                }
            if (fireShow)
                for (int k = -1; k <= 1; k++)
                {
                    var tg = new GameObject("TestBrazier"); tg.transform.position = o + new Vector3(k * 3f, 0, 5f + Mathf.Abs(k)); showObjs.Add(tg);
                    var pot = GameObject.CreatePrimitive(PrimitiveType.Cylinder); Destroy(pot.GetComponent<Collider>()); pot.transform.SetParent(tg.transform, false); pot.transform.localScale = new Vector3(.6f, .5f, .6f); pot.transform.localPosition = new Vector3(0, .5f, 0); pot.GetComponent<Renderer>().sharedMaterial = Solid(new Color(.2f, .12f, .07f));
                    MakeFire(tg.transform, new Vector3(0, 1.25f, 0), k == 0 ? 1.25f : .8f);
                    var lg = new GameObject("l"); lg.transform.SetParent(tg.transform, false); lg.transform.localPosition = new Vector3(0, 2f, 0); var li = lg.AddComponent<Light>(); li.type = LightType.Point; li.range = 12; li.intensity = 1.6f; li.color = new Color(1f, .6f, .25f);
                }
            if (gunShow) for (int k = 0; k < Weapons.Count; k++) SpawnWeaponPickup(o + new Vector3((k - 2.5f) * 1.9f, 0, 4f), k);
            Teleport(closeIdx >= 0 ? o + new Vector3((closeIdx - 2.5f) * 3.6f, 1.7f, 3.4f) : o + new Vector3(0, 1.4f, -1)); yaw = 0; pitch = (armorShow || gunShow) ? 8 : 4;
        }
        else if (gore && !goreDone && Time.time > showcaseAt - 2.2f)
        {
            goreDone = true;
            Vector3 o = new Vector3(-80, 0, 0);
            for (int i = 0; i < 5; i++)
            {
                Vector3 c = o + new Vector3((i - 2) * 4.2f, 1.1f, 8);
                if (i < 4)
                {
                    var rg = showObjs[i].GetComponentInChildren<CreatureRig>(); float mu = i == 3 ? 2.2f : 1f;
                    SpawnGibs(c, Color.HSVToRGB(.02f, .75f, .7f), mu); if (rg) SpawnCorpse(rg, showObjs[i].transform.position - Vector3.up * 1.1f * (i == 3 ? 1.7f : 1f), mu); showObjs[i].SetActive(false);
                }
                else BloodBurst(c, new Vector3(0, .1f, 1), 30, 6f);
            }
        }
        else if (Time.time > showcaseAt && !shotTaken)
        {
            if (autoFire && cur == 6) { if (flameT == 0) flameT = Time.time; players[localId].lastFire = -10; if (gun) gun.Kick(.1f); HostFire(localId, cam.forward, cur); if (Time.time - flameT < .8f) return; }
            shotTaken = true;
            if (autoFire) { players[localId].lastFire = -10; if (gun) gun.Kick(Weapons.All[cur].kick); flash = .6f; HostFire(localId, cam.forward, cur); }
            ScreenCapture.CaptureScreenshot("F:/source/repos/q3d_showcase.png");
        }
        else if (Time.time > showcaseAt + 2f) Application.Quit();
    }

    // ---------------------------------------------------------------- local player
    void Update()
    {
        QuakerTouch.Active = started && !bot && cc != null && QuakerCursor.lockState == CursorLockMode.Locked && !classMenu; QuakerTouch.TeamMode = mode == GameMode.Team;
        QuakerPad.Tick();
        if (QuakerCursor.lockState != CursorLockMode.Locked && Application.isFocused) QuakerPad.MenuCursor(Time.unscaledDeltaTime);
        LanTick();
        if (Input.GetKeyDown(KeyCode.F11) || (Input.GetKeyDown(KeyCode.Return) && (Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt))))
        {
            QuakerSettings.fullscreen = !Screen.fullScreen;
            if (QuakerSettings.fullscreen) Screen.SetResolution(Screen.currentResolution.width, Screen.currentResolution.height, FullScreenMode.FullScreenWindow);
            else Screen.SetResolution(1280, 720, FullScreenMode.Windowed);
            QuakerSettings.resW = 0; QuakerSettings.Save();
        }
        if (!started)
        {
            if (!menuListener && Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None).Length == 0) menuListener = gameObject.AddComponent<AudioListener>();   // so the menu can play test sounds
            if (menuShot >= 0 && Time.time > 2f && !shotTaken) { shotTaken = true; ScreenCapture.CaptureScreenshot("F:/source/repos/q3d_showcase.png"); }
            if (menuShot >= 0 && Time.time > 4f) Application.Quit();
            Time.timeScale = 1f;
            QuakerEerie.Tick(false, 100, true, Vector3.zero);
            if (dsShot > 0 && Time.unscaledTime > dsShot && !shotTaken) { shotTaken = true; ScreenCapture.CaptureScreenshot("F:/source/repos/q3d_ds.png"); }
            if (dsShot > 0 && Time.unscaledTime > dsShot + 2f) Application.Quit();
            PumpNet(); ConnectTick(); return;
        }
        // single player really pauses while the menu is open (online games keep running)
        Time.timeScale = (role == NetRole.Offline && !bot && !showcase && !autoClear && QuakerCursor.lockState != CursorLockMode.Locked) ? 0f : 1f;
        { bool eerie = role == NetRole.Offline && mode == GameMode.Coop && !bot && !showcase && players.ContainsKey(localId); var lp = eerie ? players[localId] : null; QuakerEerie.Tick(eerie, lp != null ? lp.health : 100, lp == null || lp.alive, cam ? cam.position : Vector3.zero); }
        VaultTick(); VaultTestTick();
        if (pauseMenuTest && Time.time > 1.5f && QuakerCursor.lockState == CursorLockMode.Locked) { QuakerCursor.lockState = CursorLockMode.None; page = MenuPage.Main; }
        PumpNet();
        if (dsShot > 0 && Time.time > dsShot && !shotTaken) { shotTaken = true; ScreenCapture.CaptureScreenshot("F:/source/repos/q3d_ds.png"); }   // test hook: screenshot of the dedicated server window
        if (dsShot > 0 && Time.time > dsShot + 2f) Application.Quit();
        if (showcase) ShowcaseTick();
        if (role == NetRole.Client) FlagVisuals();
        LocalUpdate();
        SyncAvatars();
        if (role == NetRole.Client) ClientTick(); else HostTick();
        if (Time.time > nextLog)
        {
            nextLog = Time.time + 5;
            Debug.Log($"[Quaker] role={role} mode={mode} level={level + 1} players={players.Count} enemiesAlive={enemies.Count(e => !e.dead)} phase={phase} scores={string.Join(",", players.Values.Select(p => p.name + ":" + p.kills + "/" + p.deaths))}");
        }
    }

    void LocalUpdate()
    {
        var ps = players[localId];
        flash = Mathf.Max(0, flash - Time.deltaTime * 6); hurt = Mathf.Max(0, hurt - Time.deltaTime * 2);
        if ((Input.GetKeyDown(KeyCode.Escape) || QuakerPad.Down(PadAct.Pause)) && !bot)
        {
            if (classMenu) { classMenu = false; QuakerCursor.lockState = CursorLockMode.Locked; }
            else if (QuakerCursor.lockState == CursorLockMode.Locked) { QuakerCursor.lockState = CursorLockMode.None; page = MenuPage.Main; }   // pause: show the main menu
            else if (page == MenuPage.Main) QuakerCursor.lockState = CursorLockMode.Locked;                                          // Esc again: resume
            else page = MenuPage.Main;                                                                                         // Esc in a sub-page: back
        }

        float mx = 0, my = 0, hx = 0, vz = 0; bool sprint = false, jump = false, fire = false;
        if (ps.alive && (bot || QuakerCursor.lockState == CursorLockMode.Locked))
        {
            if (!QuakerTouch.TouchOnly) { mx = Input.GetAxis("Mouse X"); my = Input.GetAxis("Mouse Y"); }
            hx = Input.GetAxisRaw("Horizontal"); vz = Input.GetAxisRaw("Vertical");
            sprint = Input.GetKey(KeyCode.LeftShift); jump = Input.GetKeyDown(KeyCode.Space);
            fire = Input.GetMouseButton(0) && !QuakerTouch.TouchOnly;
            if (bot) { mx = 45f * Time.deltaTime / Mathf.Max(.01f, QuakerSettings.sens); my = 0; hx = 0; vz = 1; fire = true; jump = false; }
            if (!bot && QuakerTouch.On)
            {
                var tm = QuakerTouch.Move; hx = Mathf.Clamp(hx + tm.x, -1f, 1f); vz = Mathf.Clamp(vz + tm.y, -1f, 1f);
                sprint |= QuakerTouch.Sprint; jump |= QuakerPad.Down(PadAct.Jump); fire |= QuakerPad.Held(PadAct.Fire);
            }
            if (!bot && QuakerPad.Present)
            {
                var pm = QuakerPad.Move(); hx = Mathf.Clamp(hx + pm.x, -1f, 1f); vz = Mathf.Clamp(vz + pm.y, -1f, 1f);
                sprint |= QuakerPad.Held(PadAct.Sprint); jump |= QuakerPad.Down(PadAct.Jump); fire |= QuakerPad.Held(PadAct.Fire);
            }
        }
        if (stairsOn && (stairBot || stairView >= 0)) StairTestTick(ps, ref hx, ref vz, ref fire, ref mx, ref my);
        if (roofBot >= 0 && outdoor) RoofBotTick(ps, ref vz);
        if (aimTest) AimTestTick(ps);
        float classSpeed = 1f;
        if (mode == GameMode.Team && !ps.ghost) TeamLocalInput(ps, ref classSpeed, ref jump, ref fire);
        mx = Mathf.Clamp(mx, -4f, 4f); my = Mathf.Clamp(my, -4f, 4f);          // ignore wild spikes in mouse movement
        yaw += mx * QuakerSettings.sens;
        pitch = Mathf.Clamp(pitch - my * QuakerSettings.sens, -85, 85);
        if (!bot && QuakerPad.Present && ps.alive && QuakerCursor.lockState == CursorLockMode.Locked) { var pl = QuakerPad.Look(Time.deltaTime); yaw += pl.x; pitch = Mathf.Clamp(pitch + pl.y, -85, 85); }
        if (!bot && QuakerTouch.On && ps.alive && QuakerCursor.lockState == CursorLockMode.Locked) { var tl = QuakerTouch.TakeLook(); yaw += tl.x; pitch = Mathf.Clamp(pitch + tl.y, -85, 85); }
        cc.transform.rotation = Quaternion.Euler(0, yaw, 0);
        cam.localRotation = Quaternion.Euler(pitch, 0, 0);
        StanceTick(ps, ref jump, ref sprint, out float stanceMul);
        cam.localPosition = Vector3.Lerp(cam.localPosition, new Vector3(0, ps.alive ? EyeY[stance] : -0.7f, 0), Time.deltaTime * 6);

        Vector3 move = cc.transform.right * hx + cc.transform.forward * vz;
        if (move.sqrMagnitude > 1) move.Normalize();
        if (cc.isGrounded) { vy = -1f; if (jump) vy = 8f; airJumps = 1; }
        else if (jump && airJumps > 0 && mode == GameMode.Team && ps.cls == 0) { vy = 8f; airJumps--; }        // the Runner's double jump
        bool kicked = launch;
        if (launch) { vy = launchVy; kvel = launchK; launch = false; airJumps = 1; }                        // a rocket blast under your feet (rocket jump)
        vy -= 22f * Time.deltaTime;
        cc.Move((move * (sprint ? 11f : 8f) * classSpeed * stanceMul + Vector3.up * vy + kvel) * Time.deltaTime);
        if ((cc.collisionFlags & CollisionFlags.Above) != 0 && vy > 0) vy = 0;                              // bumped your head on a roof or ceiling
        if (kicked) { }
        else if (cc.isGrounded) kvel = Vector3.MoveTowards(kvel, Vector3.zero, 70f * Time.deltaTime);
        else kvel *= 1f - .2f * Time.deltaTime;

        ps.pos = cc.transform.position; ps.yaw = yaw; ps.pitch = pitch;

        if ((Input.GetKeyDown(KeyCode.M) || QuakerPad.Down(PadAct.Map)) && ps.alive) mapMode = (mapMode + 1) % 3;
        UpdateAutomap(ps); BossTestTick(ps); SaveTestTick(ps);
        if (Input.GetKeyDown(KeyCode.F5) && role == NetRole.Offline && !bot) SaveGame();                 // quick save
        WeaponInput(ps);
        if (gun) gun.SetVisible(ps.alive);
        var wd = Weapons.All[cur];
        if (fire && Time.time >= nextFire && (ps.ammos[cur] > 0 || Weapons.All[cur].kind == 4) && ps.alive && phase == Phase.Playing)
        {
            nextFire = Time.time + wd.rate; flash = Mathf.Max(flash, wd.kick > 1f ? 1f : .6f);
            if (gun) gun.Kick(wd.kick);
            { var fdir = AimDir(ps, cam.forward); if (role == NetRole.Client) SendFire(fdir, cur); else HostFire(localId, fdir, cur); }        }
    }

    void Teleport(Vector3 p)
    {
        if (stance != 0) SetStance(0);
        cc.enabled = false; cc.transform.position = p; cc.enabled = true; vy = 0; kvel = Vector3.zero; launch = false;
    }

    // ---------------------------------------------------------------- host-side rules (also used offline)
    void HostTick()
    {
        float t = Time.time;
        foreach (var p in players.Values)
            if (!p.alive && phase == Phase.Playing && t >= p.respawnAt) Respawn(p, true);
        foreach (var p in players.Values)
            if (p.stealth && (!p.alive || new Vector2(p.pos.x - p.stealthPos.x, p.pos.z - p.stealthPos.z).sqrMagnitude > .25f)) p.stealth = false;      // moving gives you away

        foreach (var pk in pickups)
        {
            if (pk.gameObject.activeSelf)
            {
                foreach (var p in players.Values)
                {
                    if (!p.alive || (p.pos - pk.transform.position).sqrMagnitude > 2.5f) continue;
                    if (pk.weapon >= 0) GiveWeapon(p, pk.weapon);
                    else if (pk.armorTier >= 0) { if (!GiveArmor(p, pk.armorTier)) continue; }
                    else if (pk.isKey) { if (hasKey || p.id != localId) continue; hasKey = true; Say("GOLD KEY  -  find the locked door"); }
                    else if (pk.isHealth) { if (p.health >= MaxHp(p)) continue; p.health = Mathf.Min(MaxHp(p), p.health + 35); }
                    else GiveAmmoBox(p);
                    pk.gameObject.SetActive(false); pk.respawnAt = (pk.isDrop || pk.isKey || (pk.isHealth && mode == GameMode.Coop)) ? float.MaxValue : t + 20; if (p.id == localId) PlayLocal(Sfx.Pickup); break;
                }
            }
            else if (phase == Phase.Playing && t >= pk.respawnAt) pk.gameObject.SetActive(true);
        }

        DropTick();

        // co-op: if the whole team is down, the level restarts
        if (mode == GameMode.Coop && phase == Phase.Playing)
        {
            bool allDead = RealPlayers > 0 && players.Values.All(p => p.ghost || !p.alive);
            if (!allDead) allDeadSince = -1;
            else if (allDeadSince < 0) allDeadSince = t;
            else if (t - allDeadSince > 2.5f) { allDeadSince = -1; StartLevel(); }
        }

        if (autoClear && phase == Phase.Playing)           // test hook: clear each level after 15s
        {
            if (autoClearAt <= 0) autoClearAt = t + 15f;
            else if (t >= autoClearAt) { autoClearAt = 0; foreach (var e in enemies.ToArray()) e.Damage(99999, localId); }
        }
        if (phase == Phase.Over && t >= phaseEnd) NextRound();
        if (mode == GameMode.Team) { HostTeamTick(); BotTick(); }
        if (role == NetRole.Host) HostNetTick();
    }

    // A dead player comes back at a random open spot on either floor, as far from the living players (and, in co-op, the monsters) as luck allows.
    Vector3 PickSpawn(int exclude)
    {
        if (openCells.Count > 0)
        {
            Vector3 pick = spawns[0]; float bestD = -1;
            int tries = 0;
            for (int i = 0; i < 12; i++)
            {
                Vector3 c = openCells[Random.Range(0, openCells.Count)] + Vector3.up * 1.1f;
                if (mode == GameMode.Team && InHeadquarters(c)) { i--; if (++tries > 80) break; continue; }       // never in either base
                float d = 1000f;
                foreach (var p in players.Values) if (p.id != exclude && p.alive) d = Mathf.Min(d, (p.pos - c).sqrMagnitude);
                foreach (var e in enemies) if (!e.dead) d = Mathf.Min(d, (e.transform.position - c).sqrMagnitude);
                if (d > bestD) { bestD = d; pick = c; }
                if (d > 400f) break;                                   // far enough from everyone: take it
            }
            return pick;
        }
        Vector3 best = spawns[0]; float bs = -1;
        foreach (var s in spawns)
        {
            float d = 1000;
            foreach (var p in players.Values)
                if (p.id != exclude && p.alive) d = Mathf.Min(d, (p.pos - s).sqrMagnitude);
            d += Random.value * 20;
            if (d > bs) { bs = d; best = s; }
        }
        return best;
    }

    void Respawn(PlayerState p, bool afterDeath = false)
    {
        if (p.ghost) { p.alive = false; p.health = 0; p.pos = new Vector3(0, -300, 0); return; }
        p.stance = 0;
        if (mode == GameMode.Team)
        {
            if (p.hasFlag) DropFlag(p);
            // a defeated player comes back at a random open spot on the map (far from the living), not at the home base; joining, a new round and a class change in base still use the base
            p.pos = afterDeath && openCells.Count > 0 ? PickSpawn(p.id) : TeamSpawn(p);  if (afterDeath && botDebug) Debug.Log($"[Quaker] RESPAWN {p.name} at ({p.pos.x:0},{p.pos.z:0}) flags ({flagHome[0].x:0},{flagHome[0].z:0}) ({flagHome[1].x:0},{flagHome[1].z:0})"); p.alive = true; p.spawnSeq++; ApplyClass(p); p.stealth = true; p.stealthPos = p.pos;
            p.ignoreInputUntil = Time.time + 0.5f;
            if (p.id == localId) Teleport(p.pos);
            return;
        }
        p.pos = PickSpawn(p.id); p.health = 100; p.alive = true; p.spawnSeq++; p.stealth = mode == GameMode.Pvp; p.stealthPos = p.pos;
        if (mode == GameMode.Pvp) { p.armor = 0; p.armorTier = -1; }
        else if (p.armorTier >= 0) p.armor = Mathf.Max(p.armor, Armors.All[p.armorTier].points / 2);      // co-op keeps the armor you found
        if (p.owned == 0 || mode == GameMode.Pvp) ResetLoadout(p);                   // co-op keeps the weapons you have found
        else for (int k = 0; k < Weapons.Count; k++)                                // respawning tops every weapon you own back up
            if (((p.owned >> k) & 1) != 0) p.ammos[k] = Mathf.Max(p.ammos[k], k == 0 ? 200 : Weapons.All[k].pickupAmmo);
        p.ignoreInputUntil = Time.time + 0.5f;
        if (p.id == localId) Teleport(p.pos);
    }

    public void ApplyDamage(int victimId, int dmg, int attackerId)
    {
        if (role == NetRole.Client || phase != Phase.Playing) return;
        if (!players.TryGetValue(victimId, out var v) || !v.alive) return;
        if (attackerId >= 0 && players.TryGetValue(attackerId, out var att) && att.isBot) dmg = Mathf.Max(1, Mathf.RoundToInt(dmg * .6f));      // bots hit a little softer than people
        if (v.armor > 0 && v.armorTier >= 0)
        {
            int soak = Mathf.Min(v.armor, Mathf.CeilToInt(dmg * Armors.All[v.armorTier].absorb));
            v.armor -= soak; dmg -= soak;
            if (v.armor <= 0) { v.armor = 0; v.armorTier = -1; }
        }
        v.health -= dmg;
        if (victimId == localId) { hurt = 1; PlayLocal(Sfx.Hurt); }
        if (v.health > 0) return;
        v.health = 0; v.alive = false; v.deaths++;
        v.respawnAt = Time.time + (mode == GameMode.Pvp ? 3f : mode == GameMode.Team ? 6f : 5f);
        if (mode == GameMode.Team && v.hasFlag) DropFlag(v);
        if (mode == GameMode.Team && attackerId >= 0 && attackerId != victimId && players.TryGetValue(attackerId, out var ta) && ta.team != v.team) ta.kills++;
        else if (mode == GameMode.Pvp && attackerId >= 0 && attackerId != victimId && players.TryGetValue(attackerId, out var a))
        {
            a.kills++;
            if (a.kills >= FragLimit) SetOver(a.id);
        }
    }

    public void EnemyKilled(int killerId)
    {
        if (players.TryGetValue(killerId, out var k)) k.kills++;
        if (enemies.TrueForAll(e => e.dead)) SetOver(-1);
    }

    void SetOver(int winner)
    {
        phase = Phase.Over; winnerId = winner; phaseEnd = Time.time + 8f;
    }

    public bool CampaignComplete => mode == GameMode.Coop && phase == Phase.Over && level == QuakerLevels.Count - 1;

    // After a cleared level (co-op) or a finished round (PvP) move on to the next of the 24 levels.
    void NextRound()
    {
        if (mode == GameMode.Coop)
        {
            if (level >= QuakerLevels.Count - 1) { level = 0; foreach (var p in players.Values) { p.kills = 0; p.deaths = 0; } }
            else level++;
        }
        else
        {
            level = mode == GameMode.Team && tmField ? QuakerLevels.Outdoor : (level + 1) % QuakerLevels.Count;
            foreach (var p in players.Values) { p.kills = 0; p.deaths = 0; }      // (Team Battle also starts again at 0:0, in SetupTeamLevel)
        }
        StartLevel();
    }

    void StartLevel()
    {
        phase = Phase.Playing; winnerId = -1;
        LoadLevel(level);
        foreach (var p in players.Values) Respawn(p);
    }

    // ---------------------------------------------------------------- effects
    public Color AvatarColor(int id)
    {
        Color[] cols = { new Color(.2f, .5f, 1f), new Color(.2f, .8f, .4f), new Color(1f, .8f, .1f), new Color(.8f, .3f, 1f),
                         new Color(1f, .5f, .1f), new Color(.1f, .8f, .8f), new Color(1f, .4f, .7f), new Color(.75f, .75f, .75f) };
        return cols[id % cols.Length];
    }
}




