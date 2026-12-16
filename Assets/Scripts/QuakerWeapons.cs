using UnityEngine;

public class WeaponDef
{
    public string name; public float rate; public int pellets = 1; public float spread;
    public int dmgMin, dmgMax; public int maxAmmo, pickupAmmo, boxAmmo;
    public Color color; public float kick;
    public int kind;                         // 0 = bullets, 1 = rocket (splash), 2 = rail (pierces everything), 3 = flames (short cone), 4 = chainsaw (melee, no ammo)
    public float splashRadius, splashDmg;
}

// Seven weapons; index = number key - 1. The flamethrower (7) is a short-range cone that burns everything in front of you.
public static class Weapons
{
    public const int Count = 8;
    public static readonly WeaponDef[] All =
    {
        new WeaponDef { name = "Pistol",          rate = .30f,  pellets = 1, spread = 0f,  dmgMin = 25,  dmgMax = 32,  maxAmmo = 400, pickupAmmo = 0,   boxAmmo = 60, kick = .5f,  color = new Color(1f, .9f, .4f) },
        new WeaponDef { name = "Shotgun",         rate = .75f,  pellets = 8, spread = 5f,  dmgMin = 11,  dmgMax = 15,  maxAmmo = 150, pickupAmmo = 50,  boxAmmo = 20,  kick = 1f,   color = new Color(1f, .6f, .2f) },
        new WeaponDef { name = "Machine Gun",     rate = .09f,  pellets = 1, spread = 1.6f, dmgMin = 16, dmgMax = 22,  maxAmmo = 999, pickupAmmo = 400, boxAmmo = 150, kick = .3f,  color = new Color(1f, .95f, .5f) },
        new WeaponDef { name = "Rocket Launcher", rate = .85f,  pellets = 1, spread = 0f,  dmgMin = 120, dmgMax = 150, maxAmmo = 100, pickupAmmo = 40,  boxAmmo = 15, kick = 1.6f, color = new Color(1f, .5f, .1f), kind = 1, splashRadius = 5f, splashDmg = 120 },
        new WeaponDef { name = "Plasma Rifle",    rate = .075f, pellets = 1, spread = 1f,  dmgMin = 24,  dmgMax = 32,  maxAmmo = 999, pickupAmmo = 400, boxAmmo = 150, kick = .35f, color = new Color(.3f, .9f, 1f) },
        new WeaponDef { name = "Railgun",         rate = 1.0f,  pellets = 1, spread = 0f,  dmgMin = 380, dmgMax = 450, maxAmmo = 100, pickupAmmo = 40,  boxAmmo = 15, kick = 2f,   color = new Color(.7f, 1f, 1f), kind = 2 },
        new WeaponDef { name = "Flamethrower",    rate = .06f,  pellets = 1, spread = 0f,  dmgMin = 10,  dmgMax = 14,  maxAmmo = 600, pickupAmmo = 250, boxAmmo = 120, kick = .12f, color = new Color(1f, .45f, .1f), kind = 3, splashRadius = 13f },
        new WeaponDef { name = "Chainsaw",        rate = .1f,   pellets = 1, spread = 0f,  dmgMin = 16,  dmgMax = 22,  maxAmmo = 1,   pickupAmmo = 1,   boxAmmo = 0,   kick = .25f, color = new Color(1f, .55f, .15f), kind = 4, splashRadius = 3f },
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

    static Material[] MM;
    static Texture2D metalT, woodT;
    static void Mats(QuakerGame g)
    {
        if (MM != null && MM[0] != null) return;
        metalT = QuakerTextures.Metal(31, Color.white, .05f); woodT = QuakerTextures.Wood(32, Color.white);
        MM = new[]
        {
            g.PBR(new Color(.55f, .56f, .6f), metalT, .85f, .6f),      // 0 gunmetal
            g.PBR(new Color(.16f, .17f, .2f), metalT, .75f, .5f),      // 1 blued steel
            g.PBR(new Color(.85f, .55f, .3f), woodT, 0f, .35f),        // 2 wood
            g.PBR(new Color(.32f, .42f, .22f), metalT, .45f, .4f),     // 3 olive paint
            g.PBR(new Color(.8f, .1f, .08f), metalT, .3f, .5f),        // 4 red
            g.PBR(new Color(.18f, .32f, .7f), metalT, .6f, .65f),      // 5 blue paint
            g.PBR(new Color(.07f, .07f, .08f), null, 0f, .1f),         // 6 rubber
            g.PBR(new Color(.9f, .68f, .25f), metalT, .9f, .7f),       // 7 brass
            g.Glow(new Color(.2f, .9f, 1f)),                            // 8 cyan glow
            g.Glow(new Color(1f, .5f, .1f)),                            // 9 orange glow
        };
    }

    // Models point along +Z, centred around the grip. Real materials (metal, wood grain, rubber, brass) and plenty of detail.
    public static Transform Build(QuakerGame g, int w, Transform parent)
    {
        Mats(g);
        var root = new GameObject("Weapon " + w).transform;
        root.SetParent(parent, false);
        Material gm = MM[0], bl = MM[1], wood = MM[2], olive = MM[3], red = MM[4], blue = MM[5], rub = MM[6], brass = MM[7], cyan = MM[8], orange = MM[9];
        switch (w)
        {
            case 0: // pistol
                P(Cube, root, new Vector3(0, .045f, .15f), new Vector3(.062f, .06f, .34f), gm);                          // slide
                P(Cube, root, new Vector3(0, -.005f, .12f), new Vector3(.058f, .05f, .3f), bl);                           // frame
                P(Cyl, root, new Vector3(0, .04f, .335f), new Vector3(.03f, .02f, .03f), bl, new Vector3(90, 0, 0));        // barrel tip
                for (int i = 0; i < 4; i++) P(Cube, root, new Vector3(0, .047f, -.0f + i * .022f), new Vector3(.066f, .052f, .007f), bl);   // serrations
                P(Cube, root, new Vector3(0, .085f, .3f), new Vector3(.012f, .02f, .012f), bl);                            // front sight
                P(Cube, root, new Vector3(0, .082f, -.005f), new Vector3(.03f, .015f, .012f), bl);                         // rear sight
                P(Cube, root, new Vector3(0, -.085f, .02f), new Vector3(.05f, .15f, .075f), rub, new Vector3(-14, 0, 0));  // grip
                for (int s = -1; s <= 1; s += 2) P(Cube, root, new Vector3(s * .03f, -.085f, .02f), new Vector3(.012f, .14f, .07f), wood, new Vector3(-14, 0, 0));
                P(Cube, root, new Vector3(0, -.165f, -.005f), new Vector3(.056f, .015f, .085f), bl, new Vector3(-14, 0, 0)); // magazine base
                P(Cube, root, new Vector3(0, -.045f, .09f), new Vector3(.012f, .012f, .085f), gm);                         // trigger guard
                P(Cube, root, new Vector3(0, -.03f, .13f), new Vector3(.012f, .03f, .012f), gm);
                P(Cube, root, new Vector3(0, -.04f, .075f), new Vector3(.01f, .03f, .012f), bl);                           // trigger
                P(Cube, root, new Vector3(0, .07f, -.02f), new Vector3(.012f, .025f, .02f), gm);                           // hammer
                break;
            case 1: // shotgun: double barrel, wood stock and forend
                for (int s = -1; s <= 1; s += 2)
                {
                    P(Cyl, root, new Vector3(s * .033f, .025f, .4f), new Vector3(.052f, .34f, .052f), gm, new Vector3(90, 0, 0));
                    P(Cyl, root, new Vector3(s * .033f, .025f, .735f), new Vector3(.058f, .01f, .058f), bl, new Vector3(90, 0, 0));
                }
                P(Cube, root, new Vector3(0, .062f, .4f), new Vector3(.02f, .01f, .68f), gm);                             // rib
                P(Sph, root, new Vector3(0, .07f, .72f), Vector3.one * .016f, brass);                                      // bead sight
                P(Cube, root, new Vector3(0, -.005f, .04f), new Vector3(.105f, .11f, .22f), bl);                           // receiver
                P(Cyl, root, new Vector3(0, -.03f, .12f), new Vector3(.02f, .06f, .02f), brass, new Vector3(0, 0, 90));     // hinge pin
                P(Cube, root, new Vector3(0, -.035f, .3f), new Vector3(.095f, .055f, .22f), wood);                         // forend
                P(Cube, root, new Vector3(0, -.04f, -.14f), new Vector3(.075f, .11f, .26f), wood, new Vector3(-8, 0, 0));    // stock
                P(Cube, root, new Vector3(0, -.075f, -.33f), new Vector3(.07f, .15f, .12f), wood, new Vector3(-14, 0, 0));
                P(Cube, root, new Vector3(0, -.085f, -.395f), new Vector3(.075f, .17f, .02f), rub, new Vector3(-14, 0, 0));  // butt plate
                P(Cube, root, new Vector3(0, -.085f, .05f), new Vector3(.012f, .012f, .11f), gm);                          // trigger guard
                P(Cube, root, new Vector3(0, -.065f, .1f), new Vector3(.012f, .04f, .012f), gm);
                P(Cube, root, new Vector3(0, -.07f, .04f), new Vector3(.01f, .035f, .012f), bl);
                break;
            case 2: // machine gun
                P(Cube, root, new Vector3(0, .01f, .18f), new Vector3(.09f, .12f, .5f), bl);                               // receiver
                for (int s = -1; s <= 1; s += 2) P(Cube, root, new Vector3(s * .047f, .01f, .2f), new Vector3(.006f, .09f, .34f), gm);
                P(Cyl, root, new Vector3(0, .03f, .62f), new Vector3(.03f, .2f, .03f), gm, new Vector3(90, 0, 0));         // barrel
                P(Cyl, root, new Vector3(0, .03f, .5f), new Vector3(.05f, .14f, .05f), bl, new Vector3(90, 0, 0));          // cooling shroud
                for (int i = 0; i < 5; i++) P(Cube, root, new Vector3(0, .077f, .38f + i * .05f), new Vector3(.03f, .008f, .02f), rub);   // vents
                P(Cyl, root, new Vector3(0, .03f, .82f), new Vector3(.042f, .025f, .042f), bl, new Vector3(90, 0, 0));      // muzzle brake
                P(Cube, root, new Vector3(0, -.15f, .2f), new Vector3(.05f, .1f, .09f), gm, new Vector3(8, 0, 0));          // curved magazine
                P(Cube, root, new Vector3(0, -.23f, .215f), new Vector3(.05f, .08f, .09f), gm, new Vector3(18, 0, 0));
                P(Cube, root, new Vector3(0, -.3f, .245f), new Vector3(.05f, .06f, .09f), gm, new Vector3(28, 0, 0));
                P(Cube, root, new Vector3(0, -.1f, -.02f), new Vector3(.055f, .16f, .08f), wood, new Vector3(-12, 0, 0));    // pistol grip
                P(Cube, root, new Vector3(0, -.065f, .08f), new Vector3(.01f, .012f, .12f), gm);                           // trigger guard
                P(Cube, root, new Vector3(0, -.01f, -.2f), new Vector3(.07f, .1f, .22f), wood);                            // stock
                P(Cube, root, new Vector3(0, -.01f, -.32f), new Vector3(.075f, .13f, .025f), rub);
                P(Cube, root, new Vector3(0, .085f, .2f), new Vector3(.03f, .03f, .3f), gm);                               // top rail
                P(Cube, root, new Vector3(0, .1f, .08f), new Vector3(.04f, .03f, .015f), bl);                              // rear sight
                P(Cube, root, new Vector3(0, .09f, .6f), new Vector3(.012f, .04f, .012f), bl);                             // front sight
                P(Cyl, root, new Vector3(.055f, .035f, .15f), new Vector3(.012f, .03f, .012f), brass, new Vector3(0, 0, 90));  // bolt handle
                break;
            case 3: // rocket launcher
                P(Cyl, root, new Vector3(0, .03f, .3f), new Vector3(.2f, .45f, .2f), olive, new Vector3(90, 0, 0));        // tube
                foreach (float z in new[] { -.1f, .2f, .5f, .72f }) P(Cyl, root, new Vector3(0, .03f, z), new Vector3(.215f, .012f, .215f), bl, new Vector3(90, 0, 0));   // bands
                P(Cyl, root, new Vector3(0, .03f, .78f), new Vector3(.24f, .03f, .24f), bl, new Vector3(90, 0, 0));         // muzzle ring
                Cone(root, new Vector3(0, .03f, .66f), new Vector3(90, 0, 0), .09f, .22f, red);                            // warhead
                P(Cyl, root, new Vector3(0, .03f, -.15f), new Vector3(.17f, .025f, .17f), bl, new Vector3(90, 0, 0));       // rear ring
                P(Cube, root, new Vector3(0, -.14f, .08f), new Vector3(.06f, .19f, .09f), wood, new Vector3(-8, 0, 0));      // grip
                P(Cube, root, new Vector3(0, -.14f, .4f), new Vector3(.05f, .14f, .07f), wood);                            // front handle
                P(Cube, root, new Vector3(0, -.07f, .1f), new Vector3(.07f, .05f, .18f), bl);                              // trigger housing
                P(Cube, root, new Vector3(0, .17f, .2f), new Vector3(.03f, .06f, .14f), gm);                               // sight
                P(Cube, root, new Vector3(0, .2f, .34f), new Vector3(.01f, .05f, .01f), bl);
                P(Cube, root, new Vector3(0, -.1f, -.12f), new Vector3(.1f, .1f, .06f), rub);                              // shoulder pad
                break;
            case 4: // plasma rifle
                P(Cube, root, new Vector3(0, 0, .18f), new Vector3(.11f, .12f, .5f), blue);
                P(Cube, root, new Vector3(0, -.055f, .2f), new Vector3(.09f, .03f, .46f), bl);
                for (int s = -1; s <= 1; s += 2) P(Cube, root, new Vector3(s * .065f, 0, .3f), new Vector3(.022f, .09f, .3f), gm);
                for (int i = 0; i < 4; i++) { P(Cyl, root, new Vector3(0, .075f, .02f + i * .12f), new Vector3(.06f, .035f, .06f), cyan); P(Cyl, root, new Vector3(0, .062f, .02f + i * .12f), new Vector3(.07f, .015f, .07f), bl); }
                for (int s = -1; s <= 1; s += 2) for (int i = 0; i < 4; i++) P(Cube, root, new Vector3(s * .07f, .035f, -.04f + i * .05f), new Vector3(.008f, .1f, .03f), gm);   // heat fins
                P(Cyl, root, new Vector3(0, 0, .44f), new Vector3(.09f, .05f, .09f), bl, new Vector3(90, 0, 0));           // emitter
                P(Cyl, root, new Vector3(0, 0, .49f), new Vector3(.075f, .012f, .075f), cyan, new Vector3(90, 0, 0));
                P(Sph, root, new Vector3(0, 0, .5f), Vector3.one * .09f, cyan);
                P(Cube, root, new Vector3(0, -.11f, .04f), new Vector3(.07f, .17f, .09f), rub, new Vector3(-10, 0, 0));    // grip
                P(Cube, root, new Vector3(0, 0, -.1f), new Vector3(.08f, .1f, .18f), gm);                                  // stock
                break;
            case 5: // railgun: twin rails with glowing coils
                for (int s = -1; s <= 1; s += 2) P(Cube, root, new Vector3(s * .045f, 0, .42f), new Vector3(.035f, .05f, .9f), gm);
                P(Cube, root, new Vector3(0, -.01f, 0f), new Vector3(.12f, .14f, .34f), bl);
                for (int i = 0; i < 6; i++) P(Cyl, root, new Vector3(0, 0, .2f + i * .12f), new Vector3(.13f, .012f, .13f), cyan, new Vector3(90, 0, 0));
                P(Cyl, root, new Vector3(0, 0, .42f), new Vector3(.018f, .42f, .018f), cyan, new Vector3(90, 0, 0));
                for (int s = -1; s <= 1; s += 2) P(Cyl, root, new Vector3(s * .06f, .1f, .02f), new Vector3(.03f, .07f, .03f), orange);        // capacitors
                P(Cube, root, new Vector3(0, -.11f, -.03f), new Vector3(.07f, .16f, .09f), rub, new Vector3(-10, 0, 0));    // grip
                P(Cube, root, new Vector3(0, 0, -.28f), new Vector3(.06f, .08f, .2f), gm);                                  // stock
                P(Cyl, root, new Vector3(0, .105f, .22f), new Vector3(.03f, .16f, .03f), bl, new Vector3(90, 0, 0));        // scope
                P(Sph, root, new Vector3(0, .105f, .385f), Vector3.one * .036f, cyan);
                P(Cube, root, new Vector3(0, .075f, .14f), new Vector3(.03f, .03f, .02f), bl);
                P(Cube, root, new Vector3(0, .075f, .3f), new Vector3(.03f, .03f, .02f), bl);
                P(Sph, root, new Vector3(0, .02f, -.17f), Vector3.one * .1f, orange);
                break;
            case 6: // flamethrower: long nozzle, two fuel tanks, hose and a lit pilot flame
                P(Cyl, root, new Vector3(0, .02f, .5f), new Vector3(.06f, .42f, .06f), gm, new Vector3(90, 0, 0));          // barrel
                P(Cyl, root, new Vector3(0, .02f, .88f), new Vector3(.09f, .06f, .09f), bl, new Vector3(90, 0, 0));          // nozzle flare
                P(Cyl, root, new Vector3(0, .02f, .95f), new Vector3(.065f, .015f, .065f), orange, new Vector3(90, 0, 0));   // glowing mouth
                P(Cyl, root, new Vector3(0, .075f, .86f), new Vector3(.012f, .09f, .012f), brass, new Vector3(90, 0, 0));    // pilot tube
                P(Sph, root, new Vector3(0, .075f, .96f), Vector3.one * .03f, orange);                                       // pilot flame
                P(Cube, root, new Vector3(0, -.005f, .08f), new Vector3(.1f, .12f, .3f), bl);                                // valve body
                P(Cyl, root, new Vector3(0, .09f, .08f), new Vector3(.05f, .04f, .05f), brass);                              // valve wheel
                foreach (float s in new[] { -1f, 1f })
                {
                    P(Cyl, root, new Vector3(s * .105f, .05f, .02f), new Vector3(.1f, .22f, .1f), red, new Vector3(90, 0, 0));      // fuel tank
                    P(Sph, root, new Vector3(s * .105f, .05f, .24f), Vector3.one * .1f, red);
                    P(Sph, root, new Vector3(s * .105f, .05f, -.2f), Vector3.one * .1f, red);
                    foreach (float z in new[] { -.08f, .12f }) P(Cyl, root, new Vector3(s * .105f, .05f, z), new Vector3(.108f, .012f, .108f), bl, new Vector3(90, 0, 0));   // straps
                }
                P(Cube, root, new Vector3(0, -.1f, .05f), new Vector3(.055f, .17f, .08f), rub, new Vector3(-12, 0, 0));       // grip
                P(Cube, root, new Vector3(0, -.075f, .38f), new Vector3(.05f, .12f, .06f), wood);                             // front handle
                P(Cube, root, new Vector3(0, -.055f, .1f), new Vector3(.012f, .012f, .1f), gm);                               // trigger guard
                break;
            default: // chainsaw: orange housing, long guide bar with a toothed chain, rear handle and a pull-start
                P(Cube, root, new Vector3(0, 0, -.02f), new Vector3(.16f, .2f, .34f), orange);                                              // engine housing
                P(Cube, root, new Vector3(0, .115f, -.02f), new Vector3(.12f, .03f, .3f), bl);                                              // top cover
                P(Cyl, root, new Vector3(0, .05f, -.2f), new Vector3(.09f, .02f, .09f), gm, new Vector3(0, 0, 90));                          // pull-start cup
                P(Cyl, root, new Vector3(.09f, .02f, -.1f), new Vector3(.1f, .012f, .1f), bl, new Vector3(0, 0, 90));                        // clutch cover
                P(Cube, root, new Vector3(0, .02f, .52f), new Vector3(.05f, .13f, .66f), gm);                                               // guide bar
                P(Sph, root, new Vector3(0, .02f, .85f), new Vector3(.07f, .14f, .07f), gm);                                                // bar nose
                for (int i = 0; i < 17; i++)
                    foreach (float side in new[] { -.075f, .075f })
                    {
                        P(Cube, root, new Vector3(0, .02f + side, .21f + i * .038f), new Vector3(.03f, .02f, .022f), bl);                    // chain teeth, top and bottom
                        P(Cube, root, new Vector3(0, .02f + side, .21f + i * .038f + .012f), new Vector3(.012f, .035f, .012f), brass);
                    }
                P(Cube, root, new Vector3(0, -.14f, -.12f), new Vector3(.06f, .2f, .08f), rub, new Vector3(10, 0, 0));                       // rear handle
                P(Cube, root, new Vector3(0, .17f, .08f), new Vector3(.05f, .04f, .16f), rub);                                               // top handle
                P(Cube, root, new Vector3(0, -.12f, .02f), new Vector3(.012f, .012f, .1f), gm);                                              // trigger guard
                P(Cube, root, new Vector3(0, .13f, .12f), new Vector3(.1f, .03f, .06f), brass);                                              // brand plate
                break;
        }
        return root;    }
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
        models[7].localScale = Vector3.one * .62f; models[7].localPosition = new Vector3(-.02f, .05f, .02f);       // the chainsaw is big too
        lastPos = camera.position;
    }

    public void Show(int w) { if (w == shown) return; if (shown >= 0) models[shown].gameObject.SetActive(false); shown = w; models[w].gameObject.SetActive(true); kick = .6f; }
    public void Kick(float k) { kick = Mathf.Min(1.5f, kick + k * .5f); }
    // Barrel tip of weapon w in world space (follows the bob and kick of the gun).
    static readonly float[] Tip = { .36f, .62f, .75f, .86f, .58f, .9f, .95f, .85f };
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
        if (shown == 7) transform.localPosition += new Vector3(Mathf.Sin(Time.time * 70f), Mathf.Cos(Time.time * 83f), 0) * (.002f + kick * .004f);      // the chainsaw rattles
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

// A puff of flame: flies forward, swells, and fades from yellow through orange and red to dark smoke.
public class FlameBlob : MonoBehaviour
{
    public Material[] mats; public Vector3 vel; public float life = .5f, size = 1f; float t; Renderer r;
    void Start() { r = GetComponent<Renderer>(); }
    void Update()
    {
        t += Time.deltaTime; float k = t / life;
        if (k >= 1f) { Destroy(gameObject); return; }
        transform.position += vel * Time.deltaTime; vel *= 1f - Time.deltaTime * 1.5f; vel += Vector3.up * Time.deltaTime * 1.6f;
        transform.localScale = Vector3.one * Mathf.Lerp(.1f, .6f, Mathf.Sqrt(k)) * size;
        r.sharedMaterial = mats[Mathf.Min(mats.Length - 1, (int)(k * mats.Length))];
    }
}
