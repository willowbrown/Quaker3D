using System.Collections.Generic;
using UnityEngine;

// Health and ammo boxes that turn up at random places (either floor) while you play.
// The map is built identically on every machine, so the host just says which open cell each box is in.
public partial class QuakerGame
{
    readonly List<Vector3> openCells = new List<Vector3>();
    readonly List<Pickup> drops = new List<Pickup>();
    float nextDrop;
    const int DropsPerKind = 5;

    void BuildDropPool()
    {
        openCells.Clear(); drops.Clear();
        for (int z = 0; z < map.Length; z++) for (int x = 0; x < map[z].Length; x++) if (map[z][x] == '.') openCells.Add(new Vector3((x + .5f) * Cell, 0, (z + .5f) * Cell));
        if (map2 != null) for (int z = 0; z < map2.Length; z++) for (int x = 0; x < map2[z].Length; x++) if (map2[z][x] == '.') openCells.Add(new Vector3((x + .5f) * Cell, UY, (z + .5f) * Cell));
        for (int k = 0; k < DropsPerKind * 2; k++)
        {
            if (k < DropsPerKind) SpawnMedkit(Vector3.zero); else SpawnPickup(Vector3.zero, false);
            var pk = pickups[pickups.Count - 1];
            pk.isDrop = true; pk.respawnAt = float.MaxValue; pk.gameObject.SetActive(false); drops.Add(pk);
        }
        for (int t = 0; t < Armors.Count; t++)                                      // one armor of each kind, in order from the weakest up
        {
            SpawnArmorPickup(Vector3.zero, t);
            var pk = pickups[pickups.Count - 1];
            pk.isDrop = true; pk.respawnAt = float.MaxValue; pk.gameObject.SetActive(false); drops.Add(pk);
        }
        nextDrop = Time.time + 6f;
    }

    void PlaceDrop(Pickup pk, int cell)
    {
        pk.cell = cell; pk.spawnedAt = Time.time;
        pk.transform.position = openCells[cell] + Vector3.up * (pk.armorTier >= 0 ? 1.1f : pk.isHealth ? .75f : .8f);
        pk.Rebase();
    }

    // host / offline: every few seconds one box appears somewhere out of sight of the players, and old ones fade away
    void DropTick()
    {
        if (phase != Phase.Playing || drops.Count == 0 || openCells.Count == 0) return;
        float t = Time.time;
        foreach (var d in drops) if (d.gameObject.activeSelf && t - d.spawnedAt > 60f) d.gameObject.SetActive(false);
        if (t < nextDrop) return;
        float dm = difficulty == Difficulty.Easy ? .8f : difficulty == Difficulty.Hard ? 1.3f : 1f;
        nextDrop = t + Random.Range(6f, 12f) * dm;
        bool low = false; foreach (var p in players.Values) if (p.alive && p.health < 60) low = true;
        // what turns up: health (more often when someone is hurt), armor (about one in three), or an ammo box
        float roll = Random.value, healthShare = low ? .55f : .35f;
        int kind = roll < healthShare ? 0 : roll < healthShare + .34f ? 2 : 1;      // 0 health, 1 ammo, 2 armor
        Pickup pick = null;
        if (kind == 2)
        {
            var armors = new List<Pickup>();                                         // free armors, weakest first: the stronger the rarer
            foreach (var d in drops) if (!d.gameObject.activeSelf && d.armorTier >= 0) armors.Add(d);
            if (armors.Count > 0) pick = armors[Mathf.Min(Random.Range(0, armors.Count), Random.Range(0, armors.Count))];
        }
        else foreach (var d in drops) if (!d.gameObject.activeSelf && d.armorTier < 0 && d.isHealth == (kind == 0)) { pick = d; break; }
        if (pick == null) foreach (var d in drops) if (!d.gameObject.activeSelf) { pick = d; break; }
        if (pick == null) return;
        for (int tries = 0; tries < 25; tries++)
        {
            int ci = Random.Range(0, openCells.Count); Vector3 c = openCells[ci] + Vector3.up * .9f;
            bool ok = true;
            foreach (var p in players.Values) if (p.alive && (p.pos - c).sqrMagnitude < 36f) { ok = false; break; }
            if (ok) foreach (var d in drops) if (d.gameObject.activeSelf && d.cell == ci) { ok = false; break; }
            if (!ok) continue;
            PlaceDrop(pick, ci); pick.gameObject.SetActive(true); return;
        }
    }
}
