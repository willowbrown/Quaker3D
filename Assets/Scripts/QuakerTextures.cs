using System.Collections.Generic;
using UnityEngine;

// Dark, muddy, low-resolution dungeon look: chunky pixel textures drawn in code (original art, no image files),
// dim ambient light and flickering torches.
public struct LevelTheme
{
    public Color wall, mortar, floor, ceil, light, ambient, fog;
    public static readonly LevelTheme[] All =
    {
        new LevelTheme { wall = new Color(.50f,.38f,.26f), mortar = new Color(.22f,.17f,.12f), floor = new Color(.36f,.30f,.24f), ceil = new Color(.24f,.19f,.15f), light = new Color(1f,.62f,.28f), ambient = new Color(.17f,.13f,.10f), fog = new Color(.07f,.05f,.035f) },   // brown stone
        new LevelTheme { wall = new Color(.40f,.40f,.43f), mortar = new Color(.17f,.17f,.19f), floor = new Color(.30f,.30f,.32f), ceil = new Color(.20f,.20f,.22f), light = new Color(.95f,.75f,.45f), ambient = new Color(.12f,.13f,.16f), fog = new Color(.04f,.045f,.06f) }, // grey slate
        new LevelTheme { wall = new Color(.38f,.40f,.24f), mortar = new Color(.15f,.16f,.09f), floor = new Color(.28f,.29f,.20f), ceil = new Color(.18f,.20f,.12f), light = new Color(1f,.75f,.35f),  ambient = new Color(.11f,.13f,.08f), fog = new Color(.04f,.05f,.03f) },   // mossy olive
        new LevelTheme { wall = new Color(.50f,.28f,.20f), mortar = new Color(.20f,.10f,.08f), floor = new Color(.34f,.24f,.20f), ceil = new Color(.22f,.13f,.10f), light = new Color(1f,.45f,.20f),  ambient = new Color(.17f,.09f,.07f), fog = new Color(.07f,.03f,.02f) },   // rust red
        new LevelTheme { wall = new Color(.30f,.34f,.45f), mortar = new Color(.12f,.14f,.20f), floor = new Color(.24f,.27f,.34f), ceil = new Color(.15f,.17f,.24f), light = new Color(.55f,.70f,1f),   ambient = new Color(.09f,.11f,.17f), fog = new Color(.03f,.04f,.07f) },   // cold blue
        new LevelTheme { wall = new Color(.55f,.45f,.30f), mortar = new Color(.25f,.20f,.12f), floor = new Color(.40f,.34f,.24f), ceil = new Color(.28f,.22f,.15f), light = new Color(1f,.70f,.30f),  ambient = new Color(.19f,.15f,.11f), fog = new Color(.08f,.06f,.04f) },   // dusty tan
        // levels 13-24 get their own six moods
        new LevelTheme { wall = new Color(.42f,.34f,.48f), mortar = new Color(.16f,.12f,.2f),  floor = new Color(.30f,.25f,.35f), ceil = new Color(.19f,.15f,.24f), light = new Color(.78f,.5f,1f),   ambient = new Color(.13f,.09f,.18f), fog = new Color(.05f,.03f,.08f) },   // violet crypt
        new LevelTheme { wall = new Color(.62f,.60f,.52f), mortar = new Color(.25f,.24f,.2f),  floor = new Color(.45f,.43f,.37f), ceil = new Color(.3f,.28f,.24f),   light = new Color(1f,.9f,.6f),    ambient = new Color(.19f,.18f,.15f), fog = new Color(.08f,.075f,.06f) },  // bone white
        new LevelTheme { wall = new Color(.22f,.42f,.34f), mortar = new Color(.08f,.17f,.13f), floor = new Color(.18f,.32f,.27f), ceil = new Color(.12f,.22f,.18f), light = new Color(.45f,1f,.7f),    ambient = new Color(.07f,.15f,.11f), fog = new Color(.02f,.06f,.045f) },  // drowned green
        new LevelTheme { wall = new Color(.2f,.2f,.23f),   mortar = new Color(.07f,.07f,.09f), floor = new Color(.14f,.14f,.17f), ceil = new Color(.09f,.09f,.11f), light = new Color(1f,.35f,.2f),    ambient = new Color(.08f,.07f,.09f), fog = new Color(.02f,.02f,.03f) },   // black obsidian
        new LevelTheme { wall = new Color(.55f,.14f,.16f), mortar = new Color(.2f,.05f,.06f),  floor = new Color(.34f,.12f,.13f), ceil = new Color(.22f,.07f,.08f), light = new Color(1f,.3f,.25f),    ambient = new Color(.2f,.06f,.07f),  fog = new Color(.08f,.015f,.02f) },  // blood red
        new LevelTheme { wall = new Color(.2f,.45f,.5f),   mortar = new Color(.07f,.17f,.2f),  floor = new Color(.16f,.33f,.37f), ceil = new Color(.1f,.22f,.25f),  light = new Color(.4f,.95f,1f),    ambient = new Color(.07f,.15f,.18f), fog = new Color(.02f,.05f,.065f) },  // glacial teal
    };
}

public static class QuakerTextures
{
    // Tileable fractal value noise in 0..1.
    static float[] Noise(int n, int seed)
    {
        var r = new System.Random(seed);
        var res = new float[n * n];
        int[] grids = { 4, 8, 16 }; float[] amp = { .5f, .3f, .2f };
        for (int o = 0; o < grids.Length; o++)
        {
            int g = grids[o]; var a = new float[g * g];
            for (int i = 0; i < a.Length; i++) a[i] = (float)r.NextDouble();
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float fx = (float)x / n * g, fy = (float)y / n * g;
                    int x0 = (int)fx, y0 = (int)fy; float tx = fx - x0, ty = fy - y0;
                    tx = tx * tx * (3 - 2 * tx); ty = ty * ty * (3 - 2 * ty);
                    int x1 = (x0 + 1) % g, y1 = (y0 + 1) % g;
                    float v = Mathf.Lerp(Mathf.Lerp(a[y0 * g + x0], a[y0 * g + x1], tx), Mathf.Lerp(a[y1 * g + x0], a[y1 * g + x1], tx), ty);
                    res[y * n + x] += v * amp[o];
                }
        }
        return res;
    }

    static Texture2D Finish(Color[] px, int n)
    {
        var t = new Texture2D(n, n, TextureFormat.RGBA32, true) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat, anisoLevel = 1 };
        t.SetPixels(px); t.Apply(true); return t;
    }

    // Rows of blocks with mortar lines, bevelled edges, per-block colour and muddy mottling.
    // fixedW > 0 gives equal-width slabs (floor flagstones), otherwise random block widths.
    public static Texture2D Blocks(int n, int seed, Color baseCol, Color mortar, int rows, int fixedW)
    {
        var r = new System.Random(seed);
        var nz = Noise(n, seed + 11); var px = new Color[n * n];
        int rh = n / rows;
        for (int row = 0; row < rows; row++)
        {
            var starts = new List<int>(); int pos = 0;
            while (pos < n)
            {
                starts.Add(pos);
                int w = fixedW > 0 ? fixedW : r.Next(n / 4, n / 2 + 1);
                pos += w;
            }
            int off = fixedW > 0 ? (row % 2) * fixedW / 2 : r.Next(n);
            var tint = new float[starts.Count]; for (int i = 0; i < tint.Length; i++) tint[i] = .78f + (float)r.NextDouble() * .4f;
            for (int ly = 0; ly < rh; ly++)
                for (int x = 0; x < n; x++)
                {
                    int sx = (x - off + n * 2) % n, bi = 0;
                    for (int i = 0; i < starts.Count; i++) if (starts[i] <= sx) bi = i;
                    int bx = sx - starts[bi]; int bw = (bi + 1 < starts.Count ? starts[bi + 1] : n) - starts[bi];
                    int y = row * rh + ly;
                    float m = nz[y * n + x];
                    float grain = 1f + ((float)r.NextDouble() - .5f) * .16f;
                    Color c;
                    if (ly >= rh - 2 || bx >= bw - 2) c = mortar * (.7f + m * .6f) * grain;           // mortar gap
                    else
                    {
                        float edge = (ly == 0 || bx == 0) ? 1.25f : (ly == rh - 3 || bx == bw - 3) ? .72f : 1f;   // bevel
                        c = baseCol * tint[bi] * (.62f + m * .85f) * edge * grain;
                    }
                    c.a = 1; px[y * n + x] = c;
                }
        }
        return Finish(px, n);
    }

    static Texture2D FinishSoft(Color[] px, int n)
    {
        var t = new Texture2D(n, n, TextureFormat.RGBA32, true) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Repeat, anisoLevel = 4 };
        t.SetPixels(px); t.Apply(true); return t;
    }

    // Brushed metal with scratches, dings and (optionally) rust. White base so the material colour tints it.
    public static Texture2D Metal(int seed, Color baseCol, float rust)
    {
        int n = 128; var r = new System.Random(seed); var nz = Noise(n, seed + 3); var nz2 = Noise(n, seed + 9); var px = new Color[n * n];
        var row = new float[n]; for (int y = 0; y < n; y++) row[y] = (float)r.NextDouble();
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float v = .72f + nz[y * n + x] * .25f + (row[y] - .5f) * .12f + ((float)r.NextDouble() - .5f) * .05f;
                var c = baseCol * v; c.a = 1;
                if (rust > 0 && nz2[y * n + x] > .62f - rust * .25f) c = Color.Lerp(c, new Color(.45f, .22f, .1f) * (.7f + nz[y * n + x]), Mathf.Clamp01((nz2[y * n + x] - .55f) * 4f * rust + .2f));
                px[y * n + x] = c;
            }
        for (int k = 0; k < 22; k++)                       // scratches
        {
            int x = r.Next(n), y = r.Next(n), len = r.Next(8, 30); float dx = (float)(r.NextDouble() * 2 - 1), dy = (float)(r.NextDouble() * .5f - .25f);
            for (int s = 0; s < len; s++)
            {
                int xx = ((int)(x + dx * s) % n + n) % n, yy = ((int)(y + dy * s) % n + n) % n;
                var c = px[yy * n + xx]; px[yy * n + xx] = new Color(Mathf.Min(1, c.r * 1.25f), Mathf.Min(1, c.g * 1.25f), Mathf.Min(1, c.b * 1.25f), 1);
            }
        }
        return FinishSoft(px, n);
    }

    // Leather: fine grain with stitched seams down the front and back.
    public static Texture2D Leather(int seed, Color baseCol)
    {
        int n = 128; var r = new System.Random(seed); var nz = Noise(n, seed + 4); var px = new Color[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float grain = (float)r.NextDouble();
                float v = .62f + nz[y * n + x] * .35f + (grain > .86f ? -.12f : 0) + (grain < .08f ? .08f : 0);
                var c = baseCol * v; c.a = 1;
                int dx = Mathf.Abs(x - n / 4), dx2 = Mathf.Abs(x - 3 * n / 4);
                if ((dx <= 1 || dx2 <= 1) && (y / 5) % 2 == 0) c = new Color(.9f, .8f, .55f);                 // stitches
                else if (dx == 3 || dx2 == 3) c *= .7f;                                                          // seam crease
                px[y * n + x] = c;
            }
        return FinishSoft(px, n);
    }

    // Woven ballistic cloth.
    public static Texture2D Weave(int seed, Color baseCol)
    {
        int n = 128; var r = new System.Random(seed); var nz = Noise(n, seed + 6); var px = new Color[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                bool over = ((x / 4) + (y / 4)) % 2 == 0;
                float thread = over ? (x % 4 == 0 || x % 4 == 3 ? .7f : 1f) : (y % 4 == 0 || y % 4 == 3 ? .7f : 1f);
                float v = (.55f + nz[y * n + x] * .3f) * thread * (over ? 1f : .86f) + ((float)r.NextDouble() - .5f) * .05f;
                var c = baseCol * v; c.a = 1; px[y * n + x] = c;
            }
        return FinishSoft(px, n);
    }
    // Wood grain for stocks and grips.
    public static Texture2D Wood(int seed, Color baseCol)
    {
        int n = 128; var r = new System.Random(seed); var nz = Noise(n, seed + 2); var nz2 = Noise(n, seed + 8); var px = new Color[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float ring = Mathf.Sin((x + nz[y * n + x] * 46f) * .42f) * .5f + .5f;
                float v = .5f + ring * .32f + nz2[y * n + x] * .22f + ((float)r.NextDouble() - .5f) * .05f;
                var c = baseCol * v; c.a = 1; px[y * n + x] = c;
            }
        return FinishSoft(px, n);
    }
    // Rough rock / plaster for ceilings: blotchy with a few dark cracks.
    public static Texture2D Rough(int n, int seed, Color baseCol)
    {
        var r = new System.Random(seed); var nz = Noise(n, seed + 5); var px = new Color[n * n];
        for (int i = 0; i < px.Length; i++)
        {
            float g = 1f + ((float)r.NextDouble() - .5f) * .2f;
            var c = baseCol * (.6f + nz[i] * .9f) * g; c.a = 1; px[i] = c;
        }
        for (int k = 0; k < 4; k++)
        {
            int x = r.Next(n), y = r.Next(n);
            for (int s = 0; s < n / 2; s++)
            {
                x = (x + r.Next(-1, 2) + n) % n; y = (y + r.Next(0, 2) + n) % n;
                var c = px[y * n + x]; px[y * n + x] = new Color(c.r * .35f, c.g * .35f, c.b * .35f, 1);
            }
        }
        return Finish(px, n);
    }
}

// Torches flicker like candlelight.
public class TorchFlicker : MonoBehaviour
{
    public Light lamp; public Transform flame; public float baseIntensity = 1.5f; float seed;
    public void Init(Light l, Transform f, float b) { lamp = l; flame = f; baseIntensity = b; }
    void Start() { seed = Random.value * 100f; }
    void Update()
    {
        float f = .78f + .45f * Mathf.PerlinNoise(Time.time * 9f, seed) + .1f * Mathf.PerlinNoise(Time.time * 23f, seed + 7);
        if (Mathf.PerlinNoise(Time.time * .6f, seed + 31f) > .84f) f *= .2f + .5f * Mathf.PerlinNoise(Time.time * 30f, seed);      // now and then a torch gutters almost out
        if (lamp) lamp.intensity = baseIntensity * f;
        if (flame && flame.name != "fire") flame.localScale = new Vector3(.2f, .38f * (.8f + .4f * f), .2f);
    }
}
