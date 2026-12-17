using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

// Single-player save and load. A level is rebuilt from its number (the generator is seeded), so a save only has to hold what has
// changed since: you, which monsters are alive and where, which pickups have been taken, and what you have explored.
public partial class QuakerGame
{
    [Serializable] class EnemySave { public bool dead; public int hp; public Vector3 pos; }
    [Serializable] class PickupSave { public bool active; public float respawnIn; }
    [Serializable] class DropSave { public bool active; public int cell; public float age; }
    [Serializable]
    class SaveData
    {
        public int version = 1, level, difficulty, cur;
        public string stamp, levelName;
        public Vector3 pos; public float yaw, pitch;
        public int health, armor, armorTier, kills, deaths, owned;
        public int[] ammos;
        public EnemySave[] enemies; public PickupSave[] pickups; public DropSave[] drops;
        public string[] seen;                           // the explored cells of each floor, one character per cell
    }

    static string SavePath => Path.Combine(Application.persistentDataPath, "quaker3d_save.json");
    SaveData pendingLoad;
    string saveMsg = ""; float saveMsgUntil;
    bool saveTest, loadGame; float saveTestIn = -1; bool saveTestDone;

    void SaveToast(string m) { saveMsg = m; saveMsgUntil = Time.unscaledTime + 2.5f; }

    // Can this game be saved right now? Single player only, and not while dead or between levels.
    bool CanSave => started && role == NetRole.Offline && mode == GameMode.Coop && phase == Phase.Playing && players.TryGetValue(localId, out var p) && p.alive;

    static SaveData ReadSave()
    {
        try
        {
            if (!File.Exists(SavePath)) return null;
            var d = JsonUtility.FromJson<SaveData>(File.ReadAllText(SavePath, Encoding.UTF8));
            return d != null && d.version == 1 && d.enemies != null && d.level >= 0 && d.level < QuakerLevels.Count ? d : null;
        }
        catch (Exception e) { Debug.LogWarning("[Quaker] could not read the save: " + e.Message); return null; }
    }

    static string PackSeen(bool[,] s)
    {
        if (s == null) return "";
        int w = s.GetLength(0), h = s.GetLength(1); var sb = new StringBuilder(w * h);
        for (int z = 0; z < h; z++) for (int x = 0; x < w; x++) sb.Append(s[x, z] ? '1' : '0');
        return sb.ToString();
    }

    static void UnpackSeen(bool[,] s, string str)
    {
        if (s == null || string.IsNullOrEmpty(str)) return;
        int w = s.GetLength(0), h = s.GetLength(1);
        for (int z = 0; z < h; z++) for (int x = 0; x < w; x++) { int i = z * w + x; if (i < str.Length && str[i] == '1') s[x, z] = true; }
    }

    void SaveGame()
    {
        if (!CanSave) { SaveToast("You can't save right now"); return; }
        var ps = players[localId]; float t = Time.time;
        var d = new SaveData
        {
            level = level, difficulty = (int)difficulty, cur = cur, levelName = QuakerLevels.Names[level], stamp = DateTime.Now.ToString("d MMM yyyy, HH:mm"),
            pos = ps.pos, yaw = yaw, pitch = pitch, health = ps.health, armor = ps.armor, armorTier = ps.armorTier, kills = ps.kills, deaths = ps.deaths,
            owned = ps.owned, ammos = (int[])ps.ammos.Clone(),
            enemies = enemies.Select(e => new EnemySave { dead = e.dead, hp = e.hp, pos = e.transform.position }).ToArray(),
            pickups = pickups.Where(p => !p.isDrop).Select(p => new PickupSave { active = p.gameObject.activeSelf, respawnIn = p.respawnAt >= 1e9f ? -1f : Mathf.Max(0f, p.respawnAt - t) }).ToArray(),
            drops = drops.Select(p => new DropSave { active = p.gameObject.activeSelf, cell = p.cell, age = t - p.spawnedAt }).ToArray(),
            seen = new[] { PackSeen(mapSeen[0]), PackSeen(mapSeen[1]) }
        };
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(SavePath));
            string tmp = SavePath + ".tmp";
            File.WriteAllText(tmp, JsonUtility.ToJson(d), Encoding.UTF8);
            if (File.Exists(SavePath)) File.Delete(SavePath);
            File.Move(tmp, SavePath);                                  // written whole or not at all
            SaveToast("Game saved");
            Debug.Log($"[Quaker] SAVED {SaveSummary()}");
        }
        catch (Exception e) { SaveToast("Could not save the game"); Debug.LogWarning("[Quaker] save failed: " + e.Message); }
    }

    // Start single player from the saved game.
    void LoadGame()
    {
        var d = ReadSave();
        if (d == null) return;
        difficulty = (Difficulty)Mathf.Clamp(d.difficulty, 0, 2); level = d.level; pendingLoad = d;
        BeginGame(NetRole.Offline, GameMode.Coop);
    }

    // Called by BeginGame once the level is built and the player has spawned.
    void ApplySave(SaveData d)
    {
        var ps = players[localId];
        ps.health = Mathf.Clamp(d.health, 1, 100); ps.armor = d.armor; ps.armorTier = d.armorTier; ps.kills = d.kills; ps.deaths = d.deaths;
        ps.owned = (ushort)(d.owned | 1);
        for (int k = 0; k < Weapons.Count && d.ammos != null && k < d.ammos.Length; k++) ps.ammos[k] = d.ammos[k];
        lastOwned = ps.owned; SelectWeapon(Mathf.Clamp(d.cur, 0, Weapons.Count - 1));
        Teleport(d.pos); yaw = d.yaw; pitch = d.pitch; ps.pos = d.pos;

        for (int i = 0; i < enemies.Count && i < d.enemies.Length; i++)
        {
            var e = enemies[i]; var s = d.enemies[i];
            if (s.dead) { e.dead = true; e.hp = 0; e.gameObject.SetActive(false); BloodPool(s.pos - Vector3.up * e.yOff, e.boss ? e.scale * 1.2f : 1f, true); }
            else { e.hp = Mathf.Max(1, s.hp); e.transform.position = s.pos; e.home = s.pos; e.netPos = s.pos; }
        }
        float t = Time.time; int pi = 0;
        foreach (var p in pickups)
        {
            if (p.isDrop) continue;
            if (pi >= d.pickups.Length) break;
            var s = d.pickups[pi++];
            p.gameObject.SetActive(s.active); p.respawnAt = s.respawnIn < 0 ? float.MaxValue : t + s.respawnIn;
        }
        for (int i = 0; i < drops.Count && d.drops != null && i < d.drops.Length; i++)
        {
            var s = d.drops[i];
            if (s.active && s.cell >= 0 && s.cell < openCells.Count) { PlaceDrop(drops[i], s.cell); drops[i].spawnedAt = t - s.age; drops[i].gameObject.SetActive(true); }
        }
        for (int f = 0; f < 2 && d.seen != null && f < d.seen.Length; f++) { UnpackSeen(mapSeen[f], d.seen[f]); mapDirty[f] = true; }
        Debug.Log($"[Quaker] LOADED {SaveSummary()}");
    }

    // a one-line description of the state, for the test logs
    string SaveSummary()
    {
        var ps = players[localId];
        return $"level={level + 1} pos=({ps.pos.x:0.0},{ps.pos.y:0.0},{ps.pos.z:0.0}) health={ps.health} armor={ps.armor} owned={ps.owned} weapon={cur} ammo={string.Join("/", ps.ammos)} kills={ps.kills} "
             + $"enemiesAlive={enemies.Count(e => !e.dead)}/{enemies.Count} hpSum={enemies.Where(e => !e.dead).Sum(e => e.hp)} pickupsOn={pickups.Count(p => !p.isDrop && p.gameObject.activeSelf)} dropsOn={drops.Count(p => p.gameObject.activeSelf)} "
             + $"explored={mapSeen[0].Cast<bool>().Count(b => b)}+{(mapSeen[1] == null ? 0 : mapSeen[1].Cast<bool>().Count(b => b))}";
    }

    // Test hooks: -savein N saves N seconds into the game (after hurting a few monsters); -loadgame starts from the save.
    void SaveTestTick(PlayerState ps)
    {
        if (!saveTest || saveTestDone || saveTestIn < 0 || Time.time < saveTestIn) return;
        saveTestDone = true;
        var live = enemies.Where(e => !e.dead).Take(4).ToList();
        if (live.Count > 1) { live[0].Damage(99999, localId); live[1].hp = Mathf.Max(1, live[1].hp / 2); }
        foreach (var p in pickups) if (!p.isDrop && p.gameObject.activeSelf) { p.gameObject.SetActive(false); p.respawnAt = float.MaxValue; break; }
        ps.health = 63; ps.armor = 40; ps.armorTier = 1; ps.owned |= 6; ps.ammos[1] = 17; SelectWeapon(1);
        SaveGame();
    }
}
