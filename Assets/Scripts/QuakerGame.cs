using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

// Quaker 3D - a tiny Quake-style arena shooter with solo, co-op and PvP over UDP.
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
    // '#' wall, '.' floor, 'P'/'S' spawn, 'E' enemy (co-op), 'H' health, 'A' ammo
    static readonly string[] Map =
    {
        "####################",
        "#P.....#...........#",
        "#......#....E.....S#",
        "#..##..#...........#",
        "#..#H..#####..######",
        "#..#.........S.....#",
        "#..#######..#####..#",
        "#.........E#.....#.#",
        "#.#######..#.A...#.#",
        "#.#.....#..#.....#.#",
        "#.#.E...#..#######.#",
        "#.#.....#.........S#",
        "#.#######..#####...#",
        "#..........#...#.E.#",
        "#####..#####...#...#",
        "#...#..#...#...#####",
        "#.E.#..#.A.#.......#",
        "#...#..#.S.#.......#",
        "#H.....#.....E....S#",
        "####################",
    };
    const float Cell = 4f, WallH = 4f;

    public NetRole role = NetRole.Offline;
    public GameMode mode = GameMode.Coop;
    public bool started;
    public int localId;
    public readonly Dictionary<int, PlayerState> players = new();
    public Phase phase; public int winnerId = -1; float phaseEnd;
    public readonly List<Enemy> enemies = new();
    readonly List<Pickup> pickups = new();
    readonly List<Vector3> spawns = new();

    Transform cam; CharacterController cc;
    float yaw, pitch, vy, nextFire, flash, hurt, nextLog;
    bool bot;
    Material baseMat, wallMat, floorMat, enemyMat;

    string playerName = "Player", joinIp = "127.0.0.1";

    void Start()
    {
        playerName = PlayerPrefs.GetString("q_name", "Player" + Random.Range(10, 99));
        joinIp = PlayerPrefs.GetString("q_ip", joinIp);
        ParseArgs();
    }

    void ParseArgs()
    {
        var a = System.Environment.GetCommandLineArgs();
        for (int i = 0; i < a.Length; i++)
        {
            string s = a[i].ToLowerInvariant();
            if (s == "-name" && i + 1 < a.Length) playerName = a[i + 1];
            else if (s == "-bot") bot = true;
        }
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
        PlayerPrefs.SetString("q_name", playerName);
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
        BuildMaterials();
        BuildLevel();
        RenderSettings.ambientLight = new Color(0.25f, 0.22f, 0.2f);
        RenderSettings.fog = true; RenderSettings.fogColor = new Color(0.06f, 0.05f, 0.05f);
        RenderSettings.fogMode = FogMode.ExponentialSquared; RenderSettings.fogDensity = 0.03f;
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

    // ---------------------------------------------------------------- level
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
        var m = new Material(baseMat) { color = tint };
        if (tex) { m.mainTexture = tex; m.mainTextureScale = tile ?? Vector2.one; }
        if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.05f);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.05f);
        return m;
    }

    void BuildMaterials()
    {
        // Borrow the render pipeline's default material so we never depend on Shader.Find in a build.
        var tmp = GameObject.CreatePrimitive(PrimitiveType.Cube);
        baseMat = tmp.GetComponent<Renderer>().sharedMaterial; Destroy(tmp);
        wallMat = Mat(Color.white, Tex(new Color(.38f, .3f, .24f), new Color(.2f, .15f, .12f), 64, 8));
        floorMat = Mat(Color.white, Tex(new Color(.25f, .25f, .27f), new Color(.15f, .15f, .17f), 64, 4), new Vector2(Map[0].Length * 2, Map.Length * 2));
        enemyMat = Mat(new Color(.7f, .15f, .1f));
    }

    void BuildLevel()
    {
        int h = Map.Length, w = Map[0].Length;
        var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        floor.transform.position = new Vector3(w * Cell / 2, -0.5f, h * Cell / 2);
        floor.transform.localScale = new Vector3(w * Cell, 1, h * Cell);
        floor.GetComponent<Renderer>().sharedMaterial = floorMat;
        var ceil = GameObject.CreatePrimitive(PrimitiveType.Cube);
        ceil.transform.position = new Vector3(w * Cell / 2, WallH + 0.5f, h * Cell / 2);
        ceil.transform.localScale = new Vector3(w * Cell, 1, h * Cell);
        ceil.GetComponent<Renderer>().sharedMaterial = wallMat;

        for (int z = 0; z < h; z++)
            for (int x = 0; x < w; x++)
            {
                char c = Map[z][x];
                Vector3 p = new Vector3((x + .5f) * Cell, 0, (z + .5f) * Cell);
                if (c == '#')
                {
                    var wl = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    wl.transform.position = p + Vector3.up * WallH / 2;
                    wl.transform.localScale = new Vector3(Cell, WallH, Cell);
                    wl.GetComponent<Renderer>().sharedMaterial = wallMat;
                }
                else if (c == 'P' || c == 'S') spawns.Add(p + Vector3.up * 1.1f);
                else if (c == 'E' && mode == GameMode.Coop) SpawnEnemy(p);
                else if (c == 'H' || c == 'A') SpawnPickup(p, c == 'H');
            }

        for (int z = 1; z < h; z += 4)
            for (int x = 1; x < w; x += 4)
                if (Map[z][x] != '#')
                {
                    var l = new GameObject("Light").AddComponent<Light>();
                    l.transform.position = new Vector3((x + .5f) * Cell, WallH - 0.6f, (z + .5f) * Cell);
                    l.type = LightType.Point; l.range = 14; l.intensity = 1.6f;
                    l.color = new Color(1f, .7f, .4f);
                }

        var pl = new GameObject("Player");
        pl.transform.position = spawns[0];
        cc = pl.AddComponent<CharacterController>();
        cc.height = 2f; cc.radius = 0.4f; cc.center = Vector3.zero;
        var pa = pl.AddComponent<PlayerAvatar>(); pa.id = localId; pa.isLocal = true;
        var camGo = new GameObject("Camera"); camGo.tag = "MainCamera";
        camGo.AddComponent<AudioListener>();
        var cm = camGo.AddComponent<Camera>(); cm.fieldOfView = 80; cm.nearClipPlane = 0.05f;
        cm.clearFlags = CameraClearFlags.SolidColor; cm.backgroundColor = Color.black;
        foreach (var old in Object.FindObjectsByType<Camera>(FindObjectsSortMode.None))
            if (old != cm) old.gameObject.SetActive(false);
        cam = camGo.transform; cam.SetParent(pl.transform, false); cam.localPosition = new Vector3(0, 0.7f, 0);
    }

    void SpawnEnemy(Vector3 p)
    {
        var g = new GameObject("Enemy");
        g.transform.position = p + Vector3.up * 1.1f;
        var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        body.transform.SetParent(g.transform, false); body.transform.localScale = new Vector3(1, 1.1f, 1);
        body.GetComponent<Renderer>().sharedMaterial = enemyMat;
        var eye = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        eye.transform.SetParent(g.transform, false); eye.transform.localPosition = new Vector3(0, .6f, .4f);
        eye.transform.localScale = Vector3.one * .35f;
        eye.GetComponent<Renderer>().material = Mat(Color.yellow);
        Destroy(eye.GetComponent<Collider>());
        var e = g.AddComponent<Enemy>();
        e.game = this; e.body = body.GetComponent<Renderer>(); e.home = g.transform.position; e.netPos = e.home;
        enemies.Add(e);
    }

    void SpawnPickup(Vector3 p, bool hp)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        g.transform.position = p + Vector3.up * 0.8f; g.transform.localScale = Vector3.one * .6f;
        g.GetComponent<Collider>().isTrigger = true;
        g.GetComponent<Renderer>().material = Mat(hp ? new Color(.2f, 1f, .3f) : new Color(1f, .8f, .2f));
        var pk = g.AddComponent<Pickup>(); pk.isHealth = hp;
        pickups.Add(pk);
    }

    // ---------------------------------------------------------------- local player
    void Update()
    {
        if (!started) { PumpNet(); ConnectTick(); return; }
        PumpNet();
        LocalUpdate();
        SyncAvatars();
        if (role == NetRole.Client) ClientTick(); else HostTick();
        if (Time.time > nextLog)
        {
            nextLog = Time.time + 5;
            Debug.Log($"[Quaker] role={role} mode={mode} players={players.Count} enemiesAlive={enemies.FindAll(e => !e.dead).Count} phase={phase} scores={string.Join(",", players.Values.Select(p => p.name + ":" + p.kills + "/" + p.deaths))}");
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

        if (phase == Phase.Over && t >= phaseEnd) ResetRound();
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

    void ResetRound()
    {
        phase = Phase.Playing; winnerId = -1;
        foreach (var e in enemies) e.ResetEnemy();
        foreach (var pk in pickups) pk.gameObject.SetActive(true);
        foreach (var p in players.Values) { p.kills = 0; p.deaths = 0; Respawn(p); }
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
    }

    public Material AvatarMat(int id)
    {
        Color[] cols = { new Color(.2f, .5f, 1f), new Color(.2f, .9f, .4f), new Color(1f, .8f, .1f), new Color(.8f, .3f, 1f),
                         new Color(1f, .5f, .1f), new Color(.1f, .9f, .9f), new Color(1f, .4f, .7f), new Color(.8f, .8f, .8f) };
        return Mat(cols[id % cols.Length]);
    }
}

