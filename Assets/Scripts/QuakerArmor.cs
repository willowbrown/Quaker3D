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

// Armor models for the pickups lying in the levels (they get fancier with each tier).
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

    public static Transform Build(QuakerGame g, int tier, Transform parent)
    {
        var root = new GameObject("Armor " + tier).transform; root.SetParent(parent, false);
        Color c = Armors.All[tier].color;
        var body = g.Solid(c); var dark = g.Solid(c * .55f); var light = g.Solid(Color.Lerp(c, Color.white, .35f));
        var metal = g.Solid(new Color(.2f, .2f, .23f)); var glow = g.Glow(c);
        P(PrimitiveType.Cube, root, Vector3.zero, new Vector3(.5f, .55f, .26f), body);                           // chest
        P(PrimitiveType.Cube, root, new Vector3(0, -.3f, 0), new Vector3(.42f, .12f, .24f), dark);                // belt
        P(PrimitiveType.Sphere, root, new Vector3(-.3f, .24f, 0), Vector3.one * (.2f + tier * .02f), dark);        // shoulders
        P(PrimitiveType.Sphere, root, new Vector3(.3f, .24f, 0), Vector3.one * (.2f + tier * .02f), dark);
        P(PrimitiveType.Cube, root, new Vector3(0, .32f, 0), new Vector3(.2f, .08f, .22f), dark);                  // collar
        if (tier >= 1) P(PrimitiveType.Cube, root, new Vector3(0, .02f, .14f), new Vector3(.3f, .34f, .04f), light);   // front plate
        if (tier >= 2) { P(PrimitiveType.Cube, root, new Vector3(0, -.02f, -.15f), new Vector3(.34f, .4f, .06f), metal); P(PrimitiveType.Cube, root, new Vector3(-.3f, -.12f, 0), new Vector3(.1f, .18f, .2f), metal); P(PrimitiveType.Cube, root, new Vector3(.3f, -.12f, 0), new Vector3(.1f, .18f, .2f), metal); }
        if (tier >= 3) { P(PrimitiveType.Sphere, root, new Vector3(0, .5f, 0), new Vector3(.28f, .26f, .3f), light); P(PrimitiveType.Cube, root, new Vector3(0, .5f, .12f), new Vector3(.2f, .05f, .08f), metal); }
        if (tier >= 4) { P(PrimitiveType.Sphere, root, new Vector3(0, .05f, .17f), Vector3.one * .13f, glow); P(PrimitiveType.Cube, root, new Vector3(0, .02f, -.26f), new Vector3(.3f, .38f, .14f), metal); }
        if (tier >= 5)
            for (int s = -1; s <= 1; s += 2)
            {
                var cone = new GameObject("spike"); cone.AddComponent<MeshFilter>().sharedMesh = CreatureBuilder.Cone(); cone.AddComponent<MeshRenderer>().sharedMaterial = glow;
                cone.transform.SetParent(root, false); cone.transform.localPosition = new Vector3(s * .38f, .36f, 0); cone.transform.localEulerAngles = new Vector3(0, 0, -s * 35f); cone.transform.localScale = new Vector3(.12f, .4f, .12f);
            }
        return root;
    }
}
