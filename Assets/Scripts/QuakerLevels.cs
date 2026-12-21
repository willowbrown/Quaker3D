using System.Collections.Generic;
using UnityEngine;

public enum Difficulty : byte { Easy = 0, Normal = 1, Hard = 2 }

// 24 procedurally generated levels. Generation is seeded by the level number, so the host and every
// client build the identical map. Difficulty (solo / co-op) changes enemy count and pickups here, and
// enemy health / speed / damage in the Enemy stats below.
public static class QuakerLevels
{
    public const int Count = 24;
    public const int Outdoor = 24;                              // the Open Field map, for Team Battle only (not part of the 24-level campaign)

    public static readonly string[] Names =
    {
        "Entry Hall", "The Cellars", "Rusty Works", "Warden's Keep  [BOSS]",
        "Frozen Vaults", "Toxic Sewers", "Ember Foundry", "Iron Citadel  [BOSS]",
        "Shadow Maze", "Crimson Halls", "Void Gate", "The Overlord  [BOSS]",
        "Violet Crypt", "Bone Ossuary", "Sunken Temple", "Gargoyle Keep  [BOSS]",
        "Blood Aqueduct", "Frostbitten Mines", "Haunted Armory", "Doom Spire  [BOSS]",
        "Nightmare Warren", "Black Cathedral", "Abyssal Gate", "The Dread Emperor  [FINAL BOSS]",
        "Open Field"
    };

    public static bool IsBoss(int l) => l % 4 == 3;

    // ---- difficulty multipliers
    public static float HpMul(Difficulty d) => d == Difficulty.Easy ? 0.7f : d == Difficulty.Hard ? 1.4f : 1f;
    public static float SpeedMul(Difficulty d) => d == Difficulty.Easy ? 0.8f : d == Difficulty.Hard ? 1.2f : 1f;
    public static float DamageMul(Difficulty d) => d == Difficulty.Easy ? 0.6f : d == Difficulty.Hard ? 1.5f : 1f;
    public static float CountMul(Difficulty d) => d == Difficulty.Easy ? 0.7f : d == Difficulty.Hard ? 1.4f : 1f;
    public static int PickupBonus(Difficulty d) => d == Difficulty.Easy ? 1 : d == Difficulty.Hard ? -1 : 0;

    // ---- per-level enemy stats (before difficulty)
    public static int EnemyHp(int l) => 40 + l * 8;
    public static float EnemySpeed(int l) => 3f + Mathf.Min(l, 14) * 0.25f;       // the later levels get no faster than level 15
    public static int DmgMin(int l) => 6 + Mathf.Min(l, 16);
    public static int DmgMax(int l) => 10 + Mathf.Min(l, 16) + Mathf.Min(l, 16) / 2;
    public static int BossHp(int l) => 300 + l * 50;

    // One map = a ground floor plus (when a staircase fits) an upper floor reached by stairs.
    // Lower map chars: # wall, . floor, = stairs (floor, no items), P/S spawns, E enemy, B boss, H health, A ammo, 1-5 weapons, a-f armor.
    // Upper map chars: the same, plus w = stairwell (open, no floor: the stairs rise through it).
    public static bool TestSkipConnCheck;                                              // test hook: turn the stair connectivity rule off
    // Test helper: counts walkable cells that cannot be reached, and stairs whose foot cannot be reached from the start.
    public static string CheckReach(LevelData d)
    {
        int s = d.lower.Length; int[] DX = { 1, -1, 0, 0 }, DY = { 0, 0, 1, -1 };
        int bad = 0, items = 0, badStairs = 0, badUpper = 0; int px = -1, py = -1;
        for (int y = 0; y < s; y++) for (int x = 0; x < s; x++) if (d.lower[y][x] == 'P') { px = x; py = y; }
        var seen = new bool[s, s]; var q = new Queue<Vector2Int>(); seen[px, py] = true; q.Enqueue(new Vector2Int(px, py));
        while (q.Count > 0)
        {
            var p = q.Dequeue();
            for (int k = 0; k < 4; k++)
            {
                int nx = p.x + DX[k], ny = p.y + DY[k];
                if (nx < 0 || ny < 0 || nx >= s || ny >= s || seen[nx, ny] || d.lower[ny][nx] == '#' || d.lower[ny][nx] == '=') continue;
                seen[nx, ny] = true; q.Enqueue(new Vector2Int(nx, ny));
            }
        }
        for (int y = 0; y < s; y++) for (int x = 0; x < s; x++) if (d.lower[y][x] != '#' && d.lower[y][x] != '=' && !seen[x, y]) { bad++; if (d.lower[y][x] != '.') items++; }
        if (d.links != null) foreach (var L in d.links) if (!seen[L.x - L.dx, L.z - L.dz]) badStairs++;
        if (d.upper != null)
        {
            var su = new bool[s, s]; var qu = new Queue<Vector2Int>();
            foreach (var L in d.links) { int lx = L.x + L.len * L.dx, ly = L.z + L.len * L.dz; if (!su[lx, ly]) { su[lx, ly] = true; qu.Enqueue(new Vector2Int(lx, ly)); } }
            while (qu.Count > 0)
            {
                var p = qu.Dequeue();
                for (int k = 0; k < 4; k++)
                {
                    int nx = p.x + DX[k], ny = p.y + DY[k];
                    if (nx < 0 || ny < 0 || nx >= s || ny >= s || su[nx, ny] || d.upper[ny][nx] == '#' || d.upper[ny][nx] == 'w') continue;
                    su[nx, ny] = true; qu.Enqueue(new Vector2Int(nx, ny));
                }
            }
            for (int y = 0; y < s; y++) for (int x = 0; x < s; x++) if (d.upper[y][x] != '#' && d.upper[y][x] != 'w' && !su[x, y]) badUpper++;
        }
        return $"strandedLower={bad} strandedItems={items} unreachableStairs={badStairs} strandedUpper={badUpper}";
    }
    public class Link { public int x, z, dx, dz, len; public bool ramp; }       // x,z = first cell of the climb; len = cells it covers
    public class LevelData
    {
        public string[] lower, upper; public bool stairs, outdoor;
        public bool[,] roof; public List<OutdoorMap.Prop> crates;
        public List<Link> links = new List<Link>();
    }
    public static LevelData Generate(int level, bool pvp, Difficulty diff)
    {
        if (level == Outdoor) { var od = new LevelData { outdoor = true }; od.lower = OutdoorMap.Build(out od.roof, out od.crates); return od; }
        var rng = new System.Random(level * 7919 + 13);
        int s = 21 + 2 * ((Mathf.Min(level, 17) * 9) / 11);                // 21 .. 47 cells, always odd
        var g = new char[s, s];
        for (int x = 0; x < s; x++) for (int y = 0; y < s; y++) g[x, y] = '#';

        var rooms = new List<RectInt>();
        int target = 7 + Mathf.Min(level, 17) / 2;
        for (int t = 0; t < 300 && rooms.Count < target; t++)
        {
            int w = rng.Next(3, 7), h = rng.Next(3, 7);
            int x = rng.Next(1, s - w - 1), y = rng.Next(1, s - h - 1);
            var r = new RectInt(x, y, w, h);
            bool bad = false;
            foreach (var o in rooms)
                if (r.xMin - 1 < o.xMax && r.xMax + 1 > o.xMin && r.yMin - 1 < o.yMax && r.yMax + 1 > o.yMin) { bad = true; break; }
            if (!bad) rooms.Add(r);
        }
        if (rooms.Count < 3)
        {
            rooms.Clear();
            rooms.Add(new RectInt(2, 2, 5, 5)); rooms.Add(new RectInt(s - 8, 2, 5, 5)); rooms.Add(new RectInt(s / 2 - 2, s - 8, 5, 5));
        }
        foreach (var r in rooms)
            for (int x = r.xMin; x < r.xMax; x++) for (int y = r.yMin; y < r.yMax; y++) g[x, y] = '.';

        Vector2Int C(RectInt r) => new Vector2Int(r.x + r.width / 2, r.y + r.height / 2);
        void H(int x0, int x1, int y) { for (int x = Mathf.Min(x0, x1); x <= Mathf.Max(x0, x1); x++) g[x, y] = '.'; }
        void V(int y0, int y1, int x) { for (int y = Mathf.Min(y0, y1); y <= Mathf.Max(y0, y1); y++) g[x, y] = '.'; }
        void Corridor(Vector2Int a, Vector2Int b)
        {
            if (rng.Next(2) == 0) { H(a.x, b.x, a.y); V(a.y, b.y, b.x); }
            else { V(a.y, b.y, a.x); H(a.x, b.x, b.y); }
        }
        int n = rooms.Count;
        for (int i = 1; i < n; i++) Corridor(C(rooms[i - 1]), C(rooms[i]));
        for (int i = 0; i < n / 3; i++) Corridor(C(rooms[rng.Next(n)]), C(rooms[rng.Next(n)]));   // loops

        // ---- connectors: a staircase (2 cells) and a ramp (3 cells, gentler). Each is a straight run with an approach cell before it and a landing room beyond.
        int[] DX = { 1, -1, 0, 0 }, DY = { 0, 0, 1, -1 };
        var links = new List<Link>(); var used = new HashSet<Vector2Int>();
        // True when, walking from the start room (stairs are not walkable here), every room and the foot of the stairs at (ax,ay) can be reached.
        bool LowerConnected(int ax, int ay)
        {
            if (TestSkipConnCheck) return true;
            var st = C(rooms[0]);
            var sn = new bool[s, s]; var qq = new Queue<Vector2Int>();
            sn[st.x, st.y] = true; qq.Enqueue(st);
            while (qq.Count > 0)
            {
                var p = qq.Dequeue();
                for (int k = 0; k < 4; k++)
                {
                    int nx = p.x + DX[k], ny = p.y + DY[k];
                    if (nx < 0 || ny < 0 || nx >= s || ny >= s || sn[nx, ny] || g[nx, ny] == '#' || g[nx, ny] == '=') continue;
                    sn[nx, ny] = true; qq.Enqueue(new Vector2Int(nx, ny));
                }
            }
            if (!sn[ax, ay]) return false;
            for (int x = 0; x < s; x++) for (int y = 0; y < s; y++) if (g[x, y] != '#' && g[x, y] != '=' && !sn[x, y]) return false;   // no pocket may be cut off
            return true;
        }
        for (int li = 0; li < 2; li++)
        {
            int len = li == 0 ? 3 : 5;
            var cands = new List<Vector3Int>();
            for (int x = 2; x < s - 2; x++)
                for (int y = 2; y < s - 2; y++)
                    for (int k = 0; k < 4; k++)
                    {
                        int dx = DX[k], dy = DY[k], px = -dy, py = dx;
                        int ex = x + (len + 2) * dx, ey = y + (len + 2) * dy;
                        if (ex - px < 1 || ex + px < 1 || ex - px > s - 2 || ex + px > s - 2 || ey - py < 1 || ey + py < 1 || ey - py > s - 2 || ey + py > s - 2 || ex < 1 || ey < 1 || ex > s - 2 || ey > s - 2) continue;
                        if (g[x - dx, y - dy] != '.') continue;
                        bool ok = true;
                        for (int i = 0; i < len && ok; i++) { int cx = x + i * dx, cy = y + i * dy; if (g[cx, cy] != '.' || rooms[0].Contains(new Vector2Int(cx, cy))) ok = false; }
                        if (!ok) continue;
                        for (int i = -1; i <= len + 2 && ok; i++) for (int l = -1; l <= 1; l++) if (used.Contains(new Vector2Int(x + i * dx + l * px, y + i * dy + l * py))) ok = false;
                        if (ok) cands.Add(new Vector3Int(x, y, k));
                    }
            if (cands.Count == 0) continue;
            for (int tries = 0; tries < 60 && cands.Count > 0; tries++)
            {
                int ci = rng.Next(cands.Count); var c = cands[ci]; cands.RemoveAt(ci);
                int ddx = DX[c.z], ddy = DY[c.z];
                for (int i = 0; i < len; i++) g[c.x + i * ddx, c.y + i * ddy] = '=';
                if (!LowerConnected(c.x - ddx, c.y - ddy))                       // the stairs would cut the ground floor in two: try another spot
                {
                    for (int i = 0; i < len; i++) g[c.x + i * ddx, c.y + i * ddy] = '.';
                    continue;
                }
                links.Add(new Link { x = c.x, z = c.y, dx = ddx, dz = ddy, len = len, ramp = li == 1 });
                for (int i = -1; i <= len + 2; i++) for (int l = -1; l <= 1; l++) used.Add(new Vector2Int(c.x + i * ddx - l * ddy, c.y + i * ddy + l * ddx));
                break;
            }
        }
        bool hasStairs = links.Count > 0;
        void Put(RectInt r, char c)
        {
            for (int k = 0; k < 30; k++)
            {
                int x = rng.Next(r.xMin, r.xMax), y = rng.Next(r.yMin, r.yMax);
                if (g[x, y] == '.') { g[x, y] = c; return; }
            }
        }

        var start = C(rooms[0]); g[start.x, start.y] = 'P';
        if (pvp) foreach (var r in rooms) { Put(r, 'S'); if (r.width * r.height > 20) Put(r, 'S'); }
        else { Put(rooms[0], 'S'); Put(rooms[0], 'S'); }

        int items = Mathf.Max(1, 2 + level / 3 + (pvp ? 2 : PickupBonus(diff)));
        for (int i = 0; i < items; i++) { Put(rooms[rng.Next(n)], 'H'); Put(rooms[rng.Next(n)], 'A'); }
        for (int i = 0; i < items / 2 + 2; i++) Put(rooms[rng.Next(n)], 'H');                // extra health boxes

        // weapon pickups: the shotgun is there from level 1, then a new weapon every two levels; PvP maps have them all.
        // The newest weapon and armor are kept for the upper floor when there is one.
        int maxW = 0;
        if (pvp) maxW = 5; else for (int k = 1; k <= 5; k++) if (level >= (k - 1) * 2) maxW = k;
        int upW = 0, upA = -1; bool upFlame = false;
        for (int k = 1; k <= maxW; k++)
        {
            if (hasStairs && k == maxW && (pvp || maxW >= 2)) { upW = k; continue; }
            Put(rooms[rng.Next(n)], (char)('0' + k));
        }

        if (pvp || level >= 4) { if (hasStairs) upFlame = true; else Put(rooms[rng.Next(n)], '6'); }      // the flamethrower, from level 5
        if (pvp || level >= 5) Put(rooms[rng.Next(n)], '8');                                                // the minigun, from level 6
        if (pvp || level >= 7) Put(rooms[rng.Next(n)], '9');                                                // the lightning gun, from level 8
        Put(rooms[rng.Next(n)], '7');                                                                   // the chainsaw, on every map
        int maxT = 0;
        if (!pvp) for (int k = 0; k < 6; k++) if (level >= k * 2) maxT = k;
        if (pvp) maxT = 5;
        for (int k = pvp ? 0 : Mathf.Max(0, maxT - 1); k <= maxT; k++)
        {
            if (hasStairs && k == maxT && maxT >= 1) { upA = k; continue; }
            Put(rooms[rng.Next(n)], (char)('a' + k));
        }
        for (int k = pvp ? 0 : Mathf.Max(0, maxT - 1); k <= maxT; k++)                                  // a second helping: twice the armor lying around
            if (!(hasStairs && k == maxT && maxT >= 1)) Put(rooms[rng.Next(n)], (char)('a' + k));

        int upEnemies = 0;
        if (!pvp)
        {
            int baseCount = IsBoss(level) ? 3 + Mathf.Min(level, 16) / 2 : 4 + Mathf.Min(level, 16);
            if (level < 6) baseCount = (Mathf.RoundToInt(baseCount * 1.8f) + 3) * 2;
            else baseCount = Mathf.RoundToInt(baseCount * 2f) + 6;                                        // the later levels stay crowded too                        // levels 1-6 are packed with more enemies
            int ne = Mathf.Max(2, Mathf.RoundToInt(baseCount * CountMul(diff)));
            for (int k = 0; k < ne; k++) Put(rooms[1 + k % (n - 1)], 'E');
            if (IsBoss(level)) Put(rooms[n - 1], 'B');
            if (hasStairs) upEnemies = Mathf.Max(2, Mathf.RoundToInt((2 + Mathf.Min(level, 16) / 2) * (level < 6 ? 4f : 1f) * CountMul(diff)));
        }

        // ---- a locked vault from level 5 (single player co-op only): an iron door 'D' in a room wall, two cells of prizes behind it, and the gold key 'k' in another room
        if (!pvp && level >= 4 && n > 2)
        {
            int[] vdx = { 1, -1, 0, 0 }, vdy = { 0, 0, 1, -1 };
            bool Rock(int x, int y) => x >= 2 && y >= 2 && x < s - 2 && y < s - 2 && g[x, y] == '#';
            var vc = new List<int[]>();
            for (int y = 2; y < s - 2; y++) for (int x = 2; x < s - 2; x++)
            {
                if (g[x, y] != '.') continue;
                for (int d = 0; d < 4; d++)
                {
                    int qx = vdy[d] != 0 ? 1 : 0, qy = vdx[d] != 0 ? 1 : 0, wx = x + vdx[d], wy = y + vdy[d];
                    if (!Rock(wx, wy) || !Rock(wx + qx, wy + qy) || !Rock(wx - qx, wy - qy)) continue;
                    bool ok = true;
                    for (int dp = 2; dp <= 4 && ok; dp++) for (int a = -1; a <= 1; a++) if (!Rock(x + dp * vdx[d] + a * qx, y + dp * vdy[d] + a * qy)) { ok = false; break; }
                    if (ok) vc.Add(new[] { x, y, vdx[d], vdy[d] });
                }
            }
            if (vc.Count > 0)
            {
                var c = vc[rng.Next(vc.Count)];
                g[c[0] + c[2], c[1] + c[3]] = 'D';
                g[c[0] + 2 * c[2], c[1] + 2 * c[3]] = (char)('a' + maxT);               // the best armor
                g[c[0] + 3 * c[2], c[1] + 3 * c[3]] = level >= 7 ? '9' : '8';          // a strong gun at the back
                for (int tr = 0; tr < 20; tr++)
                {
                    var kr = rooms[1 + rng.Next(n - 1)];
                    if (c[0] >= kr.xMin - 1 && c[0] <= kr.xMax && c[1] >= kr.yMin - 1 && c[1] <= kr.yMax) continue;      // not the room with the door
                    Put(kr, 'k'); break;
                }
            }
        }

        var data = new LevelData();
        data.lower = ToRows(g, s);
        if (!hasStairs) return data;
        data.stairs = true; data.links = links;

        // ---- upper floor: built around the landings so each stairwell has solid walls beside and behind it
        var r2 = new System.Random(level * 104729 + 31);
        var U = new char[s, s];
        for (int x = 0; x < s; x++) for (int y = 0; y < s; y++) U[x, y] = '#';
        var forbid = new HashSet<Vector2Int>(); var rooms2 = new List<RectInt>(); var landings = new List<Vector2Int>(); var wells = new List<Vector2Int>();
        foreach (var L in links)
        {
            int ddx = L.dx, ddy = L.dz, ppx = -ddy, ppy = ddx;
            forbid.Add(new Vector2Int(L.x - ddx, L.z - ddy));
            for (int i = 0; i < L.len; i++)
            {
                int cx = L.x + i * ddx, cy = L.z + i * ddy;
                forbid.Add(new Vector2Int(cx, cy)); forbid.Add(new Vector2Int(cx + ppx, cy + ppy)); forbid.Add(new Vector2Int(cx - ppx, cy - ppy));
                wells.Add(new Vector2Int(cx, cy));
            }
            int lx = L.x + L.len * ddx, ly = L.z + L.len * ddy; landings.Add(new Vector2Int(lx, ly));
            int ex = lx + 2 * ddx, ey = ly + 2 * ddy;
            int xa = Mathf.Min(lx - ppx, ex + ppx), xb = Mathf.Max(lx - ppx, ex + ppx), ya = Mathf.Min(ly - ppy, ey + ppy), yb = Mathf.Max(ly - ppy, ey + ppy);
            rooms2.Add(new RectInt(xa, ya, xb - xa + 1, yb - ya + 1));
        }
        int firstExtra = rooms2.Count;
        int want = pvp ? 5 : 3 + level / 3;
        for (int t = 0; t < 400 && rooms2.Count < want + firstExtra; t++)
        {
            int w = r2.Next(3, 7), h = r2.Next(3, 7);
            int x = r2.Next(1, s - w - 1), y = r2.Next(1, s - h - 1);
            var r = new RectInt(x, y, w, h);
            bool bad = false;
            foreach (var o in rooms2)
                if (r.xMin - 1 < o.xMax && r.xMax + 1 > o.xMin && r.yMin - 1 < o.yMax && r.yMax + 1 > o.yMin) { bad = true; break; }
            if (!bad) foreach (var f in forbid) if (r.Contains(f)) { bad = true; break; }
            if (!bad) rooms2.Add(r);
        }
        foreach (var r in rooms2)
            for (int x = r.xMin; x < r.xMax; x++) for (int y = r.yMin; y < r.yMax; y++) U[x, y] = '.';
        Vector2Int C2(RectInt r) => new Vector2Int(r.x + r.width / 2, r.y + r.height / 2);
        void H2(int x0, int x1, int y) { for (int x = Mathf.Min(x0, x1); x <= Mathf.Max(x0, x1); x++) U[x, y] = '.'; }
        void V2(int y0, int y1, int x) { for (int y = Mathf.Min(y0, y1); y <= Mathf.Max(y0, y1); y++) U[x, y] = '.'; }
        void Cor2(Vector2Int a, Vector2Int b) { if (r2.Next(2) == 0) { H2(a.x, b.x, a.y); V2(a.y, b.y, b.x); } else { V2(a.y, b.y, a.x); H2(a.x, b.x, b.y); } }
        for (int i = 1; i < rooms2.Count; i++) Cor2(C2(rooms2[i - 1]), C2(rooms2[i]));
        for (int i = 0; i < rooms2.Count / 3; i++) Cor2(C2(rooms2[r2.Next(rooms2.Count)]), C2(rooms2[r2.Next(rooms2.Count)]));
        foreach (var f in forbid) U[f.x, f.y] = '#';                                   // solid walls round the stairwells
        // keep only what can be reached from the landings
        var seen = new bool[s, s]; var q = new Queue<Vector2Int>();
        foreach (var l in landings) { if (U[l.x, l.y] == '#') U[l.x, l.y] = '.'; seen[l.x, l.y] = true; q.Enqueue(l); }
        while (q.Count > 0)
        {
            var c = q.Dequeue();
            for (int k = 0; k < 4; k++)
            {
                int nx = c.x + DX[k], ny = c.y + DY[k];
                if (nx < 0 || ny < 0 || nx >= s || ny >= s || seen[nx, ny] || U[nx, ny] == '#') continue;
                seen[nx, ny] = true; q.Enqueue(new Vector2Int(nx, ny));
            }
        }
        for (int x = 0; x < s; x++) for (int y = 0; y < s; y++) if (!seen[x, y]) U[x, y] = '#';
        foreach (var wv in wells) U[wv.x, wv.y] = 'w';

        void Put2(int ri, char c)
        {
            var r = rooms2[Mathf.Clamp(ri, 0, rooms2.Count - 1)];
            for (int k = 0; k < 40; k++)
            {
                int x = r2.Next(r.xMin, r.xMax), y = r2.Next(r.yMin, r.yMax);
                if (U[x, y] == '.') { U[x, y] = c; return; }
            }
        }
        int nr = rooms2.Count;
        if (upFlame) Put2(1 + r2.Next(Mathf.Max(1, nr - 1)), '6');
        if (upW > 0) Put2(1 + r2.Next(Mathf.Max(1, nr - 1)), (char)('0' + upW));
        if (upA >= 0) Put2(1 + r2.Next(Mathf.Max(1, nr - 1)), (char)('a' + upA));
        int upItems = Mathf.Max(1, items / 2 + 1);
        for (int i = 0; i < upItems; i++) { Put2(1 + r2.Next(Mathf.Max(1, nr - 1)), 'H'); Put2(r2.Next(nr), 'A'); }
        for (int k = 0; k < upEnemies; k++) Put2(nr > 1 ? 1 + k % (nr - 1) : 0, 'E');
        if (pvp) for (int k = 0; k < 3; k++) Put2(r2.Next(nr), 'S');
        data.upper = ToRows(U, s);
        return data;
    }

    static string[] ToRows(char[,] g, int s)
    {
        var rows = new string[s];
        for (int y = 0; y < s; y++)
        {
            var row = new char[s];
            for (int x = 0; x < s; x++) row[x] = g[x, y];
            rows[y] = new string(row);
        }
        return rows;
    }
}