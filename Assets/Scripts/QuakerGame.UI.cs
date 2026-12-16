using System.Linq;
using UnityEngine;

public partial class QuakerGame
{
    GUIStyle big, small, center, tag;
    bool stylesReady;

    void EnsureStyles()
    {
        if (stylesReady) return;
        stylesReady = true;
        big = new GUIStyle(GUI.skin.label) { fontSize = 40, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        small = new GUIStyle(GUI.skin.label) { fontSize = 26, fontStyle = FontStyle.Bold };
        center = new GUIStyle(GUI.skin.label) { fontSize = 18, alignment = TextAnchor.MiddleCenter, wordWrap = true };
        tag = new GUIStyle(GUI.skin.label) { fontSize = 14, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        GUI.skin.button.fontSize = 18; GUI.skin.textField.fontSize = 18; GUI.skin.label.fontSize = 16;
    }

    void OnGUI()
    {
        EnsureStyles();
        if (!started) DrawMenu(); else DrawHud();
    }

    void DrawMenu()
    {
        float w = 480, h = 480;
        GUILayout.BeginArea(new Rect((Screen.width - w) / 2, (Screen.height - h) / 2, w, h), GUI.skin.box);
        GUILayout.Label("QUAKER 3D", big);
        GUILayout.Space(6);
        GUILayout.BeginHorizontal(); GUILayout.Label("Name", GUILayout.Width(60)); playerName = GUILayout.TextField(playerName, 16); GUILayout.EndHorizontal();
        GUILayout.Space(8);
        if (connecting)
        {
            GUILayout.Label(netStatus, center);
            if (GUILayout.Button("Cancel", GUILayout.Height(36))) CancelJoin();
        }
        else
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label("Difficulty (solo / co-op)", GUILayout.Width(210));
            difficulty = (Difficulty)GUILayout.Toolbar((int)difficulty, new[] { "Easy", "Normal", "Hard" }, GUILayout.Height(30));
            GUILayout.EndHorizontal();
            GUILayout.Space(4);
            if (GUILayout.Button("Solo (12-level campaign)", GUILayout.Height(36))) BeginGame(NetRole.Offline, GameMode.Coop);
            if (GUILayout.Button("Host Co-op  (up to 8 players)", GUILayout.Height(36))) BeginGame(NetRole.Host, GameMode.Coop);
            if (GUILayout.Button("Host PvP Deathmatch  (first to " + FragLimit + ")", GUILayout.Height(36))) BeginGame(NetRole.Host, GameMode.Pvp);
            GUILayout.Space(8);
            GUILayout.Label("Join a game (host IP, e.g. 192.168.1.20 or 1.2.3.4:7777):");
            joinIp = GUILayout.TextField(joinIp, 64);
            if (GUILayout.Button("Join", GUILayout.Height(36))) BeginJoin();
            GUILayout.Space(4);
            GUILayout.Label(netStatus, center);
        }
        GUILayout.EndArea();
    }

    void DrawHud()
    {
        var ps = players[localId];
        if (hurt > 0) { GUI.color = new Color(1, 0, 0, hurt * .4f); GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture); }
        if (flash > 0) { GUI.color = new Color(1, .8f, .3f, flash * .25f); GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture); }
        GUI.color = Color.white;
        float cx = Screen.width / 2f, cy = Screen.height / 2f;
        GUI.DrawTexture(new Rect(cx - 1, cy - 8, 2, 16), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(cx - 8, cy - 1, 16, 2), Texture2D.whiteTexture);

        EnsureHudArt();
        float sc = Mathf.Max(1f, Screen.height / 900f), pad = 20 * sc, box = 84 * sc, by = Screen.height - box - pad;
        var num = new GUIStyle(big) { fontSize = Mathf.RoundToInt(48 * sc), alignment = TextAnchor.MiddleLeft };
        var wname = new GUIStyle(tag) { fontSize = Mathf.RoundToInt(14 * sc), alignment = TextAnchor.LowerLeft };

        // bottom right: a picture of the ammo with the quantity left to its right
        int ammo = ps.ammos[cur];
        float ax = Screen.width - pad - box - 10 * sc - 190 * sc;
        GUI.color = Color.white; GUI.DrawTexture(new Rect(ax, by, box, box), ammoIcons[cur]);
        GUI.color = Weapons.All[cur].color; GUI.Label(new Rect(ax + box + 10 * sc, by, 200 * sc, 24 * sc), Weapons.All[cur].name.ToUpper(), wname);
        GUI.color = ammo > 0 ? Color.yellow : Color.red; GUI.Label(new Rect(ax + box + 10 * sc, by + 18 * sc, 190 * sc, box - 18 * sc), ammo.ToString(), num);

        // bottom left: the player's face with the health to its right
        float fx = pad;
        int fs = !ps.alive || ps.health <= 0 ? 3 : ps.health < 30 ? 2 : ps.health < 65 ? 1 : 0;
        GUI.color = Color.white; GUI.DrawTexture(new Rect(fx, by, box, box), faces[fs]);
        if (hurt > 0) { GUI.color = new Color(1, 0, 0, hurt * .5f); GUI.DrawTexture(new Rect(fx, by, box, box), Texture2D.whiteTexture); }
        GUI.color = ps.health > 30 ? Color.white : Color.red; GUI.Label(new Rect(fx + box + 10 * sc, by, 200 * sc, box), ps.health.ToString(), num);

        // weapon slots, bottom centre
        for (int k = 0; k < Weapons.Count; k++)
        {
            var r = new Rect(Screen.width / 2f - Weapons.Count * 26f * sc + k * 52f * sc, Screen.height - 54 * sc - pad * .5f, 48 * sc, 42 * sc);
            bool own = ((ps.owned >> k) & 1) != 0;
            GUI.color = new Color(0, 0, 0, .55f); GUI.DrawTexture(r, Texture2D.whiteTexture);
            if (k == cur) { GUI.color = Weapons.All[k].color; GUI.DrawTexture(new Rect(r.x, r.y, r.width, 3), Texture2D.whiteTexture); }
            GUI.color = own ? (k == cur ? Color.white : new Color(1, 1, 1, .8f)) : new Color(1, 1, 1, .2f);
            GUI.Label(new Rect(r.x + 3, r.y + 2, 40 * sc, 22 * sc), (k + 1).ToString(), tag);
            if (own) { GUI.color = Weapons.All[k].color; GUI.Label(new Rect(r.x, r.y + 20 * sc, r.width, 20 * sc), ps.ammos[k].ToString(), new GUIStyle(tag) { fontSize = Mathf.RoundToInt(11 * sc) }); }
        }
        GUI.color = Color.white;
        string top = mode == GameMode.Pvp ? $"FRAGS {ps.kills}/{FragLimit}" : $"KILLS {ps.kills}   ENEMIES LEFT {enemies.Count(e => !e.dead)}";
        GUI.Label(new Rect(20, 10, 600, 40), top, small);
        string lvl = $"LEVEL {level + 1}/{QuakerLevels.Count}  {QuakerLevels.Names[level]}" + (mode == GameMode.Coop ? $"  [{difficulty}]" : "");
        GUI.Label(new Rect(Screen.width - 760, 10, 740, 40), lvl, new GUIStyle(small) { alignment = TextAnchor.UpperRight, fontSize = 22 });
        string info = role == NetRole.Host ? hostInfo : role == NetRole.Client ? "Connected  |  " + players.Count + " players" : "Solo";
        GUI.Label(new Rect(20, 46, 900, 30), info + "   [1-6 / wheel] weapons   [Tab] scoreboard   [Esc] menu", GUI.skin.label);

        // name tags
        var c = cam ? cam.GetComponent<Camera>() : null;
        if (c != null)
            foreach (var p in players.Values)
            {
                if (p.id == localId || !p.alive) continue;
                Vector3 sp = c.WorldToScreenPoint(p.pos + Vector3.up * 1.5f);
                if (sp.z > 0) GUI.Label(new Rect(sp.x - 80, Screen.height - sp.y - 12, 160, 24), p.name, tag);
            }

        if (phase == Phase.Over)
        {
            string head = mode == GameMode.Pvp ? (players.TryGetValue(winnerId, out var w) ? w.name + " WINS!" : "ROUND OVER") : (CampaignComplete ? "CAMPAIGN COMPLETE!\nAll 12 levels cleared" : $"LEVEL {level + 1} CLEARED");
            GUI.Label(new Rect(0, 0, Screen.width, Screen.height), head + "\nNext level in " +Mathf.CeilToInt(Mathf.Max(0, phaseEnd - Time.time)), big);
        }
        else if (!ps.alive)
        {
            int left = role == NetRole.Client ? ps.respawnIn : Mathf.CeilToInt(Mathf.Max(0, ps.respawnAt - Time.time));
            GUI.color = Color.red;
            GUI.Label(new Rect(0, 0, Screen.width, Screen.height), "YOU DIED\nRespawning in " + left, big);
            GUI.color = Color.white;
        }

        if (Input.GetKey(KeyCode.Tab)) DrawScoreboard();

        if (!bot && Cursor.lockState != CursorLockMode.Locked)
        {
            float pw = 300, ph = 170;
            GUILayout.BeginArea(new Rect((Screen.width - pw) / 2, (Screen.height - ph) / 2, pw, ph), GUI.skin.box);
            GUILayout.Label("PAUSED", big);
            if (GUILayout.Button("Resume", GUILayout.Height(36))) Cursor.lockState = CursorLockMode.Locked;
            if (GUILayout.Button(role == NetRole.Offline ? "Quit to menu" : "Leave game", GUILayout.Height(36))) QuitToMenu();
            GUILayout.EndArea();
        }
    }

    void DrawScoreboard()
    {
        var list = players.Values.OrderByDescending(p => p.kills).ThenBy(p => p.deaths).ToList();
        float w = 460, h = 60 + list.Count * 30;
        GUILayout.BeginArea(new Rect((Screen.width - w) / 2, 120, w, h), GUI.skin.box);
        GUILayout.Label("SCOREBOARD", center);
        foreach (var p in list)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label((p.id == localId ? "> " : "  ") + p.name, GUILayout.Width(240));
            GUILayout.Label("K " + p.kills, GUILayout.Width(70));
            GUILayout.Label("D " + p.deaths, GUILayout.Width(70));
            GUILayout.EndHorizontal();
        }
        GUILayout.EndArea();
    }
}

