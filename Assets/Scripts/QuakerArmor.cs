using System.Collections.Generic;
using UnityEngine;

public class ArmorDef
{
    public string name; public int points; public float absorb; public Color color;
}

// Six armors, each better than the last: more armor points and a bigger share of every hit soaked up.
// Armor absorbs damage before your health does; when it runs out it is gone.
public static class Armors
{
    public const int Count = 6;
    public static readonly ArmorDef[] All =
    {
        new ArmorDef { name = "Leather Vest",  points = 50,  absorb = .33f, color = new Color(.55f, .35f, .18f) },
        new ArmorDef { name = "Kevlar Vest",   points = 75,  absorb = .45f, color = new Color(.3f, .32f, .38f) },
        new ArmorDef { name = "Combat Armor",  points = 100, absorb = .55f, color = new Color(.3f, .45f, .22f) },
        new ArmorDef { name = "Plate Armor",   points = 150, absorb = .65f, color = new Color(.75f, .78f, .85f) },
        new ArmorDef { name = "Power Armor",   points = 200, absorb = .75f, color = new Color(1f, .55f, .1f) },
        new ArmorDef { name = "Titan Armor",   points = 300, absorb = .85f, color = new Color(.2f, .9f, 1f) },
    };
}

// Armor models for the pickups lying in the levels: sculpted, curved plates with rivets, straps and a stand,
// textured with procedural metal / leather / weave. Each tier has its own materials and gets more elaborate.
public static class ArmorModels
{
    static GameObject P(PrimitiveType t, Transform parent, Vector3 pos, Vector3 scale, Material m, Vector3 euler = default)
    {
        var g = GameObject.CreatePrimitive(t);
        Object.DestroyImmediate(g.GetComponent<Collider>());
        g.transform.SetParent(parent, false);
        g.transform.localPosition = pos; g.transform.localScale = scale; g.transform.localEulerAngles = euler;
        g.GetComponent<Renderer>().sharedMaterial = m;
        return g;
    }
    static GameObject M(Mesh mesh, Material m, Transform parent, Vector3 pos, Vector3 euler = default, Vector3? scale = null)
    {
        var g = new GameObject("part"); g.transform.SetParent(parent, false);
        g.AddComponent<MeshFilter>().sharedMesh = mesh; g.AddComponent<MeshRenderer>().sharedMaterial = m;
        g.transform.localPosition = pos; g.transform.localEulerAngles = euler; g.transform.localScale = scale ?? Vector3.one;
        return g;
    }

    // A curved shell swept round a vertical axis: elliptical rings from y0 to y1 over the angle range a0..a1
    // (front of the body is angle pi/2). ridge raises a centre line on the front. Double-sided so it has thickness.
    static Mesh Sweep(System.Func<float, Vector2> radii, float y0, float y1, int rings, int seg, float a0, float a1, float ridge, float uTile = 1f, float vTile = 1f)
    {
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var tr = new List<int>();
        for (int r = 0; r <= rings; r++)
        {
            float t = r / (float)rings, y = Mathf.Lerp(y0, y1, t); var rad = radii(t);
            for (int s = 0; s <= seg; s++)
            {
                float u = s / (float)seg, a = Mathf.Lerp(a0, a1, u);
                float k = 1f + ridge * Mathf.Pow(Mathf.Max(0, Mathf.Sin(a)), 10f);
                v.Add(new Vector3(Mathf.Cos(a) * rad.x, y, Mathf.Sin(a) * rad.y * k)); uv.Add(new Vector2(u * uTile, t * vTile));
            }
        }
        for (int r = 0; r < rings; r++)
            for (int s = 0; s < seg; s++)
            {
                int i0 = r * (seg + 1) + s, i1 = i0 + 1, i2 = i0 + seg + 1, i3 = i2 + 1;
                tr.Add(i0); tr.Add(i2); tr.Add(i1); tr.Add(i1); tr.Add(i2); tr.Add(i3);
            }
        int n = v.Count;                                           // inner skin, facing inwards
        for (int i = 0; i < n; i++) { var p = v[i]; v.Add(new Vector3(p.x * .965f, p.y, p.z * .965f)); uv.Add(uv[i]); }
        int cnt = tr.Count; for (int i = 0; i < cnt; i += 3) { tr.Add(n + tr[i]); tr.Add(n + tr[i + 1]); tr.Add(n + tr[i + 2]); }
        var m = new Mesh(); m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(tr, 0); m.RecalculateNormals(); m.RecalculateBounds(); return m;
    }
    static float Sm(float x) { x = Mathf.Clamp01(x); return x * x * (3 - 2 * x); }

    static readonly Texture2D[] texCache = new Texture2D[24];
    static Texture2D Cached(int key, System.Func<Texture2D> make) { if (texCache[key] == null) texCache[key] = make != null ? make() : QuakerTextures.Leather(11, Color.white); return texCache[key]; }

    public static Transform Build(QuakerGame g, int tier, Transform parent)
    {
        var root = new GameObject("Armor " + tier).transform; root.SetParent(parent, false);
        Color main, trim, accent; float metal, smooth; Texture2D tex;
        switch (tier)
        {
            case 0: main = new Color(.55f, .34f, .18f); trim = new Color(.9f, .7f, .25f); accent = new Color(.28f, .17f, .09f); metal = 0f; smooth = .15f; tex = Cached(0, () => QuakerTextures.Leather(11, Color.white)); break;
            case 1: main = new Color(.34f, .36f, .42f); trim = new Color(.55f, .58f, .64f); accent = new Color(.08f, .08f, .1f); metal = .05f; smooth = .2f; tex = Cached(1, () => QuakerTextures.Weave(12, Color.white)); break;
            case 2: main = new Color(.42f, .55f, .3f); trim = new Color(.6f, .62f, .6f); accent = new Color(.14f, .16f, .12f); metal = .45f; smooth = .4f; tex = Cached(2, () => QuakerTextures.Metal(13, Color.white, .35f)); break;
            case 3: main = new Color(.86f, .88f, .93f); trim = new Color(.95f, .75f, .3f); accent = new Color(.3f, .12f, .12f); metal = .8f; smooth = .75f; tex = Cached(3, () => QuakerTextures.Metal(14, Color.white, 0f)); break;
            case 4: main = new Color(1f, .52f, .12f); trim = new Color(.2f, .2f, .24f); accent = new Color(.1f, .1f, .12f); metal = .55f; smooth = .6f; tex = Cached(4, () => QuakerTextures.Metal(15, Color.white, 0f)); break;
            default: main = new Color(.2f, .27f, .34f); trim = new Color(.1f, .12f, .15f); accent = new Color(.2f, .9f, 1f); metal = .85f; smooth = .8f; tex = Cached(5, () => QuakerTextures.Metal(16, Color.white, 0f)); break;
        }
        var steelTex = Cached(10, () => QuakerTextures.Metal(21, Color.white, .1f));
        var mainMat = g.PBR(main, tex, metal, smooth);
        var trimMat = tier == 0 ? g.PBR(trim, steelTex, .85f, .6f) : g.PBR(trim, steelTex, .7f, .6f);
        var accentMat = tier == 5 ? g.Glow(accent) : g.PBR(accent, tier == 0 ? Cached(0, null) : steelTex, tier == 0 ? 0f : .4f, .3f);
        var darkMat = g.PBR(new Color(.12f, .12f, .14f), steelTex, .3f, .3f);
        var wood = g.PBR(new Color(.25f, .16f, .09f), Cached(0, null), 0f, .2f);

        // stand
        P(PrimitiveType.Cylinder, root, new Vector3(0, -.58f, 0), new Vector3(.06f, .18f, .06f), wood);
        P(PrimitiveType.Cylinder, root, new Vector3(0, -.76f, 0), new Vector3(.42f, .02f, .42f), wood);

        // cuirass (chest + back)
        float ridge = tier >= 3 ? .34f : tier >= 2 ? .18f : .07f;
        float chestW = tier >= 4 ? 1.12f : 1f;
        var body = Sweep(t => { float rx = t < .55f ? Mathf.Lerp(.21f, .30f, Sm(t / .55f)) : Mathf.Lerp(.30f, .335f, Sm((t - .55f) / .45f)); return new Vector2(rx * chestW, rx * (.52f - .05f * t)); }, -.42f, .34f, 14, 28, 0, Mathf.PI * 2, ridge, 1f, 1f);
        M(body, mainMat, root, Vector3.zero);
        // shoulder yoke: a flat plate joining the front and back shells round the neck
        M(Sweep(t => { float rx = Mathf.Lerp(.135f, .335f * chestW, t); return new Vector2(rx, rx * .47f); }, .34f, .34f, 2, 28, 0, Mathf.PI * 2, 0, 1, 1), mainMat, root, Vector3.zero);
        // belt and buckle
        M(Sweep(t => new Vector2(.225f, .125f), -.45f, -.37f, 2, 24, 0, Mathf.PI * 2, 0, 1, 1), tier == 0 ? accentMat : trimMat, root, new Vector3(0, 0, 0), default, new Vector3(1.03f, 1, 1.03f));
        P(PrimitiveType.Cube, root, new Vector3(0, -.41f, .135f), new Vector3(.08f, .07f, .03f), trimMat);
        // gorget / collar
        M(Sweep(t => new Vector2(.13f + t * .02f, .11f + t * .02f), .33f, .43f, 3, 20, 0, Mathf.PI * 2, 0, 1, 1), tier == 1 ? accentMat : mainMat, root, Vector3.zero);

        // shoulder straps
        if (tier <= 1) for (int s = -1; s <= 1; s += 2) P(PrimitiveType.Cube, root, new Vector3(s * .19f, .335f, 0), new Vector3(.08f, .035f, .32f), accentMat);
        // front plate / pouches (kevlar), laces and stitching hardware (leather)
        if (tier == 1) { P(PrimitiveType.Cube, root, new Vector3(0, .12f, .245f), new Vector3(.3f, .34f, .03f), trimMat); for (int s = -1; s <= 1; s += 2) P(PrimitiveType.Cube, root, new Vector3(s * .17f, -.2f, .205f), new Vector3(.12f, .12f, .06f), accentMat); }
        if (tier == 0) for (int k = 0; k < 4; k++) P(PrimitiveType.Sphere, root, new Vector3(0, .26f - k * .13f, .225f), Vector3.one * .03f, trimMat);

        // pauldrons
        if (tier >= 2)
        {
            float ps = tier >= 4 ? 1.35f : 1f;
            for (int s = -1; s <= 1; s += 2)
            {
                P(PrimitiveType.Sphere, root, new Vector3(s * .37f * chestW, .3f, 0), new Vector3(.21f, .1f, .24f) * ps, mainMat, new Vector3(0, 0, -s * 22));
                if (tier >= 3)
                {
                    P(PrimitiveType.Sphere, root, new Vector3(s * .405f * chestW, .22f, 0), new Vector3(.2f, .065f, .23f) * ps, mainMat, new Vector3(0, 0, -s * 22));
                    P(PrimitiveType.Sphere, root, new Vector3(s * .43f * chestW, .15f, 0), new Vector3(.19f, .06f, .22f) * ps, mainMat, new Vector3(0, 0, -s * 22));
                    P(PrimitiveType.Sphere, root, new Vector3(s * .33f * chestW, .36f, 0), Vector3.one * .035f, trimMat);       // rivet
                }
            }
            // hip plates (tassets)
            int lames = tier >= 3 ? 3 : 2;
            for (int k = 0; k < lames; k++)
                M(Sweep(t => new Vector2(.285f + k * .008f, .195f + k * .006f), -.55f - k * .075f, -.45f - k * .075f, 2, 14, Mathf.PI * .15f, Mathf.PI * .85f, 0, 1, 1), k % 2 == 0 ? mainMat : trimMat, root, Vector3.zero, default, new Vector3(.9f, 1, .75f));
        }
        // front rivets along the neckline
        if (tier >= 2) for (int k = 0; k < 7; k++) { float a = Mathf.PI * (.22f + k * .09f); P(PrimitiveType.Sphere, root, new Vector3(Mathf.Cos(a) * .3f, .3f, Mathf.Sin(a) * .205f), Vector3.one * .022f, trimMat); }
        // decorative bands
        if (tier >= 3) { M(Sweep(t => new Vector2(.305f, .205f), -.05f, -.02f, 2, 24, Mathf.PI * .1f, Mathf.PI * .9f, ridge, 1, 1), trimMat, root, new Vector3(0, 0, 0), default, new Vector3(1.02f, 1, 1.02f)); }

        // helmet
        if (tier >= 3)
        {
            float R = tier >= 4 ? .19f : .17f;
            M(Sweep(t => { float r = Mathf.Sqrt(1 - t * t) * R; return new Vector2(r, r * 1.08f); }, 0, R * 1.05f, 8, 22, 0, Mathf.PI * 2, 0, 1, 1), mainMat, root, new Vector3(0, .5f, 0));
            M(Sweep(t => new Vector2(R, R * 1.08f), -.1f, 0, 2, 22, 0, Mathf.PI * 2, 0, 1, 1), mainMat, root, new Vector3(0, .5f, 0));
            P(PrimitiveType.Cube, root, new Vector3(0, .53f, R * 1.06f), new Vector3(R * 1.3f, .03f, .03f), darkMat);                  // visor slit
            P(PrimitiveType.Cube, root, new Vector3(0, .47f, R * 1.06f), new Vector3(.025f, .09f, .03f), darkMat);                       // nose guard
            if (tier >= 4) P(PrimitiveType.Cube, root, new Vector3(0, .68f, -.02f), new Vector3(.03f, .13f, .3f), tier == 5 ? g.Glow(accent) : trimMat);   // crest
        }
        // power core and runes
        if (tier >= 4)
        {
            var core = tier == 5 ? g.Glow(accent) : g.Glow(new Color(1f, .8f, .3f));
            P(PrimitiveType.Sphere, root, new Vector3(0, .12f, .245f * chestW), Vector3.one * (tier == 5 ? .12f : .1f), core);
            P(PrimitiveType.Cylinder, root, new Vector3(0, .12f, .225f * chestW), new Vector3(.17f, .012f, .17f), trimMat, new Vector3(90, 0, 0));
            for (int k = 0; k < 3; k++) P(PrimitiveType.Cube, root, new Vector3((k - 1) * .09f, -.12f, .235f * chestW), new Vector3(.03f, .1f, .012f), darkMat);     // vents
        }
        if (tier == 5)
            for (int s = -1; s <= 1; s += 2)
            {
                P(PrimitiveType.Cube, root, new Vector3(s * .17f, .0f, .22f), new Vector3(.012f, .22f, .012f), g.Glow(accent), new Vector3(0, 0, s * 12));
                var sp = new GameObject("spike"); sp.AddComponent<MeshFilter>().sharedMesh = CreatureBuilder.Cone(); sp.AddComponent<MeshRenderer>().sharedMaterial = trimMat;
                sp.transform.SetParent(root, false); sp.transform.localPosition = new Vector3(s * .52f * chestW, .44f, 0); sp.transform.localEulerAngles = new Vector3(0, 0, -s * 30f); sp.transform.localScale = new Vector3(.1f, .36f, .1f);
            }
        return root;
    }
}
public partial class QuakerGame
{
    // A lit, optionally metallic material with a texture (for armor and other detailed props).
    public Material PBR(Color c, Texture2D tex, float metallic, float smoothness)
    {
        if (baseMat == null) Mat(Color.white);
        var m = new Material(baseMat) { color = c };
        if (tex) m.mainTexture = tex;
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
        if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smoothness);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
        return m;
    }
}
