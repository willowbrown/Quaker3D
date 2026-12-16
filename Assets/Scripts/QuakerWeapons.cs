using UnityEngine;

public class WeaponDef
{
    public string name; public float rate; public int pellets = 1; public float spread;
    public int dmgMin, dmgMax; public int maxAmmo, pickupAmmo, boxAmmo;
    public Color color; public float kick;
    public int kind;                         // 0 = bullets, 1 = rocket (splash), 2 = rail (pierces everything)
    public float splashRadius, splashDmg;
}

// Six weapons, each stronger than the one before. Index = number key - 1.
public static class Weapons
{
    public const int Count = 6;
    public static readonly WeaponDef[] All =
    {
        new WeaponDef { name = "Pistol",          rate = .30f,  pellets = 1, spread = 0f,  dmgMin = 25,  dmgMax = 32,  maxAmmo = 400, pickupAmmo = 0,   boxAmmo = 60, kick = .5f,  color = new Color(1f, .9f, .4f) },
        new WeaponDef { name = "Shotgun",         rate = .75f,  pellets = 8, spread = 5f,  dmgMin = 11,  dmgMax = 15,  maxAmmo = 150, pickupAmmo = 50,  boxAmmo = 20,  kick = 1f,   color = new Color(1f, .6f, .2f) },
        new WeaponDef { name = "Machine Gun",     rate = .09f,  pellets = 1, spread = 1.6f, dmgMin = 16, dmgMax = 22,  maxAmmo = 999, pickupAmmo = 400, boxAmmo = 150, kick = .3f,  color = new Color(1f, .95f, .5f) },
        new WeaponDef { name = "Rocket Launcher", rate = .85f,  pellets = 1, spread = 0f,  dmgMin = 120, dmgMax = 150, maxAmmo = 100, pickupAmmo = 40,  boxAmmo = 15, kick = 1.6f, color = new Color(1f, .5f, .1f), kind = 1, splashRadius = 5f, splashDmg = 120 },
        new WeaponDef { name = "Plasma Rifle",    rate = .075f, pellets = 1, spread = 1f,  dmgMin = 24,  dmgMax = 32,  maxAmmo = 999, pickupAmmo = 400, boxAmmo = 150, kick = .35f, color = new Color(.3f, .9f, 1f) },
        new WeaponDef { name = "Railgun",         rate = 1.0f,  pellets = 1, spread = 0f,  dmgMin = 380, dmgMax = 450, maxAmmo = 100, pickupAmmo = 40,  boxAmmo = 15, kick = 2f,   color = new Color(.7f, 1f, 1f), kind = 2 },
    };
}

// Gun models built from primitives. Used for the first-person view and for the pickups lying in the levels.
public static class WeaponModels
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
    static GameObject Cone(Transform parent, Vector3 pos, Vector3 euler, float r, float h, Material m)
    {
        var g = new GameObject("cone");
        g.AddComponent<MeshFilter>().sharedMesh = CreatureBuilder.Cone(); g.AddComponent<MeshRenderer>().sharedMaterial = m;
        g.transform.SetParent(parent, false);
        g.transform.localPosition = pos; g.transform.localEulerAngles = euler; g.transform.localScale = new Vector3(r * 2, h, r * 2);
        return g;
    }

    const PrimitiveType Cyl = PrimitiveType.Cylinder, Cube = PrimitiveType.Cube, Sph = PrimitiveType.Sphere;

    // Models point along +Z, centred around the grip, roughly 0.8 long at most.
    public static Transform Build(QuakerGame g, int w, Transform parent)
    {
        var root = new GameObject("Weapon " + w).transform;
        root.SetParent(parent, false);
        var steel = g.Solid(new Color(.32f, .33f, .37f)); var dark = g.Solid(new Color(.12f, .12f, .14f));
        var wood = g.Solid(new Color(.4f, .24f, .1f)); var olive = g.Solid(new Color(.25f, .33f, .18f));
        var red = g.Solid(new Color(.75f, .1f, .08f)); var blue = g.Solid(new Color(.15f, .25f, .5f));
        var cyan = g.Glow(new Color(.2f, .9f, 1f)); var orange = g.Glow(new Color(1f, .5f, .1f));
        switch (w)
        {
            case 0: // pistol
                P(Cube, root, new Vector3(0, .02f, .15f), new Vector3(.07f, .08f, .32f), steel);
                P(Cube, root, new Vector3(0, -.08f, .03f), new Vector3(.065f, .17f, .09f), dark, new Vector3(-12, 0, 0));
                P(Cyl, root, new Vector3(0, .02f, .33f), new Vector3(.04f, .03f, .04f), dark, new Vector3(90, 0, 0));
                P(Cube, root, new Vector3(0, .07f, .06f), new Vector3(.02f, .025f, .03f), dark);
                break;
            case 1: // shotgun: double barrel, wood stock and pump
                for (int s = -1; s <= 1; s += 2) P(Cyl, root, new Vector3(s * .032f, .02f, .38f), new Vector3(.055f, .36f, .055f), steel, new Vector3(90, 0, 0));
                P(Cube, root, new Vector3(0, -.01f, .05f), new Vector3(.1f, .1f, .24f), dark);
                P(Cube, root, new Vector3(0, -.07f, -.18f), new Vector3(.08f, .13f, .3f), wood, new Vector3(-10, 0, 0));
                P(Cube, root, new Vector3(0, -.04f, .36f), new Vector3(.11f, .06f, .2f), wood);
                break;
            case 2: // machine gun
                P(Cube, root, new Vector3(0, .01f, .18f), new Vector3(.09f, .12f, .5f), dark);
                P(Cyl, root, new Vector3(0, .02f, .6f), new Vector3(.045f, .2f, .045f), steel, new Vector3(90, 0, 0));
                P(Cube, root, new Vector3(0, -.15f, .16f), new Vector3(.06f, .22f, .09f), steel, new Vector3(10, 0, 0));
                P(Cube, root, new Vector3(0, -.09f, -.04f), new Vector3(.06f, .15f, .08f), dark, new Vector3(-10, 0, 0));
                P(Cube, root, new Vector3(0, .09f, .22f), new Vector3(.03f, .04f, .22f), steel);
                P(Cube, root, new Vector3(0, -.01f, -.2f), new Vector3(.07f, .09f, .22f), wood);
                break;
            case 3: // rocket launcher
                P(Cyl, root, new Vector3(0, .03f, .3f), new Vector3(.2f, .45f, .2f), olive, new Vector3(90, 0, 0));
                P(Cyl, root, new Vector3(0, .03f, .78f), new Vector3(.24f, .03f, .24f), dark, new Vector3(90, 0, 0));
                Cone(root, new Vector3(0, .03f, .66f), new Vector3(90, 0, 0), .09f, .22f, red);
                P(Cube, root, new Vector3(0, -.12f, .08f), new Vector3(.07f, .2f, .09f), dark, new Vector3(-8, 0, 0));
                P(Cube, root, new Vector3(0, .17f, .2f), new Vector3(.03f, .06f, .12f), steel);
                break;
            case 4: // plasma rifle
                P(Cube, root, new Vector3(0, 0, .18f), new Vector3(.11f, .12f, .5f), blue);
                for (int i = 0; i < 4; i++) P(Cyl, root, new Vector3(0, .075f, .02f + i * .12f), new Vector3(.06f, .035f, .06f), cyan);
                for (int s = -1; s <= 1; s += 2) P(Cube, root, new Vector3(s * .065f, 0, .3f), new Vector3(.025f, .09f, .3f), steel);
                P(Sph, root, new Vector3(0, 0, .5f), new Vector3(.1f, .1f, .1f), cyan);
                P(Cyl, root, new Vector3(0, 0, .44f), new Vector3(.09f, .05f, .09f), dark, new Vector3(90, 0, 0));
                P(Cube, root, new Vector3(0, -.11f, .04f), new Vector3(.07f, .17f, .09f), dark, new Vector3(-10, 0, 0));
                break;
            default: // railgun: twin rails with glowing coils
                for (int s = -1; s <= 1; s += 2) P(Cube, root, new Vector3(s * .045f, 0, .42f), new Vector3(.035f, .05f, .9f), steel);
                P(Cube, root, new Vector3(0, -.01f, .0f), new Vector3(.12f, .14f, .34f), dark);
                for (int i = 0; i < 6; i++) P(Cyl, root, new Vector3(0, 0, .2f + i * .12f), new Vector3(.13f, .012f, .13f), cyan, new Vector3(90, 0, 0));
                P(Cyl, root, new Vector3(0, 0, .42f), new Vector3(.018f, .42f, .018f), cyan, new Vector3(90, 0, 0));
                P(Cube, root, new Vector3(0, -.11f, -.03f), new Vector3(.07f, .16f, .09f), dark, new Vector3(-10, 0, 0));
                P(Sph, root, new Vector3(0, .02f, -.17f), new Vector3(.1f, .1f, .1f), orange);
                break;
        }
        return root;
    }
}

// The weapon you hold: bobs while you walk, kicks back when you fire.
public class GunView : MonoBehaviour
{
    Transform[] models; Transform cam; Vector3 lastPos; float kick, bob, speed; int shown = -1;
    static readonly Vector3 Rest = new Vector3(.26f, -.24f, .5f);

    public void Init(QuakerGame g, Transform camera)
    {
        cam = camera; transform.SetParent(camera, false); transform.localPosition = Rest;
        models = new Transform[Weapons.Count];
        for (int i = 0; i < Weapons.Count; i++) { models[i] = WeaponModels.Build(g, i, transform); models[i].gameObject.SetActive(false); }
        models[3].localScale = Vector3.one * .6f; models[3].localPosition = new Vector3(-.03f, .02f, -.08f);   // the launcher is big: keep it out of the way
        lastPos = camera.position;
    }

    public void Show(int w) { if (w == shown) return; if (shown >= 0) models[shown].gameObject.SetActive(false); shown = w; models[w].gameObject.SetActive(true); kick = .6f; }
    public void Kick(float k) { kick = Mathf.Min(1.5f, kick + k * .5f); }
    // Barrel tip of weapon w in world space (follows the bob and kick of the gun).
    static readonly float[] Tip = { .36f, .62f, .75f, .86f, .58f, .9f };
    public Vector3 Muzzle(int w) => transform.TransformPoint(new Vector3(0, .02f, Tip[Mathf.Clamp(w, 0, Tip.Length - 1)]));

    public void SetVisible(bool v) { if (shown >= 0) models[shown].gameObject.SetActive(v); }

    void Update()
    {
        Vector3 d = cam.position - lastPos; d.y = 0; lastPos = cam.position;
        float sp = Time.deltaTime > 0 ? d.magnitude / Time.deltaTime : 0; if (sp > 30) sp = 0;
        speed = Mathf.Lerp(speed, sp, Time.deltaTime * 8f);
        bob += speed * Time.deltaTime * .9f;
        kick = Mathf.MoveTowards(kick, 0, Time.deltaTime * 6f);
        float amp = Mathf.Clamp01(speed / 8f);
        transform.localPosition = Rest + new Vector3(Mathf.Sin(bob) * .012f * amp, -Mathf.Abs(Mathf.Cos(bob)) * .015f * amp, -kick * .1f);
        transform.localRotation = Quaternion.Euler(-kick * 7f, 0, 0);
    }
}

// Short-lived effects: beams that thin out and explosions that swell and vanish.
public class FxFade : MonoBehaviour
{
    public float life = .1f; public bool explode; float t; Vector3 s0;
    void Start() { s0 = transform.localScale; Destroy(gameObject, life); }
    void Update()
    {
        t += Time.deltaTime; float k = Mathf.Clamp01(t / life);
        if (explode) transform.localScale = s0 * Mathf.Lerp(.3f, 1f, Mathf.Sqrt(k)) * (1f - k * k);
        else transform.localScale = new Vector3(s0.x * (1 - k), s0.y * (1 - k), s0.z);
    }
}
