using System.Collections.Generic;
using UnityEngine;

// A locked vault: an iron door in a room wall, two cells of prizes behind it, and a gold key lying in another room (single player only).
// Walk up to the door carrying the key and it slides open; the key is used up.
public class VaultDoor : MonoBehaviour
{
    public bool open; public float height = 8f, slide; Vector3 home; bool homeSet; public float nextHint;
    void Update()
    {
        if (!homeSet) { home = transform.position; homeSet = true; }
        if (!open || slide >= 1f) return;
        slide = Mathf.Min(1f, slide + Time.deltaTime / .9f);
        transform.position = home + Vector3.up * (height - .3f) * slide;
    }
}

public partial class QuakerGame
{
    bool hasKey; readonly List<VaultDoor> vaultDoors = new List<VaultDoor>(); float vaultTestAt;

    void Say(string s) { saveMsg = s; saveMsgUntil = Time.unscaledTime + 3.5f; }

    // network games build the same level on every machine but the doors and keys only work offline: there the vault stays a sealed wall
    string[] VaultFilter(string[] rows)
    {
        if (rows == null || role == NetRole.Offline) return rows;
        var o = new string[rows.Length];
        for (int i = 0; i < rows.Length; i++) o[i] = rows[i].Replace('D', '#').Replace('k', '.');
        return o;
    }

    void SpawnVaultDoor(Vector3 p, float wallTop)
    {
        var door = GameObject.CreatePrimitive(PrimitiveType.Cube);
        door.name = "VaultDoor"; door.transform.SetParent(levelRoot.transform);
        door.transform.position = p + Vector3.up * wallTop / 2; door.transform.localScale = new Vector3(Cell * .98f, wallTop, Cell * .98f);
        door.GetComponent<Renderer>().sharedMaterial = Solid(new Color(.07f, .07f, .085f));
        var iron = Solid(new Color(.16f, .16f, .19f)); var gold = Glow(new Color(1f, .72f, .12f)); var hole = Solid(new Color(.02f, .02f, .02f));
        void Piece(Vector3 off, Vector3 size, Material m, int side)
        {
            var o = GameObject.CreatePrimitive(PrimitiveType.Cube); Destroy(o.GetComponent<Collider>());
            o.transform.SetParent(door.transform, false);
            // the door is a unit cube scaled (Cell, wallTop, Cell), so put each piece on a face and cancel the scale
            Quaternion q = Quaternion.Euler(0, side * 90f, 0);
            o.transform.localPosition = q * new Vector3(off.x / (Cell * .98f), off.y / wallTop - .5f, .5f + .001f);
            o.transform.localRotation = q;
            o.transform.localScale = new Vector3(size.x / (Cell * .98f), size.y / wallTop, size.z / (Cell * .98f));
            o.GetComponent<Renderer>().sharedMaterial = m;
        }
        for (int side = 0; side < 4; side++)
        {
            Piece(new Vector3(0, 1.1f, 0), new Vector3(3.3f, .26f, .04f), iron, side); Piece(new Vector3(0, 2.9f, 0), new Vector3(3.3f, .26f, .04f), iron, side);
            Piece(new Vector3(-1.5f, 2f, 0), new Vector3(.26f, 3.3f, .04f), iron, side); Piece(new Vector3(1.5f, 2f, 0), new Vector3(.26f, 3.3f, .04f), iron, side);
            Piece(new Vector3(0, 2f, 0), new Vector3(.7f, .9f, .05f), gold, side); Piece(new Vector3(0, 2f, 0), new Vector3(.22f, .3f, .07f), hole, side);
        }
        var vd = door.AddComponent<VaultDoor>(); vd.height = wallTop; vaultDoors.Add(vd);
    }

    void SpawnKey(Vector3 p)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        g.transform.SetParent(levelRoot.transform);
        g.transform.position = p + Vector3.up * 1.0f; g.transform.localScale = new Vector3(.25f, .7f, .25f);
        g.GetComponent<Collider>().isTrigger = true;
        g.GetComponent<Renderer>().material = Glow(new Color(1f, .75f, .1f));
        var head = GameObject.CreatePrimitive(PrimitiveType.Cube); Destroy(head.GetComponent<Collider>());
        head.transform.SetParent(g.transform, false); head.transform.localPosition = new Vector3(0, .6f, 0); head.transform.localScale = new Vector3(2.2f, .5f, 1.2f);
        head.GetComponent<Renderer>().material = Glow(new Color(1f, .75f, .1f));
        var lg = new GameObject("KeyGlow"); lg.transform.SetParent(g.transform, false);
        var l = lg.AddComponent<Light>(); l.type = LightType.Point; l.range = 6; l.intensity = 1.2f; l.color = new Color(1f, .75f, .2f);
        var pk = g.AddComponent<Pickup>(); pk.isKey = true; pickups.Add(pk);
    }

    // every frame in single player: open a door the player stands at while carrying the key, or hint that it is locked
    void VaultTick()
    {
        if (role != NetRole.Offline || vaultDoors.Count == 0 || !players.TryGetValue(localId, out var me) || !me.alive) return;
        foreach (var d in vaultDoors)
        {
            if (d == null || d.open) continue;
            var dp = d.transform.position; var dx = me.pos.x - dp.x; var dz = me.pos.z - dp.z;
            if (Mathf.Abs(me.pos.y - (dp.y - d.height / 2)) > d.height || dx * dx + dz * dz > (Cell * .5f + 1.8f) * (Cell * .5f + 1.8f)) continue;
            if (hasKey) { hasKey = false; d.open = true; Say("DOOR UNLOCKED"); Sfx.Play(Sfx.Thump, dp, 1f); Sfx.Play(Sfx.Chains, dp, .8f); }
            else if (Time.time >= d.nextHint) { d.nextHint = Time.time + 4f; Say("LOCKED  -  find the gold key"); Sfx.Play(Sfx.Creak, dp, .5f); }
        }
    }

    // test flag: -doorlook walks the player up to the first vault door (add -givekey to carry the key)
    void VaultTestTick()
    {
        if (vaultTestAt < 0 || vaultDoors.Count == 0) return;
        if (vaultTestAt == 0) { bool want = false; foreach (var a in System.Environment.GetCommandLineArgs()) if (a == "-doorlook") want = true; if (!want) { vaultTestAt = -1; return; } vaultTestAt = Time.time + 2f; return; }
        if (Time.time < vaultTestAt) return;
        vaultTestAt = -1;
        var d = vaultDoors[0]; var dp = d.transform.position;
        int keys = 0; foreach (var pk in pickups) if (pk != null && pk.isKey) keys++;
        Debug.Log("Q3 vault: doors=" + vaultDoors.Count + " keys=" + keys + " level=" + (level + 1));
        // stand in the open cell beside the door, looking at it
        Vector3[] dirs = { Vector3.right, Vector3.left, Vector3.forward, Vector3.back };
        foreach (var dir in dirs)
        {
            var stand = new Vector3(dp.x, 1.1f, dp.z) - dir * (Cell * .5f + 1.4f);
            int cx = Mathf.FloorToInt((dp.x - dir.x * Cell) / Cell), cz = Mathf.FloorToInt((dp.z - dir.z * Cell) / Cell);
            if (cz < 0 || cz >= map.Length || cx < 0 || cx >= map[0].Length || map[cz][cx] != '.') continue;
            Teleport(new Vector3(dp.x, 1.1f, dp.z) - dir * (Cell * .5f + 1.4f) + Vector3.up * (dp.y - d.height / 2));
            yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg; pitch = 0;
            foreach (var a in System.Environment.GetCommandLineArgs()) if (a == "-givekey") hasKey = true;
            break;
        }
    }

    void DrawVaultHud()
    {
        if (!hasKey || role != NetRole.Offline) return;
        var st = new GUIStyle(small) { fontSize = 22 };
        GUI.color = Color.black; GUI.Label(new Rect(22, 102, 300, 30), "GOLD KEY", st);
        GUI.color = new Color(1f, .8f, .25f); GUI.Label(new Rect(20, 100, 300, 30), "GOLD KEY", st); GUI.color = Color.white;
    }
}
