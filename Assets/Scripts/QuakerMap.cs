using UnityEngine;

// The automap: M cycles off / mini map / full map. Only the parts of the level you have walked near are shown.
public partial class QuakerGame
{
    int mapMode = 1;                                   // 0 off, 1 mini map in the corner, 2 full map
    const int MapPad = 12;                             // transparent border so the mini map can scroll past the edges
    Texture2D[] mapTex = new Texture2D[2]; bool[][,] mapSeen = new bool[2][,]; bool[] mapDirty = new bool[2];
    Texture2D arrowTex, dotTex;

    void BuildAutomap()
    {
        int h = map.Length, w = map[0].Length;
        for (int f = 0; f < 2; f++)
        {
            if (mapTex[f] != null) Destroy(mapTex[f]);
            mapTex[f] = null; mapSeen[f] = null;
            if (f == 1 && map2 == null) continue;
            mapTex[f] = new Texture2D(w + MapPad * 2, h + MapPad * 2, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            mapSeen[f] = new bool[w, h]; mapDirty[f] = true;
            if (mapAll || outdoor) for (int z = 0; z < h; z++) for (int x = 0; x < w; x++) mapSeen[f][x, z] = true;
        }
        if (arrowTex == null)
        {
            arrowTex = new Texture2D(32, 32, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            var px = new Color[32 * 32];
            for (int y = 0; y < 32; y++)
                for (int x = 0; x < 32; x++)
                {
                    float fy = y / 31f, half = (1f - fy) * .5f;                              // wide at the bottom, a point at the top
                    bool tri = Mathf.Abs(x / 31f - .5f) < half * (y > 12 ? 1f : 1f) && y > 2;
                    bool notch = y < 11 && Mathf.Abs(x / 31f - .5f) < (11 - y) / 31f * .9f;
                    px[y * 32 + x] = tri && !notch ? Color.white : Color.clear;
                }
            arrowTex.SetPixels(px); arrowTex.Apply();
            dotTex = new Texture2D(16, 16, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            var dp = new Color[256];
            for (int y = 0; y < 16; y++) for (int x = 0; x < 16; x++) { float d = Vector2.Distance(new Vector2(x + .5f, y + .5f), new Vector2(8, 8)); dp[y * 16 + x] = new Color(1, 1, 1, Mathf.Clamp01(8f - d)); }
            dotTex.SetPixels(dp); dotTex.Apply();
        }
    }

    int PlayerFloor(Vector3 p) => map2 != null && p.y > UY * .5f ? 1 : 0;

    // uncover the cells around the player; repaint the texture when something new appears
    void UpdateAutomap(PlayerState ps)
    {
        if (map == null || mapSeen[0] == null) return;
        int f = PlayerFloor(ps.pos); var seen = mapSeen[f]; if (seen == null) return;
        int w = map[0].Length, h = map.Length, cx = Mathf.FloorToInt(ps.pos.x / Cell), cz = Mathf.FloorToInt(ps.pos.z / Cell);
        for (int dz = -5; dz <= 5; dz++)
            for (int dx = -5; dx <= 5; dx++)
            {
                int x = cx + dx, z = cz + dz;
                if (x < 0 || z < 0 || x >= w || z >= h || dx * dx + dz * dz > 27 || seen[x, z]) continue;
                seen[x, z] = true; mapDirty[f] = true;
            }
        if (!mapDirty[f]) return;
        mapDirty[f] = false;
        var rows = f == 0 ? map : map2; var tex = mapTex[f];
        var cols = new Color32[tex.width * tex.height];
        Color32 wall = new Color32(150, 110, 70, 255), floor = new Color32(52, 46, 44, 235), stair = new Color32(255, 170, 40, 255), hole = new Color32(0, 0, 0, 255);
        for (int z = 0; z < h; z++)
            for (int x = 0; x < w; x++)
            {
                if (!seen[x, z]) continue;
                char c = rows[z][x]; Color32 col = c == '#' ? wall : c == '=' ? stair : c == 'w' ? hole : floor;
                if (c == '#')
                {   // only walls that touch something open are drawn, so solid rock stays invisible
                    bool edge = false;
                    for (int k = 0; k < 4 && !edge; k++) { int nx = x + (k == 0 ? 1 : k == 1 ? -1 : 0), nz = z + (k == 2 ? 1 : k == 3 ? -1 : 0); if (nx >= 0 && nz >= 0 && nx < w && nz < h && rows[nz][nx] != '#') edge = true; }
                    if (!edge) continue;
                }
                cols[(z + MapPad) * tex.width + x + MapPad] = col;
            }
        tex.SetPixels32(cols); tex.Apply();
    }

    void DrawAutomap(float sc)
    {
        if (mapMode == 0 || map == null || !players.TryGetValue(localId, out var ps)) return;
        int f = PlayerFloor(ps.pos); var tex = mapTex[f]; if (tex == null) return;
        float fx = ps.pos.x / Cell, fz = ps.pos.z / Cell;
        Rect box; Rect uv; float cell;
        if (mapMode == 1)
        {
            float size = 210 * sc; box = new Rect(Screen.width - size - 20 * sc, 60 * sc, size, size);
            const float view = 21f; cell = size / view;
            uv = new Rect((fx + MapPad - view / 2f) / tex.width, (fz + MapPad - view / 2f) / tex.height, view / tex.width, view / tex.height);
        }
        else
        {
            float size = Mathf.Min(Screen.height * .8f, Screen.width * .8f); box = new Rect((Screen.width - size) / 2f, (Screen.height - size) / 2f, size, size);
            float span = Mathf.Max(map[0].Length, map.Length); cell = size / span;
            // centre the level inside the square
            float uw = span / tex.width, uh = span / tex.height;
            uv = new Rect((MapPad - (span - map[0].Length) / 2f) / tex.width, (MapPad - (span - map.Length) / 2f) / tex.height, uw, uh);
        }
        GUI.color = new Color(0, 0, 0, mapMode == 2 ? .72f : .55f); GUI.DrawTexture(box, Texture2D.whiteTexture);
        GUI.color = Color.white; GUI.DrawTextureWithTexCoords(box, tex, uv);
        GUI.color = new Color(1, 1, 1, .5f);
        GUI.DrawTexture(new Rect(box.x, box.y, box.width, 2), Texture2D.whiteTexture); GUI.DrawTexture(new Rect(box.x, box.yMax - 2, box.width, 2), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(box.x, box.y, 2, box.height), Texture2D.whiteTexture); GUI.DrawTexture(new Rect(box.xMax - 2, box.y, 2, box.height), Texture2D.whiteTexture);

        // maps a position in the world to a screen position inside the box
        Vector2 ToScreen(Vector3 wp)
        {
            float u = (wp.x / Cell + MapPad) / tex.width, v = (wp.z / Cell + MapPad) / tex.height;
            return new Vector2(box.x + (u - uv.x) / uv.width * box.width, box.yMax - (v - uv.y) / uv.height * box.height);
        }
        foreach (var o in players.Values)
        {
            if (!o.alive || o.id == localId || PlayerFloor(o.pos) != f) continue;
            var s = ToScreen(o.pos); if (!box.Contains(s)) continue;
            if (mode == GameMode.Pvp && o.Unseen) continue;
            if (mode == GameMode.Team)       // team colours: a white ring round your own side, a black ring round the other side (cloaked enemies stay hidden)
            {
                bool foe = o.team != ps.team; if (foe && o.Unseen) continue;
                GUI.color = foe ? Color.black : Color.white; GUI.DrawTexture(new Rect(s.x - 7 * sc, s.y - 7 * sc, 14 * sc, 14 * sc), dotTex);
                GUI.color = TeamColor(o.team); GUI.DrawTexture(new Rect(s.x - 5 * sc, s.y - 5 * sc, 10 * sc, 10 * sc), dotTex);
                continue;
            }
            GUI.color = AvatarColor(o.id); GUI.DrawTexture(new Rect(s.x - 5 * sc, s.y - 5 * sc, 10 * sc, 10 * sc), dotTex);
        }
        GUI.color = new Color(1f, .08f, .05f, 1f);                                   // living enemies on this floor: red dots
        foreach (var e in enemies)
        {
            if (e == null || e.dead || !e.gameObject.activeInHierarchy || PlayerFloor(e.transform.position) != f) continue;
            var s = ToScreen(e.transform.position); if (!box.Contains(s)) continue;
            float d = (e.boss ? 14f : 8f) * sc; GUI.DrawTexture(new Rect(s.x - d / 2, s.y - d / 2, d, d), dotTex);
        }
        { // you
            var s = ToScreen(ps.pos); float a = Mathf.Max(14f * sc, cell * 1.3f);
            var m = GUI.matrix; GUIUtility.RotateAroundPivot(ps.yaw, s);
            GUI.color = new Color(.4f, 1f, .5f, 1f); GUI.DrawTexture(new Rect(s.x - a / 2, s.y - a / 2, a, a), arrowTex);
            GUI.matrix = m;
        }
        GUI.color = Color.white;
        var st = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(13 * sc), fontStyle = FontStyle.Bold, alignment = TextAnchor.UpperLeft };
        st.normal.textColor = new Color(1f, .85f, .5f);
        string title = map2 != null ? (f == 1 ? "UPPER FLOOR" : "GROUND FLOOR") : "LEVEL MAP";
        GUI.Label(new Rect(box.x + 8 * sc, box.y + 4 * sc, box.width, 24 * sc), title + (mapMode == 2 ? "   [M] close" : ""), st);
    }
}
