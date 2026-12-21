using System.Collections.Generic;
using UnityEngine;

// The outdoor Team Battle map ("Open Field"): a big grass field with solid buildings.
// Red headquarters in the west, Blue in the east, each with a flag room at the back and a spawn hall at the front.
// Between them: a town hall in the middle, two flank buildings, tall walls to make lanes and low crates for cover.
// Map characters: '#' wall, '.' open ground, ',' floor inside a building (it gets a roof),
//   'R' / 'U' the Red / Blue flag, 'r' / 'u' Red / Blue spawn points, 'H' health, 'A' ammo.
public static class OutdoorMap
{
    public const int W = 60, H = 40;
    public struct Prop { public float x, z, sx, sz, yaw; }
    public static readonly List<QuakerLevels.Link> Stairs = new List<QuakerLevels.Link>();

    public static string[] Build(out bool[,] roof, out List<Prop> crates)
    {
        var g = new char[H, W]; var rf = new bool[H, W]; crates = new List<Prop>();
        for (int z = 0; z < H; z++) for (int x = 0; x < W; x++) g[z, x] = '.';
        for (int x = 0; x < W; x++) { g[0, x] = '#'; g[H - 1, x] = '#'; }
        for (int z = 0; z < H; z++) { g[z, 0] = '#'; g[z, W - 1] = '#'; }

        void Box(int x0, int z0, int w, int h)
        {
            for (int z = z0; z < z0 + h; z++)
                for (int x = x0; x < x0 + w; x++)
                {
                    bool edge = z == z0 || z == z0 + h - 1 || x == x0 || x == x0 + w - 1;
                    g[z, x] = edge ? '#' : ','; rf[z, x] = !edge;
                }
        }
        void Door(int x, int z) { g[z, x] = ','; rf[z, x] = true; }
        void Put(int x, int z, char c) { g[z, x] = c; if (c != 'H' && c != 'A' && c != '.') rf[z, x] = true; }

        // ---- everything below is drawn for the west half only and mirrored to the east afterwards
        // Red headquarters: x 4..13, z 14..25
        Box(4, 14, 10, 12);
        for (int z = 15; z <= 24; z++) { g[z, 7] = '#'; rf[z, 7] = false; }              // wall between the flag room (west) and the spawn hall (east)
        Door(7, 17); Door(7, 18); Door(7, 21); Door(7, 22);                                   // doors into the flag room
        Door(13, 17); Door(13, 18); Door(13, 21); Door(13, 22);                               // front doors toward the field
        Door(10, 14); Door(10, 25);                                                           // side doors
        Put(5, 19, 'R'); Put(5, 20, ',');                                                     // the flag
        int[] sx = { 9, 11, 12 }, sz = { 16, 19, 23 };
        foreach (int x in sx) foreach (int z in sz) Put(x, z, 'r');                           // spawn hall
        Put(9, 20, 'H'); Put(11, 17, 'A');

        // Town hall in the middle: x 25..34, z 15..24 (the east half is the mirror image)
        Box(25, 15, 10, 10);
        Door(25, 19); Door(25, 20); Door(28, 15); Door(28, 24);
        Put(27, 18, 'H'); Put(27, 21, 'A'); Put(29, 19, 'H'); Put(29, 20, 'A');

        // Flank buildings: north x 21..38, z 4..9 and south z 30..35
        Box(21, 4, 18, 6); Door(26, 9); Door(26, 4); Door(21, 6); Door(29, 9); Put(24, 6, 'H'); Put(28, 6, 'A');
        Box(21, 30, 18, 6); Door(26, 30); Door(26, 35); Door(21, 33); Door(29, 30); Put(24, 33, 'H'); Put(28, 33, 'A');

        // tall free-standing walls that make lanes in the field
        for (int z = 8; z <= 10; z++) g[z, 16] = '#';
        for (int z = 29; z <= 31; z++) g[z, 16] = '#';
        for (int z = 17; z <= 22; z++) g[z, 20] = '#';
        for (int x = 17; x <= 19; x++) { g[3, x] = '#'; g[36, x] = '#'; }

        // pickups out in the field
        Put(17, 19, 'H'); Put(17, 20, 'A'); Put(18, 13, 'A'); Put(18, 26, 'A'); Put(12, 9, 'H'); Put(12, 30, 'H');

        // ---- mirror west -> east
        for (int z = 0; z < H; z++)
            for (int x = 0; x < W / 2; x++)
            {
                int mx = W - 1 - x; char c = g[z, x];
                g[z, mx] = c == 'R' ? 'U' : c == 'r' ? 'u' : c; rf[z, mx] = rf[z, x];
            }

        // low crates for cover, scattered on open ground (west half, mirrored)
        var rng = new System.Random(4242);
        for (int tries = 0, placed = 0; tries < 400 && placed < 26; tries++)
        {
            int x = rng.Next(14, W / 2), z = rng.Next(2, H - 2);
            bool clear = true;
            for (int dz = -1; dz <= 1 && clear; dz++) for (int dx = -1; dx <= 1; dx++) if (g[z + dz, x + dx] != '.') { clear = false; break; }
            if (!clear) continue;
            float cx = (x + .5f) * 4f + (float)(rng.NextDouble() - .5) * 1.5f, cz = (z + .5f) * 4f + (float)(rng.NextDouble() - .5) * 1.5f;
            float w = 1.6f + (float)rng.NextDouble() * 2.2f, d = 1.6f + (float)rng.NextDouble() * 1.4f, yaw = (float)rng.NextDouble() * 90f;
            crates.Add(new Prop { x = cx, z = cz, sx = w, sz = d, yaw = yaw });
            crates.Add(new Prop { x = W * 4f - cx, z = cz, sx = w, sz = d, yaw = -yaw });
            placed++;
        }

        // ---- stairs up to the roof inside every building (cells marked '=': no roof above them, bots do not walk there); each climbs 2 cells and ends on the roof slab
        Stairs.Clear();
        void Stair(int x, int z, int dx, int dz)
        {
            for (int i = 0; i < 2; i++) { g[z + dz * i, x + dx * i] = '='; rf[z + dz * i, x + dx * i] = false; }
            Stairs.Add(new QuakerLevels.Link { x = x, z = z, dx = dx, dz = dz, len = 2 });
        }
        Stair(8, 19, 0, 1); Stair(W - 1 - 8, 19, 0, 1);       // the two headquarters (spawn halls)
        Stair(26, 21, 0, 1);                                  // town hall
        Stair(23, 8, 1, 0); Stair(23, 31, 1, 0);              // the flank buildings

        roof = rf;
        var rows = new string[H];
        for (int z = 0; z < H; z++) { var sb = new System.Text.StringBuilder(W); for (int x = 0; x < W; x++) sb.Append(g[z, x]); rows[z] = sb.ToString(); }
        return rows;
    }
}

// Building the Open Field in the world, and the rocket-jump blast.
public partial class QuakerGame
{
    bool outdoor, levelGiven;
    readonly Vector3[] outFlag = new Vector3[2];
    readonly List<Vector3>[] outSpawn = { new List<Vector3>(), new List<Vector3>() };
    const float RoofLift = .4f;                                           // roofs sit a little above the wall tops, and you can walk on them
    static readonly Color SkyColor = new Color(.50f, .72f, .96f);
    static LevelTheme OutdoorTheme => new LevelTheme
    {
        wall = new Color(.62f, .58f, .52f), mortar = new Color(.30f, .27f, .24f), floor = new Color(.52f, .47f, .40f), ceil = new Color(.55f, .50f, .44f),
        light = new Color(1f, .9f, .7f), ambient = new Color(.70f, .72f, .80f), fog = new Color(.72f, .83f, .95f)
    };

    void BuildOutdoor(QuakerLevels.LevelData data)
    {
        // daylight: bright flat ambient, a sun, pale sky and a thin haze
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(.62f, .65f, .72f);
        RenderSettings.fog = true; RenderSettings.fogColor = new Color(.72f, .83f, .95f);
        RenderSettings.fogMode = FogMode.ExponentialSquared; RenderSettings.fogDensity = .0042f;
        if (cam) { var cmr = cam.GetComponent<Camera>(); if (cmr) { cmr.backgroundColor = SkyColor; cmr.farClipPlane = 330; } }
        var sun = new GameObject("Sun"); sun.transform.SetParent(levelRoot.transform); sun.transform.rotation = Quaternion.Euler(52f, -35f, 0);
        var sl = sun.AddComponent<Light>(); sl.type = LightType.Directional; sl.intensity = .95f; sl.color = new Color(1f, .96f, .86f); sl.shadows = LightShadows.None;

        int h = data.lower.Length, w = data.lower[0].Length;
        var inside = new List<Vector2Int>(); var roofRed = new List<Vector2Int>(); var roofBlue = new List<Vector2Int>(); var roofGrey = new List<Vector2Int>();
        for (int z = 0; z < h; z++)
            for (int x = 0; x < w; x++)
            {
                if (!data.roof[z, x]) continue;
                var c = new Vector2Int(x, z); inside.Add(c);
                (x < 19 ? roofRed : x > w - 20 ? roofBlue : roofGrey).Add(c);
            }
        SlabCells(inside, .03f, true, floorMat, .05f);                                        // stone floor inside the buildings
        SlabCells(inside, WallH - .02f, false, ceilMat, .05f);                                // ceiling seen from inside
        SlabCells(roofRed, WallH + RoofLift, true, Mat(Color.white, QuakerTextures.Rough(64, 5, new Color(.36f, .12f, .10f))), .45f);
        SlabCells(roofBlue, WallH + RoofLift, true, Mat(Color.white, QuakerTextures.Rough(64, 6, new Color(.13f, .20f, .42f))), .45f);
        SlabCells(roofGrey, WallH + RoofLift, true, Mat(Color.white, QuakerTextures.Rough(64, 7, new Color(.27f, .26f, .25f))), .45f);

        foreach (var stl in OutdoorMap.Stairs) BuildLink(new RLink(stl), WallH + RoofLift);                // stairs from inside each building up to its roof
        // low crates: cover you can also jump onto
        crateList = data.crates;
        var crateMat = Mat(Color.white, QuakerTextures.Wood(7, new Color(.58f, .40f, .22f)));
        foreach (var pr in data.crates)
        {
            var cr = GameObject.CreatePrimitive(PrimitiveType.Cube); cr.transform.SetParent(levelRoot.transform);
            cr.transform.position = new Vector3(pr.x, .6f, pr.z); cr.transform.rotation = Quaternion.Euler(0, pr.yaw, 0); cr.transform.localScale = new Vector3(pr.sx, 1.2f, pr.sz);
            cr.GetComponent<Renderer>().sharedMaterial = crateMat;
        }

        // a tall glowing beacon on each headquarters, so you can see where home is from anywhere on the field
        for (int t = 0; t < 2; t++)
        {
            float bx = t == 0 ? 9f * Cell : (w - 9f) * Cell, bz = 20f * Cell;
            var b = GameObject.CreatePrimitive(PrimitiveType.Cylinder); Destroy(b.GetComponent<Collider>()); b.transform.SetParent(levelRoot.transform);
            b.transform.position = new Vector3(bx, WallH + RoofLift + 7f, bz); b.transform.localScale = new Vector3(.8f, 7f, .8f);
            b.GetComponent<Renderer>().sharedMaterial = Glow(TeamColor(t));
            var bl = new GameObject("BeaconLight"); bl.transform.SetParent(levelRoot.transform); bl.transform.position = new Vector3(bx, WallH + 6f, bz);
            var l = bl.AddComponent<Light>(); l.type = LightType.Point; l.range = 22; l.intensity = 1.2f; l.color = TeamColor(t); l.shadows = LightShadows.None;
        }
        BuildForest(w, h, data);                                                    // photographed spruce trees round the field
        BuildMirror(new Vector3(30 * Cell, WallH * .5f, 16 * Cell + .02f), 2 * Cell, WallH);                  // floor-to-ceiling mirror on the town hall's north wall
    }

    // ---------------------------------------------------------------- rocket jump
    Vector3 kvel, launchK; float launchVy; bool launch;

    // Any rocket blast near you shoves you away from it; your own rocket fired at your feet throws you high into the air.
    void BlastPush(Vector3 pt, int shooter, WeaponDef def)
    {
        if (shooter < 0 || cc == null || phase != Phase.Playing || !players.TryGetValue(localId, out var me) || !me.alive || me.ghost) return;
        float rad = def.splashRadius * 1.3f;
        Vector3 v = me.pos - pt; float d = v.magnitude; if (d >= rad) return;
        Vector3 dir = d < .25f ? Vector3.up : v / d;
        float f = 1f - d / rad, power = shooter == localId ? 30f : 12f;
        Vector3 imp = dir * f * power;
        launchVy = Mathf.Min(34f, (launch ? launchVy : Mathf.Max(vy, 0f)) + imp.y);
        Vector3 k = (launch ? launchK : kvel) + new Vector3(imp.x, 0, imp.z) * .9f;
        launchK = Vector3.ClampMagnitude(k, 24f); launch = true;
        if (shooter == localId) ShakeCam(pt, .25f);
    }
}

// Test hook (-rjtest): stand on the open field, look straight down and fire a rocket at your feet; logs how high you go.
public partial class QuakerGame
{
    static bool rjTest; int rjStage; float rjMax, rjT0;
    void RjTestTick(PlayerState ps)
    {
        float t = Time.time;
        if (rjStage == 0 && t > 4f) { rjStage = 1; Teleport(new Vector3(15.5f * Cell, 1.1f, 20.5f * Cell)); Debug.Log("[Quaker] RJ: on the field"); }
        else if (rjStage == 1 && t > 5f) { rjStage = 2; rjT0 = t; pitch = 85f; HostFire(localId, Vector3.down, 3); nextFire = t + 6f; Debug.Log($"[Quaker] RJ: fired at the feet, y={ps.pos.y:0.0}"); }
        else if (rjStage == 2)
        {
            pitch = 85f; rjMax = Mathf.Max(rjMax, ps.pos.y); if (Time.frameCount % 45 == 0) Debug.Log($"[Quaker] RJ: y={ps.pos.y:0.0} max={rjMax:0.0} at ({ps.pos.x:0},{ps.pos.z:0})");
            if (t - rjT0 > 4f) { rjStage = 3; Debug.Log($"[Quaker] RJ: highest point y={rjMax:0.0} (roofs are at {WallH + RoofLift:0.0})"); Teleport(new Vector3(8f * Cell, WallH + RoofLift + 1.2f, 20f * Cell)); }
        }
        else if (rjStage == 3) { yaw = 90f; pitch = 10f; nextFire = t + 100f; }
    }
}

// Test hook (-roofbot N): stands at the foot of roof stair N inside a building and walks up it; logs whether it reaches the roof.
public partial class QuakerGame
{
    void RoofBotTick(PlayerState ps, ref float vz)
    {
        var L = OutdoorMap.Stairs[Mathf.Clamp(roofBot, 0, OutdoorMap.Stairs.Count - 1)]; var rl = new RLink(L);
        float yawTo = Mathf.Atan2(rl.dir.x, rl.dir.z) * Mathf.Rad2Deg;
        if (rbState == 0 && Time.time > 3f) { classMenu = false; QuakerCursor.lockState = CursorLockMode.Locked; Teleport(rl.origin - rl.dir * 2f + Vector3.up * 1.1f); yaw = yawTo; pitch = 5; rbState = 1; rbT0 = Time.time; Debug.Log("[Quaker] roofbot start " + roofBot); }
        else if (rbState == 1)
        {
            yaw = yawTo; vz = 1f;
            if (Time.frameCount % 90 == 0) { string hit = "none"; if (Physics.SphereCast(ps.pos, .35f, rl.dir, out var hh, 3f, ~0, QueryTriggerInteraction.Ignore)) hit = hh.collider.name + " d=" + hh.distance.ToString("0.00") + " par=" + (hh.collider.transform.parent ? hh.collider.transform.parent.name : "-") + " bounds=" + hh.collider.bounds; Debug.Log($"[Quaker] rb pos={ps.pos} hit={hit} grounded={cc.isGrounded}"); }
            if (ps.pos.y > WallH + RoofLift + .8f) { Debug.Log($"[Quaker] ROOF OK y={ps.pos.y:0.00}"); rbState = 2; rbT0 = Time.time; }
            else if (Time.time - rbT0 > 20f) { Debug.Log($"[Quaker] ROOF FAIL y={ps.pos.y:0.00} pos={ps.pos}"); rbState = 3; }
        }
        else if (rbState == 2) { pitch = 30f; vz = 0; if (Time.time - rbT0 > 1.5f) Application.Quit(); }
        else if (rbState == 3) Application.Quit();
    }
}
