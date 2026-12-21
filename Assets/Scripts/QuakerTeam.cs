using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Team Battle: Red against Blue, nine classes, capture the enemy flag. Up to 18 players.
public class ClassDef
{
    public string name, blurb; public int hp; public float speed; public int[] guns, ammo; public int armorTier;
}

public partial class QuakerGame
{
    public const int TeamMax = 18;
    public static int tmCaps = 3, tmMinutes = 10; public static bool tmFriendly, tmField = true;      // host settings, set on the Multiplayer page
    public static readonly string[] TeamNames = { "RED", "BLUE" };
    public static Color TeamColor(int t) => t == 0 ? new Color(.95f, .22f, .18f) : new Color(.25f, .5f, 1f);

    // Weapon numbers: 0 pistol, 1 shotgun, 2 machine gun, 3 rocket launcher, 4 plasma rifle, 5 railgun, 6 flamethrower, 7 chainsaw, 8 minigun, 9 lightning gun
    public static readonly ClassDef[] Classes =
    {
        new ClassDef { name = "Runner",     hp = 85,  speed = 1.35f, guns = new[] { 0, 1 },    ammo = new[] { 200, 40 },  armorTier = -1, blurb = "Fastest class, double jump. Fast flag carrier." },
        new ClassDef { name = "Trooper",    hp = 125, speed = .95f,  guns = new[] { 0, 1, 3 }, ammo = new[] { 150, 30, 24 }, armorTier = 1, blurb = "All-rounder with rockets and armor." },
        new ClassDef { name = "Burner",     hp = 110, speed = 1.05f, guns = new[] { 0, 6 },    ammo = new[] { 150, 450 }, armorTier = -1, blurb = "Flamethrower. Deadly up close." },
        new ClassDef { name = "Bomber",     hp = 110, speed = 1.0f,  guns = new[] { 0, 3 },    ammo = new[] { 150, 45 },  armorTier = -1, blurb = "Rockets with a bigger, stronger blast." },
        new ClassDef { name = "Tank",       hp = 220, speed = .7f,   guns = new[] { 0, 1, 8 }, ammo = new[] { 100, 30, 450 }, armorTier = 2, blurb = "Slow and tough, with a minigun." },
        new ClassDef { name = "Builder",    hp = 120, speed = 1.0f,  guns = new[] { 0, 1, 7 }, ammo = new[] { 150, 40, 1 }, armorTier = 0, blurb = "Chainsaw. Refills ammo of nearby teammates." },
        new ClassDef { name = "Healer",     hp = 110, speed = 1.05f, guns = new[] { 0, 4 },    ammo = new[] { 200, 300 }, armorTier = -1, blurb = "Heals nearby teammates. Plasma rifle." },
        new ClassDef { name = "Marksman",   hp = 80,  speed = 1.0f,  guns = new[] { 0, 5 },    ammo = new[] { 200, 30 },  armorTier = -1, blurb = "Railgun. Hold right mouse to zoom." },
        new ClassDef { name = "Infiltrator", hp = 90, speed = 1.15f, guns = new[] { 0, 2 },    ammo = new[] { 150, 300 }, armorTier = -1, blurb = "Press left Ctrl to turn invisible to the enemy (toggle)." },
    };

    // match state (host owns it, clients copy it from the snapshots)
    public int[] teamScore = new int[2]; int capLimit = 3; float matchEnd = -1;
    int[] flagState = new int[2];                 // per flag (flag 0 is Red's): 0 at base, 1 carried, 2 dropped
    int[] flagCarrier = { -1, -1 };
    Vector3[] flagPos = new Vector3[2], flagHome = new Vector3[2];
    float[] flagReturnAt = new float[2];
    GameObject[] flagObj = new GameObject[2];
    readonly List<Vector3>[] teamSpawns = { new List<Vector3>(), new List<Vector3>() };
    string eventText = ""; float eventUntil;
    bool classMenu; int myNextCls = 1; float nextSupply; int airJumps; bool wantCloak, cloakToggle;
    static int botClass = -1;

    public static string ModeName(GameMode m) => m == GameMode.Pvp ? "PvP Deathmatch" : m == GameMode.Team ? "Team Battle" : "Co-op";
    int MaxPlayersNow => mode == GameMode.Team ? TeamMax : MaxPlayers;
    bool IsPvpLike => mode != GameMode.Coop;
    public int MaxHp(PlayerState p) => mode == GameMode.Team ? Classes[Mathf.Clamp(p.cls, 0, Classes.Length - 1)].hp : 100;
    ClassDef ClassOf(int id) => players.TryGetValue(id, out var p) && mode == GameMode.Team ? Classes[Mathf.Clamp(p.cls, 0, Classes.Length - 1)] : null;
    int CountTeam(int t) { int n = 0; foreach (var p in players.Values) if (!p.ghost && !p.isBot && p.team == t) n++; return n; }      // people only: bots do not count for team balance
    int CountTeamAll(int t) { int n = 0; foreach (var p in players.Values) if (!p.ghost && p.team == t) n++; return n; }
    int HumanPlayers { get { int n = 0; foreach (var p in players.Values) if (!p.ghost && !p.isBot) n++; return n; } }
    int BalancedTeam() => CountTeam(1) < CountTeam(0) ? 1 : 0;

    // who can this shooter hurt?
    bool CanHurt(PlayerState s, int victimId)
    {
        if (s.id == victimId) return false;
        if (mode == GameMode.Pvp) return true;
        if (mode == GameMode.Team) return players.TryGetValue(victimId, out var v) && (tmFriendly || v.team != s.team);
        return false;
    }
    int Scale(PlayerState p, int dmg) => dmg;

    // ---------------------------------------------------------------- level set-up (both host and clients)
    void SetupTeamLevel()
    {
        flagObj[0] = flagObj[1] = null;
        if (mode != GameMode.Team) return;
        Vector3 A = spawns[0], B = spawns[spawns.Count - 1]; float best = -1;
        for (int i = 0; i < spawns.Count; i++)
            for (int j = i + 1; j < spawns.Count; j++)
            {
                if (spawns[i].y > UY * .5f || spawns[j].y > UY * .5f) continue;
                float d = new Vector2(spawns[i].x - spawns[j].x, spawns[i].z - spawns[j].z).magnitude;
                if (d > best) { best = d; A = spawns[i]; B = spawns[j]; }
            }
        flagHome[0] = A - Vector3.up * 1.1f; flagHome[1] = B - Vector3.up * 1.1f;
        if (outdoor) { flagHome[0] = outFlag[0]; flagHome[1] = outFlag[1]; }                 // the Open Field has its flags and spawn halls marked on the map
        for (int t = 0; t < 2; t++)
        {
            teamSpawns[t].Clear();
            if (outdoor) teamSpawns[t].AddRange(outSpawn[t]);
            else foreach (var c in openCells)
            {
                float d = new Vector2(c.x - flagHome[t].x, c.z - flagHome[t].z).magnitude;
                if (Mathf.Abs(c.y - flagHome[t].y) < 1f && d < 9f && d > 2.2f) teamSpawns[t].Add(c + Vector3.up * 1.1f);
            }
            if (teamSpawns[t].Count == 0) teamSpawns[t].Add(flagHome[t] + Vector3.up * 1.1f);
            flagObj[t] = BuildFlag(t);
            flagState[t] = 0; flagCarrier[t] = -1; flagPos[t] = flagHome[t]; flagObj[t].transform.position = flagHome[t];
        }
        if (role != NetRole.Client) { teamScore[0] = teamScore[1] = 0; capLimit = tmCaps; matchEnd = tmMinutes > 0 ? Time.time + tmMinutes * 60f : -1f; }
        foreach (var p in players.Values) p.hasFlag = false;
    }

    GameObject BuildFlag(int t)
    {
        Color col = TeamColor(t);
        var root = new GameObject("Flag " + TeamNames[t]); root.transform.SetParent(levelRoot.transform);
        GameObject Part(PrimitiveType pt, Vector3 pos, Vector3 scale, Material m)
        {
            var g = GameObject.CreatePrimitive(pt); DestroyImmediate(g.GetComponent<Collider>());
            g.transform.SetParent(root.transform, false); g.transform.localPosition = pos; g.transform.localScale = scale; g.GetComponent<Renderer>().sharedMaterial = m; return g;
        }
        Part(PrimitiveType.Cylinder, new Vector3(0, 1.3f, 0), new Vector3(.09f, 1.3f, .09f), Solid(new Color(.75f, .75f, .8f)));
        var banner = Mat(col); if (banner.HasProperty("_EmissionColor")) { banner.EnableKeyword("_EMISSION"); banner.SetColor("_EmissionColor", col * .55f); }      // a strong glow burns the banner out to white
        Part(PrimitiveType.Cube, new Vector3(0, 2.15f, .5f), new Vector3(.05f, .75f, 1f), banner);
        var lg = new GameObject("FlagLight"); lg.transform.SetParent(root.transform, false); lg.transform.localPosition = new Vector3(0, 2f, 0);
        var l = lg.AddComponent<Light>(); l.type = LightType.Point; l.range = 9; l.intensity = 1.4f; l.color = col;
        // a glowing ring on the floor marks the base
        var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder); DestroyImmediate(ring.GetComponent<Collider>());
        ring.transform.SetParent(levelRoot.transform); ring.transform.position = flagHome[t] + Vector3.up * .03f; ring.transform.localScale = new Vector3(3.4f, .012f, 3.4f);
        ring.GetComponent<Renderer>().sharedMaterial = Glow(col * .7f);
        return root;
    }

    void FlagVisuals()
    {
        if (mode != GameMode.Team) return;
        for (int t = 0; t < 2; t++)
        {
            if (flagObj[t] == null) continue;
            var tr = flagObj[t].transform;
            tr.position = role == NetRole.Client ? Vector3.Lerp(tr.position, flagPos[t], Mathf.Clamp01(Time.deltaTime * 14f)) : flagPos[t];
            tr.Rotate(0, 60f * Time.deltaTime, 0);
        }
    }

    bool InHeadquarters(Vector3 c) => (new Vector2(c.x - flagHome[0].x, c.z - flagHome[0].z).magnitude < 18f || new Vector2(c.x - flagHome[1].x, c.z - flagHome[1].z).magnitude < 18f) && Mathf.Abs(c.y - 1.1f - flagHome[0].y) < 6f;

    Vector3 TeamSpawn(PlayerState p)
    {
        var list = teamSpawns[p.team & 1]; Vector3 pick = list[0]; float bestD = -1;
        for (int i = 0; i < 8; i++)
        {
            var c = list[Random.Range(0, list.Count)]; float d = 1000f;
            foreach (var q in players.Values) if (q.id != p.id && q.alive && !q.ghost) d = Mathf.Min(d, (q.pos - c).sqrMagnitude);
            if (d > bestD) { bestD = d; pick = c; }
            if (d > 6f) break;
        }
        return pick;
    }

    void ApplyClass(PlayerState p)
    {
        p.cls = Mathf.Clamp(p.nextCls, 0, Classes.Length - 1); var c = Classes[p.cls];
        p.owned = 0; for (int k = 0; k < Weapons.Count; k++) p.ammos[k] = 0;
        for (int i = 0; i < c.guns.Length; i++) { p.owned |= (ushort)(1 << c.guns[i]); p.ammos[c.guns[i]] = c.ammo[i]; }
        p.armorTier = c.armorTier; p.armor = c.armorTier >= 0 ? Armors.All[c.armorTier].points : 0;
        p.health = c.hp; p.cloakE = 6f; p.cloak = false; p.cloakWant = false;
        if (p.id == localId) { lastOwned = p.owned; SelectWeapon(c.guns[c.guns.Length - 1]); airJumps = 1; }
    }

    // ---------------------------------------------------------------- choosing a class / team
    void ChooseClass(int cls, int team)
    {
        myNextCls = cls;
        if (role == NetRole.Client) { var w = Begin(Msg.Choose); w.Write((byte)cls); w.Write((byte)team); SendTo(serverEp); }
        else if (players.TryGetValue(localId, out var p)) HostChoose(p, cls, team);
    }

    void HostChoose(PlayerState p, int cls, int team)
    {
        if (mode != GameMode.Team || p.ghost) return;
        p.nextCls = Mathf.Clamp(cls, 0, Classes.Length - 1);
        bool force = false;
        if (team < 2 && team != p.team && CountTeam(team) < CountTeam(p.team))
        {
            if (p.hasFlag) DropFlag(p);
            p.team = team; force = true;
        }
        if (p.alive && phase == Phase.Playing)
        {
            Vector3 home = flagHome[p.team & 1];
            if (force || new Vector2(p.pos.x - home.x, p.pos.z - home.z).magnitude < 12f && Mathf.Abs(p.pos.y - 1.1f - home.y) < 2f) Respawn(p);   // in your own base: change at once
        }
    }

    // ---------------------------------------------------------------- host: the match
    void HostTeamTick()
    {
        float t = Time.time, dt = Time.deltaTime;
        if (phase != Phase.Playing) { FlagVisuals(); return; }
        foreach (var h in players.Values)
        {
            if (h.ghost || !h.alive) continue;
            if (h.cls == 6)                                                  // Healer: heals nearby teammates
                foreach (var q in players.Values)
                    if (q != h && q.alive && !q.ghost && q.team == h.team && q.health < MaxHp(q) && (q.pos - h.pos).sqrMagnitude < 81f)
                    { q.acc += 8f * dt; int a = (int)q.acc; if (a > 0) { q.acc -= a; q.health = Mathf.Min(MaxHp(q), q.health + a); } }
            if (h.cls == 5 && t >= nextSupply)                               // Builder: tops up the ammo of nearby teammates
            {
                foreach (var q in players.Values)
                    if (q != h && q.alive && !q.ghost && q.team == h.team && (q.pos - h.pos).sqrMagnitude < 49f)
                        for (int w = 0; w < Weapons.Count; w++)
                            if (((q.owned >> w) & 1) != 0 && Weapons.All[w].kind != 4) q.ammos[w] = Mathf.Min(Weapons.All[w].maxAmmo, q.ammos[w] + Mathf.Max(1, Weapons.All[w].boxAmmo / 6));
            }
            if (h.cls == 8)                                                  // Infiltrator: invisible while the cloak lasts
            {
                if (h.cloakWant && h.cloakE > 0f) { h.cloak = true; h.cloakE -= dt; if (h.cloakE <= 0f) { h.cloakE = 0f; h.cloak = false; } }
                else { h.cloak = false; h.cloakE = Mathf.Min(6f, h.cloakE + .7f * dt); }
            }
        }
        if (t >= nextSupply) nextSupply = t + 1f;

        for (int f = 0; f < 2; f++)
        {
            if (flagState[f] == 1)
            {
                if (!players.TryGetValue(flagCarrier[f], out var c) || !c.alive) { DropFlagIndex(f, players.TryGetValue(flagCarrier[f], out var c2) ? c2.pos : flagPos[f]); }
                else flagPos[f] = c.pos - Vector3.up * 1.0f - Quaternion.Euler(0, c.yaw, 0) * Vector3.forward * .55f;
            }
            foreach (var p in players.Values)
            {
                if (p.ghost || !p.alive || flagState[f] == 1 && p.team != f) continue;
                if (!NearFlag(p, flagPos[f])) continue;
                if (p.team == f)
                {
                    if (flagState[f] == 2) { ReturnFlag(f); Announce($"{p.name} returned the {TeamNames[f]} flag"); }
                    else if (flagState[f] == 0 && p.hasFlag) Capture(p);
                }
                else if (flagState[f] != 1 && !p.hasFlag)
                {
                    flagState[f] = 1; flagCarrier[f] = p.id; p.hasFlag = true;
                    Announce($"{p.name} took the {TeamNames[f]} flag!");
                }
            }
            if (flagState[f] == 2 && t >= flagReturnAt[f]) { ReturnFlag(f); Announce($"The {TeamNames[f]} flag returned to its base"); }
        }
        if (teamScore[0] >= capLimit) SetOver(100);
        else if (teamScore[1] >= capLimit) SetOver(101);
        else if (matchEnd > 0 && t >= matchEnd) SetOver(teamScore[0] > teamScore[1] ? 100 : teamScore[1] > teamScore[0] ? 101 : -1);
        FlagVisuals();
    }

    bool NearFlag(PlayerState p, Vector3 fp)
    {
        return new Vector2(p.pos.x - fp.x, p.pos.z - fp.z).magnitude < 1.8f && Mathf.Abs(p.pos.y - 1.1f - fp.y) < 2.2f;
    }

    void Capture(PlayerState p)
    {
        int enemy = 1 - p.team; p.hasFlag = false; ReturnFlag(enemy);
        teamScore[p.team]++; p.kills += 3;
        Announce($"{p.name} captured the {TeamNames[enemy]} flag!  {TeamNames[p.team]} scores");
    }

    void ReturnFlag(int f)
    {
        if (flagCarrier[f] >= 0 && players.TryGetValue(flagCarrier[f], out var c)) c.hasFlag = false;
        flagState[f] = 0; flagCarrier[f] = -1; flagPos[f] = flagHome[f];
    }

    void DropFlag(PlayerState p)
    {
        for (int f = 0; f < 2; f++) if (flagCarrier[f] == p.id) DropFlagIndex(f, p.pos);
        p.hasFlag = false;
    }

    void DropFlagIndex(int f, Vector3 at)
    {
        if (flagCarrier[f] >= 0 && players.TryGetValue(flagCarrier[f], out var c)) { c.hasFlag = false; Announce($"{c.name} dropped the {TeamNames[f]} flag"); }
        flagState[f] = 2; flagCarrier[f] = -1; flagReturnAt[f] = Time.time + 20f;
        flagPos[f] = new Vector3(at.x, Mathf.Max(flagHome[f].y, at.y - 1.1f), at.z);
    }

    void Announce(string s) { eventText = s; eventUntil = Time.time + 4f; Debug.Log("[Quaker] " + s); }

    // ---------------------------------------------------------------- network: match block in every snapshot
    void WriteTeamBlock(System.IO.BinaryWriter w, float t)
    {
        w.Write((byte)teamScore[0]); w.Write((byte)teamScore[1]); w.Write((byte)capLimit);
        w.Write(matchEnd > 0 ? Mathf.Max(0f, matchEnd - t) : -1f);
        for (int f = 0; f < 2; f++) { w.Write((byte)flagState[f]); w.Write((sbyte)flagCarrier[f]); W(w, flagPos[f]); }
        w.Write(t < eventUntil ? eventText : "");
    }

    void ReadTeamBlock(System.IO.BinaryReader r)
    {
        teamScore[0] = r.ReadByte(); teamScore[1] = r.ReadByte(); capLimit = r.ReadByte();
        float rem = r.ReadSingle(); matchEnd = rem >= 0 ? Time.time + rem : -1f;
        for (int f = 0; f < 2; f++) { flagState[f] = r.ReadByte(); flagCarrier[f] = r.ReadSByte(); flagPos[f] = RV(r); }
        string ev = r.ReadString(); if (ev.Length > 0 && ev != eventText) { eventText = ev; eventUntil = Time.time + 4f; }
    }

    // ---------------------------------------------------------------- local player extras
    void TeamLocalInput(PlayerState ps, ref float speedMul, ref bool jump, ref bool fire)
    {
        if (tmTest) TeamTestTick(ps);
        if (rjTest) RjTestTick(ps);
        if (stanceTest) StanceTestTick(ps);
        if ((Input.GetKeyDown(KeyCode.C) || QuakerPad.Down(PadAct.ClassMenu)) && ps != null && QuakerCursor.lockState == CursorLockMode.Locked) { classMenu = true; QuakerCursor.lockState = CursorLockMode.None; }
        var cl = Classes[Mathf.Clamp(ps.cls, 0, Classes.Length - 1)];
        speedMul = cl.speed;
        bool rmb = ps.alive && (bot || QuakerCursor.lockState == CursorLockMode.Locked) && (Input.GetMouseButton(1) || QuakerPad.Held(PadAct.Zoom));
        if (!bot && ps.cls == 8 && ps.alive && QuakerCursor.lockState == CursorLockMode.Locked && Input.GetKeyDown(KeyCode.LeftControl)) cloakToggle = !cloakToggle;      // Left Ctrl switches the cloak on and off
        if (bot || ps.cls != 8 || !ps.alive || ps.cloakE <= 0f) cloakToggle = false;
        wantCloak = (rmb || cloakToggle) && ps.cls == 8;
        ps.cloakWant = wantCloak;
        if (wantCloak && ps.cloak) fire = false;
        var camc = cam ? cam.GetComponent<Camera>() : null;
        if (camc) camc.fieldOfView = Mathf.Lerp(camc.fieldOfView, rmb && ps.cls == 7 ? 22f : QuakerSettings.fov, Time.deltaTime * 12f);
    }

    void DrawClassMenu()
    {
        if (menuBtn == null) menuBtn = new GUIStyle(GUI.skin.button) { fontSize = 22 };
        var ps = players[localId];
        float w = Mathf.Min(820, Screen.width - 20), h = Mathf.Min(560, Screen.height - 20);
        GUI.color = new Color(0, 0, 0, .75f); GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture); GUI.color = Color.white;
        GUILayout.BeginArea(new Rect((Screen.width - w) / 2, (Screen.height - h) / 2, w, h), GUI.skin.box);
        GUI.color = TeamColor(ps.team); GUILayout.Label($"{TeamNames[ps.team]} TEAM  -  choose your class", big); GUI.color = Color.white;
        var cell = new GUIStyle(GUI.skin.button) { fontSize = 15, alignment = TextAnchor.UpperLeft, wordWrap = true, richText = true };
        for (int row = 0; row < 3; row++)
        {
            GUILayout.BeginHorizontal();
            for (int col = 0; col < 3; col++)
            {
                int i = row * 3 + col; var c = Classes[i];
                string guns = string.Join(", ", c.guns.Where(g => g != 0).Select(g => Weapons.All[g].name));
                GUI.color = i == myNextCls ? new Color(1f, .9f, .4f) : Color.white;
                bool botHeld = false; foreach (var q in players.Values) if (q.isBot && q.team == ps.team && q.cls == i) botHeld = true;
                if (GUILayout.Button($"<b><size=20>{c.name}</size></b>{(botHeld ? "   <color=#e8a030>(bot - take over)</color>" : "")}\n{c.hp} health, speed {c.speed:0.00}x\n{guns}\n{c.blurb}", cell, GUILayout.Height(120)))
                { ChooseClass(i, 255); classMenu = false; QuakerCursor.lockState = CursorLockMode.Locked; }
                GUI.color = Color.white;
            }
            GUILayout.EndHorizontal();
        }
        GUILayout.BeginHorizontal();
        int other = 1 - ps.team;
        GUI.enabled = CountTeam(other) < CountTeam(ps.team);
        if (GUILayout.Button($"Switch to {TeamNames[other]}  ({CountTeam(0)} red, {CountTeam(1)} blue)", menuBtn, GUILayout.Height(40))) { ChooseClass(myNextCls, other); }
        GUI.enabled = true;
        if (GUILayout.Button("Close", menuBtn, GUILayout.Height(40))) { classMenu = false; QuakerCursor.lockState = CursorLockMode.Locked; }
        GUILayout.EndHorizontal();
        GUILayout.Label("A new class starts when you next respawn (at once if you are in your own base).  [C] opens this menu.", center);
        GUILayout.EndArea();
    }

    void DrawTeamHud(PlayerState ps, float sc)
    {
        var mid = new GUIStyle(big) { fontSize = Mathf.RoundToInt(34 * sc), alignment = TextAnchor.UpperCenter };
        float cx = Screen.width / 2f;
        GUI.color = TeamColor(0); GUI.Label(new Rect(cx - 220, 6, 200, 50), "RED " + teamScore[0], new GUIStyle(mid) { alignment = TextAnchor.UpperRight });
        GUI.color = Color.white; GUI.Label(new Rect(cx - 20, 6, 40, 50), ":", mid);
        GUI.color = TeamColor(1); GUI.Label(new Rect(cx + 20, 6, 200, 50), teamScore[1] + " BLUE", new GUIStyle(mid) { alignment = TextAnchor.UpperLeft });
        GUI.color = Color.white;
        string sub = $"first to {capLimit}";
        if (matchEnd > 0) { int s = Mathf.Max(0, Mathf.CeilToInt(matchEnd - Time.time)); sub += $"   {s / 60}:{s % 60:00}"; }
        GUI.Label(new Rect(cx - 150, 50 * sc, 300, 26), sub, new GUIStyle(tag) { alignment = TextAnchor.UpperCenter, fontSize = Mathf.RoundToInt(16 * sc) });
        for (int f = 0; f < 2; f++)
        {
            string st = flagState[f] == 0 ? "at base" : flagState[f] == 1 ? "TAKEN" + (players.TryGetValue(flagCarrier[f], out var c) ? " by " + c.name : "") : "DROPPED";
            GUI.color = TeamColor(f); GUI.Label(new Rect(cx - 215 + f * 220, 76 * sc, 215, 30 * sc), $"{TeamNames[f]} flag: {st}", new GUIStyle(tag) { fontSize = Mathf.RoundToInt(15 * sc), alignment = TextAnchor.MiddleCenter, padding = new RectOffset(2, 2, 4, 4) });
        }
        GUI.color = Color.white;
        if (Time.time < eventUntil) { GUI.color = Color.yellow; GUI.Label(new Rect(cx - 450, 102 * sc, 900, 56 * sc), eventText, new GUIStyle(tag) { fontSize = Mathf.RoundToInt(24 * sc), alignment = TextAnchor.MiddleCenter, padding = new RectOffset(4, 4, 6, 6), wordWrap = true }); GUI.color = Color.white; }
        if (ps.hasFlag) { GUI.color = TeamColor(1 - ps.team); GUI.Label(new Rect(0, Screen.height * .66f, Screen.width, 64 * sc), "YOU HAVE THE ENEMY FLAG - run it back to your base!", new GUIStyle(tag) { fontSize = Mathf.RoundToInt(26 * sc), alignment = TextAnchor.MiddleCenter, padding = new RectOffset(4, 4, 8, 8) }); GUI.color = Color.white; }
        if (ps.cls == 8) { GUI.color = ps.cloak ? Color.cyan : Color.white; GUI.Label(new Rect(20, Screen.height - 150 * sc, 300, 26), (ps.cloak ? "CLOAKED  " : "Cloak (left Ctrl)  ") + Mathf.CeilToInt(ps.cloakE) + "s", tag); GUI.color = Color.white; }
        GUI.Label(new Rect(20, Screen.height - 128 * sc, 400, 26), "Class: " + Classes[Mathf.Clamp(ps.cls, 0, Classes.Length - 1)].name + "   [C] change class", tag);
    }

    void DrawTeamScoreboard()
    {
        float w = 760, h = 90 + Mathf.Max(CountTeamAll(0), CountTeamAll(1)) * 26;
        GUILayout.BeginArea(new Rect((Screen.width - w) / 2, 110, w, h), GUI.skin.box);
        GUILayout.Label($"RED {teamScore[0]}  :  {teamScore[1]} BLUE", center);
        GUILayout.BeginHorizontal();
        for (int t = 0; t < 2; t++)
        {
            GUILayout.BeginVertical(GUILayout.Width(w / 2 - 12));
            GUI.color = TeamColor(t); GUILayout.Label(TeamNames[t] + " TEAM"); GUI.color = Color.white;
            foreach (var p in players.Values.Where(q => !q.ghost && q.team == t).OrderByDescending(q => q.kills).ThenBy(q => q.deaths))
                GUILayout.Label($"{(p.id == localId ? "> " : "  ")}{p.name}  [{Classes[Mathf.Clamp(p.cls, 0, Classes.Length - 1)].name}]   K {p.kills}  D {p.deaths}");
            GUILayout.EndVertical();
        }
        GUILayout.EndHorizontal();
        GUILayout.EndArea();
    }
}

// test hook (-tmtest): the local player walks to the enemy flag, then back to its own base, and the log shows the capture
public partial class QuakerGame
{
    static bool tmTest; int tmStage;
    void TeamTestTick(PlayerState ps)
    {
        if (!ps.alive || role == NetRole.Client) return;
        int enemy = 1 - ps.team;
        if (tmStage == 0 && Time.time > 6f) { tmStage = 1; Teleport(flagHome[enemy] + Vector3.up * 1.1f); Debug.Log("[Quaker] TEST: at the enemy flag"); }
        else if (tmStage == 1 && Time.time > 8f) { tmStage = 2; Debug.Log($"[Quaker] TEST: hasFlag={ps.hasFlag} state={flagState[enemy]}"); Teleport(flagHome[ps.team] + Vector3.up * 1.1f); }
        else if (tmStage == 2 && Time.time > 10f) { tmStage = 3; Debug.Log($"[Quaker] TEST: score red={teamScore[0]} blue={teamScore[1]} hasFlag={ps.hasFlag} flagState={flagState[enemy]}"); }
        else if (tmStage == 3 && Time.time > 11f) Application.Quit();
    }
}
