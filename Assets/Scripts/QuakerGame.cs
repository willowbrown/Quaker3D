using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

// Quaker 3D - a tiny Quake-style arena shooter with solo, co-op and PvP over UDP, 12 levels, 3 difficulties.
// No scene setup needed: the bootstrap below builds everything at startup.
public static class QuakerBootstrap
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Init()
    {
        if (Object.FindFirstObjectByType<QuakerGame>() != null) return;
        new GameObject("QuakerGame").AddComponent<QuakerGame>();
    }
}

public enum GameMode : byte { Coop = 0, Pvp = 1 }
public enum NetRole { Offline, Host, Client }
public enum Phase : byte { Playing = 0, Over = 1 }

public class PlayerState
{
    public int id; public string name = "Player";
    public Vector3 pos; public float yaw, pitch;
    public int health = 100, ammo = 40, kills, deaths;
    public bool alive = true;
    public byte spawnSeq;
    public float respawnAt, lastFire, lastSeen, ignoreInputUntil;
    public int respawnIn;                       // client-side copy for the HUD
    public System.Net.IPEndPoint ep;            // host-side: where this player lives
    public PlayerAvatar avatar;
}

// Core: level, local player, host-side rules. Networking is in QuakerGame.Net.cs, UI in QuakerGame.UI.cs.
public partial class QuakerGame : MonoBehaviour
{
    const float Cell = 4f, WallH = 4f;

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

    string[] map;
    GameObject levelRoot;
    Transform cam; CharacterController cc;
    float yaw, pitch, vy, nextFire, flash, hurt, nextLog;
    bool bot;
    Material baseMat, wallMat, floorMat;
    readonly Dictionary<int, Material> solidCache = new(), glowCache = new();
    bool autoClear, showcase, shotOnly, gore, goreDone; float autoClearAt, showcaseAt;

    string playerName = "Player", joinIp = "127.0.0.1";

    void Start()
    {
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
            else if (s == "-showcase") showcase = true;
            else if (s == "-gore") { showcase = true; gore = true; }
            else if (s == "-shot") { showcase = true; shotOnly = true; }
            else if (s == "-level" && i + 1 < a.Length) int.TryParse(a[i + 1], out startLevel);
            else if (s == "-difficulty" && i + 1 < a.Length)
            {
                string d = a[i + 1].ToLowerInvariant();
                difficulty = d.StartsWith("e") ? Difficulty.Easy : d.StartsWith("h") ? Difficulty.Hard : Difficulty.Normal;
            }
        }
        level = Mathf.Clamp(startLevel - 1, 0, QuakerLevels.Count - 1);
        for (int i = 0; i < a.Length; i++)
        {
            string s = a[i].ToLowerInvariant();
            if (s == "-solo") BeginGame(NetRole.Offline, GameMode.Coop);
            else if (s == "-host") BeginGame(NetRole.Host, i + 1 < a.Length && a[i + 1].ToLowerInvariant() == "pvp" ? GameMode.Pvp : GameMode.Coop);
            else if (s == "-join" && i + 1 < a.Length) { joinIp = a[i + 1]; BeginJoin(); }
        }
    }

    // ---------------------------------------------------------------- start / stop
    void BeginGame(NetRole r, GameMode m)
    {
        PlayerPrefs.SetString("q_name", playerName); PlayerPrefs.SetInt("q_diff", (int)difficulty);
        role = r; mode = m; localId = 0;
        if (r == NetRole.Host && !OpenHostSocket()) { role = NetRole.Offline; return; }
        players[0] = new PlayerState { id = 0, name = CleanName(playerName) };
        StartWorld();
        Respawn(players[0]);
    }

    void StartWorld()
    {
        started = true;
        Cursor.lockState = bot ? CursorLockMode.None : CursorLockMode.Locked;
        LoadLevel(level);
        CreateLocalPlayer();
    }

    public void QuitToMenu()
    {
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
        map = QuakerLevels.Generate(lvl, mode == GameMode.Pvp, difficulty);
        int h = map.Length, w = map[0].Length;

        float hue = (lvl * 0.083f) % 1f;
        wallMat = Mat(Color.white, Tex(Color.HSVToRGB(hue, .35f, .42f), Color.HSVToRGB(hue, .45f, .22f), 64, 8));
        floorMat = Mat(Color.white, Tex(Color.HSVToRGB(hue, .15f, .28f), Color.HSVToRGB(hue, .2f, .16f), 64, 4), new Vector2(w * 2, h * 2));
        RenderSettings.ambientLight = Color.HSVToRGB(hue, .3f, .28f);
        RenderSettings.fog = true; RenderSettings.fogColor = Color.HSVToRGB(hue, .5f, .07f);
        RenderSettings.fogMode = FogMode.ExponentialSquared; RenderSettings.fogDensity = 0.03f;

        var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        floor.transform.SetParent(levelRoot.transform);
        floor.transform.position = new Vector3(w * Cell / 2, -0.5f, h * Cell / 2);
        floor.transform.localScale = new Vector3(w * Cell, 1, h * Cell);
        floor.GetComponent<Renderer>().sharedMaterial = floorMat;
        var ceil = GameObject.CreatePrimitive(PrimitiveType.Cube);
        ceil.transform.SetParent(levelRoot.transform);
        ceil.transform.position = new Vector3(w * Cell / 2, WallH + 0.5f, h * Cell / 2);
        ceil.transform.localScale = new Vector3(w * Cell, 1, h * Cell);
        ceil.GetComponent<Renderer>().sharedMaterial = wallMat;

        for (int z = 0; z < h; z++)
            for (int x = 0; x < w; x++)
            {
                char c = map[z][x];
                Vector3 p = new Vector3((x + .5f) * Cell, 0, (z + .5f) * Cell);
                if (c == '#')
                {
                    // only build walls that touch open floor (keeps big levels cheap)
                    bool edge = false;
                    for (int dz = -1; dz <= 1 && !edge; dz++)
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            int nx = x + dx, nz = z + dz;
                            if (nx >= 0 && nz >= 0 && nx < w && nz < h && map[nz][nx] != '#') { edge = true; break; }
                        }
                    if (!edge) continue;
                    var wl = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    wl.transform.SetParent(levelRoot.transform);
                    wl.transform.position = p + Vector3.up * WallH / 2;
                    wl.transform.localScale = new Vector3(Cell, WallH, Cell);
                    wl.GetComponent<Renderer>().sharedMaterial = wallMat;
                }
                else if (c == 'P' || c == 'S') spawns.Add(p + Vector3.up * 1.1f);
                else if (c == 'E' && mode == GameMode.Coop) SpawnEnemy(p, false);
                else if (c == 'B' && mode == GameMode.Coop) SpawnEnemy(p, true);
                else if (c == 'H' || c == 'A') SpawnPickup(p, c == 'H');
            }
        if (spawns.Count == 0) spawns.Add(new Vector3(1.5f * Cell, 1.1f, 1.5f * Cell));

        Color lc = Color.HSVToRGB((hue + 0.08f) % 1f, .5f, 1f);
        for (int z = 2; z < h; z += 6)
            for (int x = 2; x < w; x += 6)
                if (map[z][x] != '#')
                {
                    var l = new GameObject("Light").AddComponent<Light>();
                    l.transform.SetParent(levelRoot.transform);
                    l.transform.position = new Vector3((x + .5f) * Cell, WallH - 0.6f, (z + .5f) * Cell);
                    l.type = LightType.Point; l.range = 16; l.intensity = 1.6f; l.color = lc;
                }
        Debug.Log($"[Quaker] level {lvl + 1} '{QuakerLevels.Names[lvl]}' {w}x{h} difficulty={difficulty} enemies={enemies.Count}");
    }

    void CreateLocalPlayer()
    {
        var pl = new GameObject("Player");
        pl.transform.position = spawns[0];
        cc = pl.AddComponent<CharacterController>();
        cc.height = 2f; cc.radius = 0.4f; cc.center = Vector3.zero;
        var pa = pl.AddComponent<PlayerAvatar>(); pa.id = localId; pa.isLocal = true;
        var camGo = new GameObject("Camera"); camGo.tag = "MainCamera";
        camGo.AddComponent<AudioListener>();
        var cm = camGo.AddComponent<Camera>(); cm.fieldOfView = 80; cm.nearClipPlane = 0.05f; cm.farClipPlane = 200;
        cm.clearFlags = CameraClearFlags.SolidColor; cm.backgroundColor = Color.black;
        foreach (var old in Object.FindObjectsByType<Camera>(FindObjectsSortMode.None))
            if (old != cm) old.gameObject.SetActive(false);
        cam = camGo.transform; cam.SetParent(pl.transform, false); cam.localPosition = new Vector3(0, 0.7f, 0);
    }

    float HpScale => 1f + 0.35f * (players.Count - 1);      // tougher enemies with more players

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

    void SpawnEnemy(Vector3 p, bool boss)
    {
        // creature species is derived from the enemy's index and level, so every client builds the same one
        var type = boss ? CreatureType.Boss : (CreatureType)((enemies.Count + level) % 3);
        float s = boss ? 1.7f : 1f;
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
            _ => Color.HSVToRGB(0.78f, .8f, .42f)
        };
        var rig = CreatureBuilder.Build(this, type, g.transform, skin, s);

        var e = g.AddComponent<Enemy>();
        e.game = this; e.rig = rig; e.boss = boss; e.home = g.transform.position; e.netPos = e.home;
        float hpMul = QuakerLevels.HpMul(difficulty);
        float spd = type == CreatureType.Hound ? 1.35f : type == CreatureType.Floater ? 0.85f : 1f;
        e.hp = Mathf.RoundToInt((boss ? QuakerLevels.BossHp(level) : QuakerLevels.EnemyHp(level)) * hpMul * HpScale * (type == CreatureType.Hound ? 0.7f : 1f));
        e.speed = QuakerLevels.EnemySpeed(level) * QuakerLevels.SpeedMul(difficulty) * (boss ? 0.75f : spd);
        float dm = QuakerLevels.DamageMul(difficulty) * (boss ? 1.8f : 1f);
        e.dmgMin = Mathf.Max(1, Mathf.RoundToInt(QuakerLevels.DmgMin(level) * dm));
        e.dmgMax = Mathf.Max(e.dmgMin + 1, Mathf.RoundToInt(QuakerLevels.DmgMax(level) * dm));
        e.radius = boss ? 0.9f : 0.5f; e.reach = boss ? 3.4f : type == CreatureType.Hound ? 2.4f : 2.2f;
        enemies.Add(e);
    }

    public void SpawnGibs(Vector3 pos, Color c, float mult = 1f)
    {
        var m = Solid(c);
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
    void SpawnPickup(Vector3 p, bool hp)
    {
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
            fl.GetComponent<Renderer>().sharedMaterial = floorMat;
            var lt = new GameObject("L").AddComponent<Light>(); lt.type = LightType.Directional; lt.transform.rotation = Quaternion.Euler(40, 160, 0); lt.intensity = 1.1f;
            var lt2 = new GameObject("L2").AddComponent<Light>(); lt2.type = LightType.Point; lt2.transform.position = o + new Vector3(0, 6, -4); lt2.range = 30; lt2.intensity = 2f;
            RenderSettings.fog = false; RenderSettings.ambientLight = new Color(.5f, .5f, .55f);
            var types = new[] { CreatureType.Grunt, CreatureType.Hound, CreatureType.Floater, CreatureType.Boss, CreatureType.Soldier };
            var skins = new[] { Color.HSVToRGB(.02f, .75f, .7f), Color.HSVToRGB(.08f, .5f, .38f), Color.HSVToRGB(.75f, .6f, .6f), Color.HSVToRGB(.78f, .8f, .42f), new Color(.2f, .5f, 1f) };
            for (int i = 0; i < types.Length; i++)
            {
                var g = new GameObject(types[i].ToString());
                float sc = types[i] == CreatureType.Boss ? 1.7f : 1f;
                g.transform.position = o + new Vector3((i - 2) * 4.2f, 1.1f * sc, 8);
                g.transform.rotation = Quaternion.Euler(0, 180 + (i - 2) * -12f, 0);
                CreatureBuilder.Build(this, types[i], g.transform, skins[i], sc);
            }
            Teleport(o + new Vector3(0, 1.4f, -1)); yaw = 0; pitch = 4;
        }
        else if (gore && !goreDone && Time.time > showcaseAt - 2.2f)
        {
            goreDone = true;
            Vector3 o = new Vector3(-80, 0, 0);
            for (int i = 0; i < 5; i++)
            {
                Vector3 c = o + new Vector3((i - 2) * 4.2f, 1.1f, 8);
                if (i == 1 || i == 3) { SpawnGibs(c, Color.HSVToRGB(.02f, .75f, .7f), i == 3 ? 2.2f : 1f); }
                else BloodBurst(c, new Vector3(0, .1f, 1), 30, 6f);
            }
        }
        else if (Time.time > showcaseAt && Time.time < showcaseAt + 0.5f && !System.IO.File.Exists("showcase.png")) ScreenCapture.CaptureScreenshot("F:/source/repos/q3d_showcase.png");
        else if (Time.time > showcaseAt + 2f) Application.Quit();
    }

    // ---------------------------------------------------------------- local player
    void Update()
    {
        if (!started) { PumpNet(); ConnectTick(); return; }
        PumpNet();
        if (showcase) ShowcaseTick();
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
        if (Input.GetKeyDown(KeyCode.Escape)) Cursor.lockState = CursorLockMode.None;

        float mx = 0, my = 0, hx = 0, vz = 0; bool sprint = false, jump = false, fire = false;
        if (ps.alive && (bot || Cursor.lockState == CursorLockMode.Locked))
        {
            mx = Input.GetAxis("Mouse X"); my = Input.GetAxis("Mouse Y");
            hx = Input.GetAxisRaw("Horizontal"); vz = Input.GetAxisRaw("Vertical");
            sprint = Input.GetKey(KeyCode.LeftShift); jump = Input.GetKeyDown(KeyCode.Space);
            fire = Input.GetMouseButton(0);
            if (bot) { mx = 1.5f; my = 0; hx = 0; vz = 1; fire = true; jump = false; }
        }
        yaw += mx * 2.2f;
        pitch = Mathf.Clamp(pitch - my * 2.2f, -85, 85);
        cc.transform.rotation = Quaternion.Euler(0, yaw, 0);
        cam.localRotation = Quaternion.Euler(pitch, 0, 0);
        cam.localPosition = Vector3.Lerp(cam.localPosition, new Vector3(0, ps.alive ? 0.7f : -0.7f, 0), Time.deltaTime * 6);

        Vector3 move = cc.transform.right * hx + cc.transform.forward * vz;
        if (move.sqrMagnitude > 1) move.Normalize();
        if (cc.isGrounded) { vy = -1f; if (jump) vy = 8f; }
        vy -= 22f * Time.deltaTime;
        cc.Move((move * (sprint ? 11f : 8f) + Vector3.up * vy) * Time.deltaTime);

        ps.pos = cc.transform.position; ps.yaw = yaw; ps.pitch = pitch;

        if (fire && Time.time >= nextFire && ps.ammo > 0 && phase == Phase.Playing)
        {
            nextFire = Time.time + 0.25f; flash = 1;
            if (role == NetRole.Client) SendFire(cam.forward); else HostFire(localId, cam.forward);
        }
    }

    void Teleport(Vector3 p)
    {
        cc.enabled = false; cc.transform.position = p; cc.enabled = true; vy = 0;
    }

    // ---------------------------------------------------------------- host-side rules (also used offline)
    void HostTick()
    {
        float t = Time.time;
        foreach (var p in players.Values)
            if (!p.alive && phase == Phase.Playing && t >= p.respawnAt) Respawn(p);

        foreach (var pk in pickups)
        {
            if (pk.gameObject.activeSelf)
            {
                foreach (var p in players.Values)
                {
                    if (!p.alive || (p.pos - pk.transform.position).sqrMagnitude > 2.5f) continue;
                    if (pk.isHealth) { if (p.health >= 100) continue; p.health = Mathf.Min(100, p.health + 35); }
                    else p.ammo = Mathf.Min(99, p.ammo + 20);
                    pk.gameObject.SetActive(false); pk.respawnAt = t + 20; break;
                }
            }
            else if (phase == Phase.Playing && t >= pk.respawnAt) pk.gameObject.SetActive(true);
        }

        // co-op: if the whole team is down, the level restarts
        if (mode == GameMode.Coop && phase == Phase.Playing)
        {
            bool allDead = players.Count > 0 && players.Values.All(p => !p.alive);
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
        if (role == NetRole.Host) HostNetTick();
    }

    Vector3 PickSpawn(int exclude)
    {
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

    void Respawn(PlayerState p)
    {
        p.pos = PickSpawn(p.id); p.health = 100; p.ammo = 40; p.alive = true; p.spawnSeq++;
        p.ignoreInputUntil = Time.time + 0.5f;
        if (p.id == localId) Teleport(p.pos);
    }

    public void ApplyDamage(int victimId, int dmg, int attackerId)
    {
        if (role == NetRole.Client || phase != Phase.Playing) return;
        if (!players.TryGetValue(victimId, out var v) || !v.alive) return;
        v.health -= dmg;
        if (victimId == localId) hurt = 1;
        if (v.health > 0) return;
        v.health = 0; v.alive = false; v.deaths++;
        v.respawnAt = Time.time + (mode == GameMode.Pvp ? 3f : 5f);
        if (mode == GameMode.Pvp && attackerId >= 0 && attackerId != victimId && players.TryGetValue(attackerId, out var a))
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

    // After a cleared level (co-op) or a finished round (PvP) move on to the next of the 12 levels.
    void NextRound()
    {
        if (mode == GameMode.Coop)
        {
            if (level >= QuakerLevels.Count - 1) { level = 0; foreach (var p in players.Values) { p.kills = 0; p.deaths = 0; } }
            else level++;
        }
        else
        {
            level = (level + 1) % QuakerLevels.Count;
            foreach (var p in players.Values) { p.kills = 0; p.deaths = 0; }
        }
        StartLevel();
    }

    void StartLevel()
    {
        phase = Phase.Playing; winnerId = -1;
        LoadLevel(level);
        foreach (var p in players.Values) Respawn(p);
    }

    void HostFire(int id, Vector3 dir)
    {
        if (!players.TryGetValue(id, out var p)) return;
        if (!p.alive || phase != Phase.Playing || Time.time - p.lastFire < 0.2f || p.ammo <= 0) return;
        if (dir.sqrMagnitude < 0.5f) return;
        dir.Normalize(); p.lastFire = Time.time; p.ammo--;

        Physics.SyncTransforms();
        Vector3 from = p.pos + Vector3.up * 0.7f, to = from + dir * 100f; bool hit = false;
        var hits = Physics.RaycastAll(from, dir, 100f, ~0, QueryTriggerInteraction.Ignore);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        foreach (var h in hits)
        {
            var av = h.collider.GetComponentInParent<PlayerAvatar>();
            if (av != null)
            {
                if (av.id == id || mode != GameMode.Pvp) continue;
                to = h.point; hit = true; ApplyDamage(av.id, Random.Range(25, 40), id); break;
            }
            var e = h.collider.GetComponentInParent<Enemy>();
            if (e != null) { to = h.point; hit = true; e.Damage(Random.Range(25, 40), id); break; }
            to = h.point; break;
        }
        BroadcastShot(id, from, to, hit);
    }

    // ---------------------------------------------------------------- effects
    public void SpawnShotFx(Vector3 from, Vector3 to, bool hit)
    {
        Vector3 d = to - from; float len = d.magnitude; if (len < 0.01f) return;
        Vector3 start = from + d / len * 0.6f + Vector3.down * 0.25f;
        var t = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Destroy(t.GetComponent<Collider>());
        Vector3 dd = to - start;
        t.transform.position = (start + to) / 2; t.transform.rotation = Quaternion.LookRotation(dd);
        t.transform.localScale = new Vector3(0.03f, 0.03f, dd.magnitude);
        t.GetComponent<Renderer>().material = Mat(new Color(1f, .9f, .4f));
        Destroy(t, 0.07f);
        var s = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Destroy(s.GetComponent<Collider>());
        s.transform.position = to; s.transform.localScale = Vector3.one * (hit ? .3f : .14f);
        s.GetComponent<Renderer>().material = Mat(hit ? new Color(.9f, .1f, .05f) : new Color(.6f, .6f, .6f));
        Destroy(s, hit ? .18f : 1.5f);
        if (hit) BloodBurst(to, d / len, 16, 5f);
    }

    public Color AvatarColor(int id)
    {
        Color[] cols = { new Color(.2f, .5f, 1f), new Color(.2f, .8f, .4f), new Color(1f, .8f, .1f), new Color(.8f, .3f, 1f),
                         new Color(1f, .5f, .1f), new Color(.1f, .8f, .8f), new Color(1f, .4f, .7f), new Color(.75f, .75f, .75f) };
        return cols[id % cols.Length];
    }
}




