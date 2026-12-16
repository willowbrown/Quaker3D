using UnityEngine;

// HUD graphics drawn in code: an icon for the current weapon's ammo, and the player's face (helmet in your colour)
// that gets more battered as health drops.
public partial class QuakerGame
{
    Texture2D[] ammoIcons, faces, armorIcons; Texture2D snakeHud; static Texture2D snakeBox;

    const int IconN = 64;
    static void Box(Color[] px, int x0, int y0, int x1, int y1, Color c)
    {
        for (int y = Mathf.Max(0, y0); y <= Mathf.Min(IconN - 1, y1); y++)
            for (int x = Mathf.Max(0, x0); x <= Mathf.Min(IconN - 1, x1); x++) px[y * IconN + x] = c;
    }
    static void Disc(Color[] px, float cx, float cy, float r, Color c, float minY = -1, float maxY = 999)
    {
        for (int y = 0; y < IconN; y++)
            for (int x = 0; x < IconN; x++)
            {
                if (y < minY || y > maxY) continue;
                float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
                if (d <= r) px[y * IconN + x] = c;
            }
    }
    static void Tri(Color[] px, int cx, int yBase, int yTop, int halfBase, Color c)
    {
        for (int y = yBase; y <= yTop; y++)
        {
            float t = (y - yBase) / (float)Mathf.Max(1, yTop - yBase);
            int hw = Mathf.RoundToInt(halfBase * (1 - t));
            Box(px, cx - hw, y, cx + hw, y, c);
        }
    }
    static Texture2D Finish(Color[] px)
    {
        var t = new Texture2D(IconN, IconN, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        t.SetPixels(px); t.Apply(); return t;
    }
    static Color[] Blank() { var px = new Color[IconN * IconN]; for (int i = 0; i < px.Length; i++) px[i] = Color.clear; return px; }

    static Texture2D MakeAmmoIcon(int w)
    {
        var px = Blank();
        Color brass = new Color(.85f, .65f, .2f), copper = new Color(.8f, .45f, .25f), steel = new Color(.7f, .72f, .78f);
        switch (w)
        {
            case 0:   // pistol round
                Box(px, 25, 8, 39, 36, brass); Box(px, 23, 8, 41, 12, new Color(.65f, .5f, .15f));
                Disc(px, 32, 36, 7, copper, 36); Box(px, 25, 36, 39, 40, copper);
                break;
            case 1:   // shotgun shell
                Box(px, 22, 8, 42, 20, brass); Box(px, 20, 8, 44, 11, new Color(.65f, .5f, .15f));
                Box(px, 22, 21, 42, 52, new Color(.8f, .12f, .1f)); Box(px, 22, 50, 42, 53, new Color(.55f, .08f, .06f));
                break;
            case 2:   // three machine gun rounds
                foreach (int ox in new[] { 14, 28, 42 })
                {
                    Box(px, ox, 8, ox + 8, 34, brass); Box(px, ox - 1, 8, ox + 9, 11, new Color(.65f, .5f, .15f));
                    Disc(px, ox + 4, 34, 4.5f, copper, 34); Box(px, ox, 34, ox + 8, 38, copper);
                }
                break;
            case 3:   // rocket
                Box(px, 26, 14, 38, 42, new Color(.45f, .5f, .4f)); Tri(px, 32, 42, 58, 6, new Color(.85f, .15f, .1f));
                Tri(px, 18, 8, 26, 8, new Color(.8f, .15f, .1f)); Tri(px, 46, 8, 26, 8, new Color(.8f, .15f, .1f));
                Box(px, 28, 6, 36, 14, new Color(1f, .6f, .1f));
                break;
            case 4:   // plasma cell
                Disc(px, 32, 32, 22, new Color(.1f, .5f, .7f, .35f));
                Box(px, 22, 12, 42, 52, new Color(.15f, .25f, .4f)); Box(px, 25, 16, 39, 48, new Color(.2f, .9f, 1f));
                Box(px, 27, 52, 37, 56, steel);
                break;
            case 5:   // rail slug
                Box(px, 29, 6, 35, 56, new Color(.75f, 1f, 1f)); Tri(px, 32, 56, 62, 3, new Color(.75f, 1f, 1f));
                Box(px, 24, 20, 40, 24, new Color(.2f, .9f, 1f)); Box(px, 24, 34, 40, 38, new Color(.2f, .9f, 1f)); Box(px, 24, 46, 40, 49, new Color(.2f, .9f, 1f));
                break;
            case 6:   // fuel canister with a flame
                Box(px, 20, 6, 44, 34, new Color(.75f, .12f, .1f)); Box(px, 20, 28, 44, 31, new Color(.4f, .06f, .05f)); Box(px, 28, 34, 36, 40, steel);
                Tri(px, 32, 40, 60, 11, new Color(1f, .5f, .1f)); Tri(px, 32, 41, 50, 6, new Color(1f, .9f, .4f));
                break;
            case 8:   // belt of minigun rounds
                foreach (int oy in new[] { 8, 24, 40 }) { Box(px, 10, oy, 54, oy + 12, brass); Box(px, 40, oy, 54, oy + 12, copper); Disc(px, 54, oy + 6, 6, copper, 54); Box(px, 6, oy + 1, 10, oy + 11, new Color(.6f, .6f, .65f)); }
                break;
            case 9:   // lightning bolt
                Disc(px, 32, 32, 26, new Color(.15f, .3f, .6f, .45f));
                var zz = new[] { new Vector2(40, 58), new Vector2(26, 36), new Vector2(38, 32), new Vector2(22, 6) };
                for (int s = 0; s < 3; s++) for (int t = 0; t <= 14; t++) { var q = Vector2.Lerp(zz[s], zz[s + 1], t / 14f); Disc(px, q.x, q.y, 4.2f, new Color(.55f, .75f, 1f)); Disc(px, q.x, q.y, 2f, Color.white); }
                break;
            case 7:   // chainsaw: a loop of chain with teeth
                Disc(px, 32, 32, 26, new Color(.55f, .56f, .6f)); Disc(px, 32, 32, 19, Color.clear);
                for (int i = 0; i < 12; i++) { float a = i * Mathf.PI / 6f; Disc(px, 32 + Mathf.Cos(a) * 24f, 32 + Mathf.Sin(a) * 24f, 3.4f, new Color(.95f, .55f, .12f)); }
                Disc(px, 32, 32, 6, new Color(.95f, .55f, .12f));
                break;
            case 99:  // (unused) rail slug
                Box(px, 29, 6, 35, 56, new Color(.75f, 1f, 1f)); Tri(px, 32, 56, 62, 3, new Color(.75f, 1f, 1f));
                Box(px, 24, 20, 40, 24, new Color(.2f, .9f, 1f)); Box(px, 24, 34, 40, 38, new Color(.2f, .9f, 1f)); Box(px, 24, 46, 40, 49, new Color(.2f, .9f, 1f));
                break;
        }
        return Finish(px);
    }

    static Texture2D MakeArmorIcon(int tier)
    {
        var px = Blank();
        Color c = Armors.All[tier].color, d = c * .55f; d.a = 1; Color l = Color.Lerp(c, Color.white, .4f);
        int sh = 3 + tier;                                                    // shoulder pads grow with the tier
        Box(px, 18, 8, 46, 44, c);
        Box(px, 18 - sh, 34, 22, 50 + tier / 2, d); Box(px, 42, 34, 46 + sh, 50 + tier / 2, d);
        Box(px, 25, 44, 39, 58, Color.clear);                                 // neckline
        Box(px, 18, 8, 46, 13, d);                                            // belt
        if (tier >= 1) Box(px, 24, 18, 40, 38, l);
        if (tier >= 2) { Box(px, 18, 14, 22, 30, d); Box(px, 42, 14, 46, 30, d); }
        if (tier >= 3) Disc(px, 32, 52, 7, l, 48);                            // helmet crest
        if (tier >= 4) Disc(px, 32, 28, 5, Color.white);
        if (tier >= 5) { Tri(px, 14, 50, 62, 4, l); Tri(px, 50, 50, 62, 4, l); }
        return Finish(px);
    }

    // The classic medical symbol: a snake coiled round a staff, inside a ring. square = opaque background (for the box decals).
    static Texture2D MakeSnakeIcon(Color bg, Color ring, Color snake, Color staff, bool square)
    {
        var px = Blank();
        if (square) for (int i = 0; i < px.Length; i++) px[i] = bg;
        for (int y = 0; y < IconN; y++)
            for (int x = 0; x < IconN; x++)
            {
                float d = Mathf.Sqrt((x - 31.5f) * (x - 31.5f) + (y - 31.5f) * (y - 31.5f));
                if (d >= 27f && d <= 30.5f) px[y * IconN + x] = ring;
            }
        Box(px, 30, 6, 33, 55, staff); Disc(px, 31.5f, 56, 3.4f, staff);                           // staff and knob
        Color dark = snake * .45f; dark.a = 1;
        for (int pass = 0; pass < 2; pass++)                                                       // outline first, then the body
            for (float t = 0; t <= 1f; t += .004f)
            {
                float y = 11 + 38 * t, x = 31.5f + 12.5f * Mathf.Sin(t * Mathf.PI * 3f + .5f) * (1f - .2f * t);
                float r = 1.7f + 2.1f * t + (pass == 0 ? 1.1f : 0);
                Disc(px, x, y, r, pass == 0 ? dark : snake);
            }
        float hx = 31.5f + 12.5f * Mathf.Sin(Mathf.PI * 3f + .5f) * .8f;
        Disc(px, hx + 1, 51.5f, 5.4f, dark); Disc(px, hx + 1, 51.5f, 4.4f, snake);                 // head
        Disc(px, hx + 2.5f, 53, 1.2f, Color.black);                                                // eye
        Box(px, Mathf.RoundToInt(hx + 5), 50, Mathf.RoundToInt(hx + 8), 50, new Color(.9f, .1f, .1f));   // tongue
        return Finish(px);
    }

    // state: 0 healthy, 1 hurt, 2 badly hurt, 3 dead
    static Texture2D MakeFace(Color helmet, int state)
    {
        var px = Blank();
        Color skin = new Color(.9f, .72f, .58f), dark = new Color(.08f, .08f, .1f), blood = new Color(.75f, .05f, .05f);
        Box(px, 0, 0, 63, 63, new Color(.1f, .1f, .12f, .85f));
        Box(px, 0, 0, 63, 1, helmet); Box(px, 0, 62, 63, 63, helmet); Box(px, 0, 0, 1, 63, helmet); Box(px, 62, 0, 63, 63, helmet);
        Disc(px, 32, 24, 17, skin, 0, 29);                              // face
        Box(px, 18, 6, 46, 18, skin);
        Disc(px, 32, 33, 25, helmet * .85f, 30);                         // helmet dome
        Box(px, 8, 28, 56, 33, helmet * .65f);                           // helmet rim
        Box(px, 14, 24, 50, 32, new Color(.05f, .12f, .15f));            // visor
        Box(px, 16, 28, 48, 30, new Color(.3f, .9f, 1f));
        Box(px, 25, 12, 39, 13, dark);                                   // mouth
        if (state >= 1) { Box(px, 18, 36, 21, 52, blood); Box(px, 40, 8, 52, 9, blood); Box(px, 22, 14, 24, 24, blood); }
        if (state >= 2) { Box(px, 36, 30, 40, 55, blood); Disc(px, 30, 20, 6, new Color(.5f, .1f, .12f), 0, 28); Box(px, 25, 10, 39, 11, dark); Box(px, 28, 10, 36, 12, blood); }
        if (state >= 3)
        {
            for (int i = 0; i < IconN * IconN; i++) { Color c = px[i]; float g = (c.r + c.g + c.b) / 3f * .6f; px[i] = new Color(g, g * .85f, g * .85f, c.a); }
            for (int i = 0; i < 9; i++) { Box(px, 16 + i, 28 + i / 1, 17 + i, 28 + i, blood); }
            Box(px, 22, 12, 42, 13, dark);
        }
        return Finish(px);
    }

    void EnsureHudArt()
    {
        if (ammoIcons != null) return;
        ammoIcons = new Texture2D[Weapons.Count];
        for (int i = 0; i < Weapons.Count; i++) ammoIcons[i] = MakeAmmoIcon(i);
        snakeHud = MakeSnakeIcon(Color.clear, new Color(.25f, .9f, .35f), new Color(.25f, .9f, .35f), Color.white, false);
        armorIcons = new Texture2D[Armors.Count];
        for (int i = 0; i < Armors.Count; i++) armorIcons[i] = MakeArmorIcon(i);
        faces = new Texture2D[4];
        for (int i = 0; i < 4; i++) faces[i] = MakeFace(AvatarColor(localId), i);
    }
}
