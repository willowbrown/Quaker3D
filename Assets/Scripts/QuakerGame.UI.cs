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
        if (!started) DrawMenu(); else { DrawHud(); DrawVaultHud(); }
        QuakerTouch.Draw();
        if (Time.unscaledTime < saveMsgUntil)
        {
            var st = new GUIStyle(big) { fontSize = 30 };
            GUI.color = Color.black; GUI.Label(new Rect(2, Screen.height * .14f + 2, Screen.width, 50), saveMsg, st);
            GUI.color = new Color(1f, .85f, .4f); GUI.Label(new Rect(0, Screen.height * .14f, Screen.width, 50), saveMsg, st); GUI.color = Color.white;
        }
    }
    SaveData menuSave; bool menuSaveRead;
    static readonly string[] DiffNames = { "Easy", "Normal", "Hard" };

    enum MenuPage { Main, Single, Multi, Options, Character }
    static MenuPage nextPage = MenuPage.Main; MenuPage page = nextPage; int optTab; GUIStyle menuBtn;

    void DrawMenu()
    {
        if (menuBtn == null) menuBtn = new GUIStyle(GUI.skin.button) { fontSize = 22 };
        if (connecting) page = MenuPage.Multi;
        bool inGame = started;
        if (inGame) { GUI.color = new Color(0, 0, 0, .55f); GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture); GUI.color = Color.white; }
        if (page != MenuPage.Single) menuSaveRead = false;
        else if (!menuSaveRead) { menuSave = ReadSave(); menuSaveRead = true; }
        bool canSavePage = inGame && role == NetRole.Offline;
        float w = 520, h = page == MenuPage.Multi ? 780 + Mathf.Max(0, Mathf.Min(lanView.Count, 5) - 1) * 36 : page == MenuPage.Options ? (optTab == 2 && QuakerPad.Present ? 700 : 510) : page == MenuPage.Single && menuSave != null ? 480 : inGame ? (canSavePage ? 510 : 440) : 380;
        if (page == MenuPage.Single) h += 50; if (page == MenuPage.Character) { w = 800; h = 690; }
        h = Mathf.Min(h, Screen.height - 20);                                   // small windows: the Multiplayer page scrolls
        GUILayout.BeginArea(new Rect((Screen.width - w) / 2, (Screen.height - h) / 2, w, h), GUI.skin.box);
        GUILayout.Label("QUAKER 3D", big);
        GUILayout.Space(10);
        bool scrollOpen = page == MenuPage.Multi;
        if (scrollOpen) multiScroll = GUILayout.BeginScrollView(multiScroll);
        switch (page)
        {
            case MenuPage.Main:
                if (inGame)
                {
                    GUILayout.Label(role == NetRole.Offline ? "GAME PAUSED" : "GAME IN PROGRESS", center);
                    if (GUILayout.Button("Resume Game", menuBtn, GUILayout.Height(52))) QuakerCursor.lockState = CursorLockMode.Locked;
                    if (canSavePage)
                    {
                        GUI.enabled = CanSave;
                        if (GUILayout.Button("Save Game   [F5]", menuBtn, GUILayout.Height(52))) SaveGame();
                        GUI.enabled = true;
                    }
                }
                if (GUILayout.Button("Single Player", menuBtn, GUILayout.Height(52))) { if (inGame) QuitToMenuPage(MenuPage.Single); else page = MenuPage.Single; }
                if (GUILayout.Button(inGame ? "Find / Join a Game" : "Multiplayer", menuBtn, GUILayout.Height(52))) { if (inGame) QuitToMenuPage(MenuPage.Multi); else page = MenuPage.Multi; }
                if (GUILayout.Button("Options", menuBtn, GUILayout.Height(52))) page = MenuPage.Options;
                if (GUILayout.Button("Quit", menuBtn, GUILayout.Height(52)))
                {
                    QuakerSettings.Save();
#if UNITY_EDITOR
                    UnityEditor.EditorApplication.isPlaying = false;
#endif
                    Application.Quit();
                }
                break;

            case MenuPage.Single:
                GUILayout.Label("Single Player - 24-level campaign", center);
                GUILayout.Space(6);
                CharPicker(); GUILayout.Space(6);
                GUILayout.Label("Difficulty");
                difficulty = (Difficulty)GUILayout.Toolbar((int)difficulty, new[] { "Easy", "Normal", "Hard" }, GUILayout.Height(40));
                GUILayout.Space(14);
                if (menuSave != null)
                {
                    GUILayout.Label($"Saved game: level {menuSave.level + 1}, {menuSave.levelName?.Replace("  [BOSS]", "").Replace("  [FINAL BOSS]", "")}\n{DiffNames[Mathf.Clamp(menuSave.difficulty, 0, 2)]}  -  {menuSave.stamp}", center);
                    if (GUILayout.Button("Continue Saved Game", menuBtn, GUILayout.Height(52))) LoadGame();
                    GUILayout.Space(4);
                }
                if (GUILayout.Button(menuSave != null ? "New Campaign" : "Start Campaign", menuBtn, GUILayout.Height(52))) BeginGame(NetRole.Offline, GameMode.Coop);
                if (GUILayout.Button("Back", menuBtn, GUILayout.Height(44))) page = MenuPage.Main;
                break;

            case MenuPage.Multi:
                GUILayout.BeginHorizontal(); GUILayout.Label("Name", GUILayout.Width(60)); playerName = GUILayout.TextField(playerName, 16); GUILayout.EndHorizontal();
                CharPicker();
                GUILayout.Space(8);
                if (connecting)
                {
                    GUILayout.Label(netStatus, center);
                    if (GUILayout.Button("Cancel", menuBtn, GUILayout.Height(44))) CancelJoin();
                }
                else
                {
                    GUILayout.BeginHorizontal();
                    GUILayout.Label("Co-op difficulty", GUILayout.Width(140));
                    difficulty = (Difficulty)GUILayout.Toolbar((int)difficulty, new[] { "Easy", "Normal", "Hard" }, GUILayout.Height(30));
                    GUILayout.EndHorizontal();
                    GUILayout.Space(4);
                    if (GUILayout.Button("Host Co-op  (up to 8 players)", menuBtn, GUILayout.Height(44))) BeginGame(NetRole.Host, GameMode.Coop);
                    if (GUILayout.Button("Host PvP Deathmatch  (first to " + FragLimit + ")", menuBtn, GUILayout.Height(44))) BeginGame(NetRole.Host, GameMode.Pvp);
                    if (GUILayout.Button("Host Team Battle  (up to 18 players)", menuBtn, GUILayout.Height(44))) BeginGame(NetRole.Host, GameMode.Team);
                    {
                        int[] capOpt = { 1, 3, 5, 10 }, timeOpt = { 0, 5, 10, 20 };
                        int ci = System.Array.IndexOf(capOpt, tmCaps), ti = System.Array.IndexOf(timeOpt, tmMinutes);
                        GUILayout.BeginHorizontal();
                        GUILayout.Label("Team Battle: captures to win", GUILayout.Width(200));
                        ci = GUILayout.Toolbar(ci < 0 ? 1 : ci, new[] { "1", "3", "5", "10" }, GUILayout.Height(26)); tmCaps = capOpt[ci];
                        GUILayout.EndHorizontal();
                        GUILayout.BeginHorizontal();
                        GUILayout.Label("Time limit", GUILayout.Width(200));
                        ti = GUILayout.Toolbar(ti < 0 ? 2 : ti, new[] { "None", "5m", "10m", "20m" }, GUILayout.Height(26)); tmMinutes = timeOpt[ti];
                        GUILayout.EndHorizontal();
                        tmFriendly = GUILayout.Toggle(tmFriendly, "  Team Battle friendly fire", GUILayout.Height(24));
                        tmField = GUILayout.Toggle(tmField, "  Team Battle map: outdoor Open Field", GUILayout.Height(24));
                        tmBots = GUILayout.Toggle(tmBots, "  Team Battle: bots fill empty classes", GUILayout.Height(24));
                    }
                    joinSelf = GUILayout.Toggle(joinSelf, "  Also open a second window and join my game", GUILayout.Height(26));
                    if (GUILayout.Button("Dedicated Server  (Co-op)", menuBtn, GUILayout.Height(36))) { dedicated = true; BeginGame(NetRole.Host, GameMode.Coop); }
                    if (GUILayout.Button("Dedicated Server  (PvP)", menuBtn, GUILayout.Height(36))) { dedicated = true; BeginGame(NetRole.Host, GameMode.Pvp); }
                    if (GUILayout.Button("Dedicated Server  (Team Battle)", menuBtn, GUILayout.Height(36))) { dedicated = true; BeginGame(NetRole.Host, GameMode.Team); }
                    GUILayout.Space(6);
                    GUILayout.Label("Games found on your network:");
                    if (lanView.Count == 0) GUILayout.Label("   Searching...  none found yet\n   Not listed? Type the server's IP below (over Tailscale: 100.x.x.x) and click Join.", center);
                    foreach (var lg in lanView.Take(5))
                    {
                        GUILayout.BeginHorizontal();
                        GUILayout.Label($"{lg.name}  -  {(lg.mode == GameMode.Pvp ? "PvP" : lg.mode == GameMode.Team ? "Team Battle" : "Co-op")}, level {lg.level + 1}, {lg.players}/{(lg.mode == GameMode.Team ? TeamMax : MaxPlayers)}", GUILayout.Width(380));
                        if (GUILayout.Button("Join", GUILayout.Width(100), GUILayout.Height(30))) { joinIp = lg.ep.Address + ":" + lg.ep.Port; BeginJoin(); }
                        GUILayout.EndHorizontal();
                    }
                    GUILayout.Space(8);
                    GUILayout.Label("Or type a host IP (e.g. 192.168.1.20 or 1.2.3.4:7777):");
                    joinIp = GUILayout.TextField(joinIp, 64);
                    if (GUILayout.Button("Join", menuBtn, GUILayout.Height(44))) BeginJoin();
                    GUILayout.Space(2);
                    GUILayout.Label(netStatus, center);
                    if (GUILayout.Button("Back", menuBtn, GUILayout.Height(40))) page = MenuPage.Main;
                }
                break;

            case MenuPage.Character: DrawCharacterPage(); break;

            case MenuPage.Options:
                DrawOptions();
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("Back", menuBtn, GUILayout.Height(44))) { QuakerSettings.Save(); page = MenuPage.Main; }
                break;
        }
        if (scrollOpen) GUILayout.EndScrollView();
        GUILayout.EndArea();
    }
    Vector2 multiScroll;

    GUIStyle sliderTrack, sliderThumb;
    static Texture2D Flat(Color c) { var t = new Texture2D(1, 1); t.SetPixel(0, 0, c); t.Apply(); return t; }

    float SliderRow(string label, float v, float min, float max, string fmt)
    {
        if (sliderTrack == null)
        {
            sliderTrack = new GUIStyle(GUI.skin.horizontalSlider) { fixedHeight = 10, margin = new RectOffset(4, 4, 10, 4) }; sliderTrack.normal.background = Flat(new Color(.35f, .35f, .38f));
            sliderThumb = new GUIStyle(GUI.skin.horizontalSliderThumb) { fixedWidth = 16, fixedHeight = 26 }; sliderThumb.normal.background = Flat(new Color(1f, .62f, .2f)); sliderThumb.hover.background = sliderThumb.normal.background; sliderThumb.active.background = sliderThumb.normal.background;
        }
        GUILayout.BeginHorizontal();
        GUILayout.Label(label, GUILayout.Width(170));
        v = GUILayout.HorizontalSlider(v, min, max, sliderTrack, sliderThumb, GUILayout.Width(200));
        GUILayout.Label(string.Format(fmt, v), GUILayout.Width(70));
        GUILayout.EndHorizontal();
        GUILayout.Space(6);
        return v;
    }

    // Sound and video settings; used by the main menu and the pause menu.
    void DrawOptions()
    {
        optTab = GUILayout.Toolbar(optTab, new[] { "Sound", "Video", "Controller", "Aiming" }, GUILayout.Height(38));
        GUILayout.Space(14);
        if (optTab == 0)
        {
            float m = SliderRow("Master volume", QuakerSettings.master, 0, 1, "{0:P0}");
            if (!Mathf.Approximately(m, QuakerSettings.master)) { QuakerSettings.master = m; AudioListener.volume = m; }
            QuakerSettings.effects = SliderRow("Effects volume", QuakerSettings.effects, 0, 1, "{0:P0}");
            QuakerSettings.music = SliderRow("Music volume", QuakerSettings.music, 0, 1, "{0:P0}");
            GUILayout.Space(6);
            if (GUILayout.Button("Test sound", GUILayout.Height(36))) { Sfx.Play(Sfx.Shot0 + 1, cam ? cam.position : Vector3.zero); }
        }
        else if (optTab == 2) DrawPadSetup();
        else if (optTab == 3)
        {
            QuakerSettings.aim = SliderRow("Auto aim", QuakerSettings.aim, 0, 1, "{0:P0}");
            GUILayout.Space(8);
            GUILayout.Label(QuakerSettings.aim <= .01f ? "Off: your shots go exactly where the crosshair points." : "Your shots are pulled toward the enemy nearest your crosshair, when you can see them. Turn it down for a more manual game, up for more help.", GUILayout.Height(70));
        }
        else
        {
            bool fs = GUILayout.Toggle(QuakerSettings.fullscreen, "  Fullscreen", GUILayout.Height(28));
            var res = QuakerSettings.Resolutions();
            int ri = res.FindIndex(r => r.x == (QuakerSettings.resW > 0 ? QuakerSettings.resW : Screen.width) && r.y == (QuakerSettings.resW > 0 ? QuakerSettings.resH : Screen.height));
            if (ri < 0) ri = res.Count - 1;
            GUILayout.BeginHorizontal();
            GUILayout.Label("Resolution", GUILayout.Width(120));
            int nri = ri;
            if (GUILayout.Button("<", GUILayout.Width(36))) nri = (ri + res.Count - 1) % res.Count;
            GUILayout.Label(res[ri].x + " x " + res[ri].y, center, GUILayout.Width(170));
            if (GUILayout.Button(">", GUILayout.Width(36))) nri = (ri + 1) % res.Count;
            GUILayout.EndHorizontal();
            if (nri != ri || fs != QuakerSettings.fullscreen)
            {
                QuakerSettings.fullscreen = fs; QuakerSettings.resW = res[nri].x; QuakerSettings.resH = res[nri].y;
                QuakerSettings.ApplyResolution();
            }
            GUILayout.Space(6);
            var qn = QualitySettings.names; int q = Mathf.Clamp(QuakerSettings.quality < 0 ? QualitySettings.GetQualityLevel() : QuakerSettings.quality, 0, qn.Length - 1);
            GUILayout.BeginHorizontal();
            GUILayout.Label("Graphics quality", GUILayout.Width(150));
            int nq = q;
            if (GUILayout.Button("<", GUILayout.Width(36))) nq = (q + qn.Length - 1) % qn.Length;
            GUILayout.Label(qn[q], center, GUILayout.Width(140));
            if (GUILayout.Button(">", GUILayout.Width(36))) nq = (q + 1) % qn.Length;
            GUILayout.EndHorizontal();
            if (nq != q || QuakerSettings.quality < 0) { QuakerSettings.quality = nq; if (nq != q) QualitySettings.SetQualityLevel(nq, true); }
            GUILayout.Space(6);
            bool vs = GUILayout.Toggle(QuakerSettings.vsync, "  Vertical sync", GUILayout.Height(28));
            if (vs != QuakerSettings.vsync) { QuakerSettings.vsync = vs; QualitySettings.vSyncCount = vs ? 1 : 0; }
            GUILayout.Space(6);
            QuakerSettings.sens = SliderRow("Mouse sensitivity", QuakerSettings.sens, .3f, 5f, "{0:0.0}");
            float f = SliderRow("Field of view", QuakerSettings.fov, 60, 110, "{0:0}°");
            if (!Mathf.Approximately(f, QuakerSettings.fov)) { QuakerSettings.fov = f; if (cam) { var cc2 = cam.GetComponent<Camera>(); if (cc2) cc2.fieldOfView = f; } }
        }
    }

    void DrawHud()
    {
        var ps = players[localId];
        if (dedicated) { DrawServerPanel(); return; }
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
        GUI.color = ammo > 0 || Weapons.All[cur].kind == 4 ? Color.yellow : Color.red; GUI.Label(new Rect(ax + box + 10 * sc, by + 18 * sc, 190 * sc, box - 18 * sc), Weapons.All[cur].kind == 4 ? "∞" : ammo.ToString(), num);

        // bottom left: the player's face with the health to its right
        float fx = pad;
        int fs = !ps.alive || ps.health <= 0 ? 3 : ps.health < 30 ? 2 : ps.health < 65 ? 1 : 0;
        GUI.color = Color.white; GUI.DrawTexture(new Rect(fx, by, box, box), faces[fs]);
        if (hurt > 0) { GUI.color = new Color(1, 0, 0, hurt * .5f); GUI.DrawTexture(new Rect(fx, by, box, box), Texture2D.whiteTexture); }
        float ic = box * .62f;
        GUI.color = ps.health > 30 ? Color.white : new Color(1f, .35f, .3f); GUI.DrawTexture(new Rect(fx + box + 8 * sc, by + (box - ic) / 2, ic, ic), snakeHud);
        GUI.color = ps.health > 30 ? Color.white : Color.red; GUI.Label(new Rect(fx + box + 14 * sc + ic, by, 200 * sc, box), ps.health.ToString(), num);

        // armor: a picture of the armor you wear with the points left to its right
        float arx = fx + box + 150 * sc + box * .62f + 14 * sc; bool wearing = ps.armorTier >= 0 && ps.armor > 0;
        int at = wearing ? ps.armorTier : 0;
        GUI.color = wearing ? Color.white : new Color(1, 1, 1, .22f); GUI.DrawTexture(new Rect(arx, by, box, box), armorIcons[at]);
        if (wearing) { GUI.color = Armors.All[at].color; GUI.Label(new Rect(arx + box + 10 * sc, by, 220 * sc, 24 * sc), Armors.All[at].name.ToUpper(), wname); }
        GUI.color = wearing ? Color.white : new Color(1, 1, 1, .3f); GUI.Label(new Rect(arx + box + 10 * sc, by + 18 * sc, 180 * sc, box - 18 * sc), ps.armor.ToString(), num);

        // weapon slots, bottom centre
        for (int k = 0; k < Weapons.Count; k++)
        {
            var r = new Rect(Screen.width / 2f - Weapons.Count * 26f * sc + k * 52f * sc, Screen.height - 54 * sc - pad * .5f, 48 * sc, 42 * sc);
            bool own = ((ps.owned >> k) & 1) != 0;
            GUI.color = new Color(0, 0, 0, .55f); GUI.DrawTexture(r, Texture2D.whiteTexture);
            if (k == cur) { GUI.color = Weapons.All[k].color; GUI.DrawTexture(new Rect(r.x, r.y, r.width, 3), Texture2D.whiteTexture); }
            GUI.color = own ? (k == cur ? Color.white : new Color(1, 1, 1, .8f)) : new Color(1, 1, 1, .2f);
            GUI.Label(new Rect(r.x + 3, r.y + 2, 40 * sc, 22 * sc), ((k + 1) % 10).ToString(), tag);
            if (own) { GUI.color = Weapons.All[k].color; GUI.Label(new Rect(r.x, r.y + 20 * sc, r.width, 20 * sc), (Weapons.All[k].kind == 4 ? "∞" : ps.ammos[k].ToString()), new GUIStyle(tag) { fontSize = Mathf.RoundToInt(11 * sc) }); }
        }
        GUI.color = Color.white;
        string top = mode == GameMode.Pvp ? $"FRAGS {ps.kills}/{FragLimit}" : mode == GameMode.Team ? $"KILLS {ps.kills}" : $"KILLS {ps.kills}   ENEMIES LEFT {enemies.Count(e => !e.dead)}";
        if (ps.alive && (ps.stealth || (ps.cloak && ps.cls != 8)) && mode != GameMode.Coop) { GUI.color = Color.cyan; GUI.Label(new Rect(0, Screen.height * .58f, Screen.width, 30 * sc), "HIDDEN - you appear when you move or fire", new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(18 * sc), alignment = TextAnchor.MiddleCenter }); GUI.color = Color.white; }
        if (mode == GameMode.Team) DrawTeamHud(ps, sc);
        GUI.Label(new Rect(20, 10, 600, 40), top, small);
        DrawAutomap(sc); DrawBossBar(sc);
        string lvl = (outdoor ? "" : $"LEVEL {level + 1}/{QuakerLevels.Count}  ") + QuakerLevels.Names[level] + (mode == GameMode.Coop ? $"  [{difficulty}]" : "");
        GUI.Label(new Rect(Screen.width - 760, 10, 740, 40), lvl, new GUIStyle(small) { alignment = TextAnchor.UpperRight, fontSize = 22 });
        string info = role == NetRole.Host ? hostInfo : role == NetRole.Client ? "Connected  |  " + players.Count + " players" : "Solo";
        if (QuakerTouch.TouchOnly) GUI.Label(new Rect(20, 46, 600, 30), info, GUI.skin.label);
        else if (mode == GameMode.Team) GUI.Label(new Rect(20, 46, 300, 60), "Team Battle\n[C] class  [Tab] scores  [Esc] menu", GUI.skin.label);      // short, so it stays clear of the team scores
        else GUI.Label(new Rect(20, 46, 900, 30), info + "   [1-9, 0 / wheel] weapons   [M] map   [Tab] scoreboard   [Esc] menu", GUI.skin.label);

        // name tags
        var c = cam ? cam.GetComponent<Camera>() : null;
        if (c != null)
            foreach (var p in players.Values)
            {
                if (p.id == localId || !p.alive || p.ghost) continue;
                if (mode == GameMode.Team && p.team != ps.team) continue;                 // only your own team gets name tags
                Vector3 sp = c.WorldToScreenPoint(p.pos + Vector3.up * 1.5f);
                if (sp.z > 0) { if (mode == GameMode.Team) GUI.color = TeamColor(p.team); GUI.Label(new Rect(sp.x - 80, Screen.height - sp.y - 12, 160, 24), p.name, tag); GUI.color = Color.white; }
            }

        if (phase == Phase.Over)
        {
            string head = mode == GameMode.Team ? (winnerId >= 100 ? TeamNames[winnerId - 100] + " TEAM WINS!" : "DRAW") : mode == GameMode.Pvp ? (players.TryGetValue(winnerId, out var w) ? w.name + " WINS!" : "ROUND OVER") : (CampaignComplete ? "CAMPAIGN COMPLETE!\nAll 12 levels cleared" : $"LEVEL {level + 1} CLEARED");
            GUI.Label(new Rect(0, 0, Screen.width, Screen.height), head + "\nNext level in " +Mathf.CeilToInt(Mathf.Max(0, phaseEnd - Time.time)), big);
        }
        else if (!ps.alive)
        {
            int left = role == NetRole.Client ? ps.respawnIn : Mathf.CeilToInt(Mathf.Max(0, ps.respawnAt - Time.time));
            GUI.color = Color.red;
            GUI.Label(new Rect(0, 0, Screen.width, Screen.height), "YOU DIED\nRespawning in " + left, big);
            GUI.color = Color.white;
        }

        if (Input.GetKey(KeyCode.Tab) || QuakerPad.Held(PadAct.Scoreboard)) { if (mode == GameMode.Team) DrawTeamScoreboard(); else DrawScoreboard(); }

        if (!bot && QuakerCursor.lockState != CursorLockMode.Locked) { if (classMenu) DrawClassMenu(); else DrawMenu(); }
    }

    // Dedicated server: a plain status window, no player of its own.
    void DrawServerPanel()
    {
        QuakerCursor.lockState = CursorLockMode.None; Cursor.visible = true;
        if (menuBtn == null) menuBtn = new GUIStyle(GUI.skin.button) { fontSize = 22 };
        GUI.color = new Color(0, 0, 0, .85f); GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture); GUI.color = Color.white;
        float w = Mathf.Min(640, Screen.width - 20);
        GUILayout.BeginArea(new Rect((Screen.width - w) / 2, 10, w, Screen.height - 20));
        GUILayout.Label("QUAKER 3D  DEDICATED SERVER", center);
        GUILayout.Label(hostInfo);
        GUILayout.Label($"{ModeName(mode)}  |  level {level + 1}/{QuakerLevels.Count}  {QuakerLevels.Names[level]}  |  {HumanPlayers}/{MaxPlayersNow} players" + (RealPlayers > HumanPlayers ? $" (+{RealPlayers - HumanPlayers} bots)" : "") + (mode == GameMode.Team ? $"  |  RED {teamScore[0]} : {teamScore[1]} BLUE" : ""));
        GUILayout.Space(6);
        foreach (var p in players.Values.Where(q => !q.ghost).OrderByDescending(q => q.kills))
            GUILayout.Label($"   {p.name}   kills {p.kills}   deaths {p.deaths}   {(p.alive ? p.health + " hp" : "dead")}");
        if (HumanPlayers == 0) GUILayout.Label("   Waiting for players to join...");
        GUILayout.Space(10);
        if (GUILayout.Button("Stop Server", menuBtn, GUILayout.Height(40))) Application.Quit();
        GUILayout.EndArea();
    }

    void DrawScoreboard()
    {
        var list = players.Values.Where(p => !p.ghost).OrderByDescending(p => p.kills).ThenBy(p => p.deaths).ToList();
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

