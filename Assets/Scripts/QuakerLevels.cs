using System.Collections.Generic;
using UnityEngine;

public enum Difficulty : byte { Easy = 0, Normal = 1, Hard = 2 }

// 12 procedurally generated levels. Generation is seeded by the level number, so the host and every
// client build the identical map. Difficulty (solo / co-op) changes enemy count and pickups here, and
// enemy health / speed / damage in the Enemy stats below.
public static class QuakerLevels
{
    public const int Count = 12;

    public static readonly string[] Names =
    {
        "Entry Hall", "The Cellars", "Rusty Works", "Warden's Keep  [BOSS]",
        "Frozen Vaults", "Toxic Sewers", "Ember Foundry", "Iron Citadel  [BOSS]",
        "Shadow Maze", "Crimson Halls", "Void Gate", "The Overlord  [FINAL BOSS]"
    };

    public static bool IsBoss(int l) => l == 3 || l == 7 || l == 11;

    // ---- difficulty multipliers
    public static float HpMul(Difficulty d) => d == Difficulty.Easy ? 0.7f : d == Difficulty.Hard ? 1.4f : 1f;
    public static float SpeedMul(Difficulty d) => d == Difficulty.Easy ? 0.8f : d == Difficulty.Hard ? 1.2f : 1f;
    public static float DamageMul(Difficulty d) => d == Difficulty.Easy ? 0.6f : d == Difficulty.Hard ? 1.5f : 1f;
    public static float CountMul(Difficulty d) => d == Difficulty.Easy ? 0.7f : d == Difficulty.Hard ? 1.4f : 1f;
    public static int PickupBonus(Difficulty d) => d == Difficulty.Easy ? 1 : d == Difficulty.Hard ? -1 : 0;

    // ---- per-level enemy stats (before difficulty)
    public static int EnemyHp(int l) => 40 + l * 8;
    public static float EnemySpeed(int l) => 3f + l * 0.25f;
    public static int DmgMin(int l) => 6 + l;
    public static int DmgMax(int l) => 10 + l + l / 2;
    public static int BossHp(int l) => 300 + l * 50;

    public static string[] Generate(int level, bool pvp, Difficulty diff)
    {
        var rng = new System.Random(level * 7919 + 13);
        int s = 21 + 2 * ((level * 9) / 11);                // 21 .. 39 cells, always odd
        var g = new char[s, s];
        for (int x = 0; x < s; x++) for (int y = 0; y < s; y++) g[x, y] = '#';

        var rooms = new List<RectInt>();
        int target = 7 + level / 2;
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

        // weapon pickups: the shotgun is there from level 1, then a new weapon every two levels; PvP maps have them all
        int maxW = 0;
        if (pvp) maxW = 5; else for (int k = 1; k <= 5; k++) if (level >= (k - 1) * 2) maxW = k;
        for (int k = 1; k <= maxW; k++) Put(rooms[rng.Next(n)], (char)('0' + k));

        // armor pickups: Leather Vest from the start, then a better armor every two levels (the newest two tiers lie around); PvP has them all
        int maxT = 0;
        if (!pvp) for (int k = 0; k < 6; k++) if (level >= k * 2) maxT = k;
        if (pvp) maxT = 5;
        for (int k = pvp ? 0 : Mathf.Max(0, maxT - 1); k <= maxT; k++) Put(rooms[rng.Next(n)], (char)('a' + k));

        if (!pvp)
        {
            int baseCount = IsBoss(level) ? 3 + level / 2 : 4 + level;
            int ne = Mathf.Max(2, Mathf.RoundToInt(baseCount * CountMul(diff)));
            for (int k = 0; k < ne; k++) Put(rooms[1 + k % (n - 1)], 'E');
            if (IsBoss(level)) Put(rooms[n - 1], 'B');
        }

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
