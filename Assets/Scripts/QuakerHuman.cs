using UnityEngine;

// A human soldier: a person built from rounded shapes, with a face that follows the QuakerLook sliders (eyes, brows, nose, lips, chin, jaw, forehead, cheeks), hair, a neck and hands.
public static partial class CreatureBuilder
{
    static void HumanSoldier(QuakerGame g, CreatureRig r, Transform m, QuakerLook L, Color uniColor, int cls, Color team)
    {
        bool uni = cls >= 0, fem = L.female == 1;
        Color skin = L.SkinColor, hair = L.HairColor;
        var mSkin = g.Solid(skin); var mSkinDk = g.Solid(skin * .85f); var mLip = g.Solid(L.LipColor); var mHair = g.Solid(hair);
        var mWhite = g.Solid(new Color(.93f, .92f, .9f)); var mIris = g.Solid(L.EyeColor); var mPupil = g.Solid(new Color(.02f, .02f, .02f));
        Color cloth = uni ? uniColor : new Color(.3f, .34f, .22f);
        var mCloth = g.Solid(cloth); var mClothDk = g.Solid(cloth * .6f); var mPants = g.Solid(Color.Lerp(cloth, new Color(.16f, .17f, .13f), .6f));
        var mBoot = g.Solid(new Color(.07f, .055f, .045f)); var mMetal = g.Solid(new Color(.18f, .18f, .2f)); var mBelt = g.Solid(new Color(.1f, .07f, .05f));
        var mTeam = g.Solid(uni ? team : cloth);
        m.localPosition = new Vector3(0, 0.1f, 0);
        float sh = fem ? .8f : 1f, hip = fem ? 1.08f : 1f;           // shoulder and hip width

        // legs: thigh, knee, calf, boot
        r.legL = Pivot(m, new Vector3(-.19f * hip, -.35f, 0)); r.legR = Pivot(m, new Vector3(.19f * hip, -.35f, 0));
        foreach (var lg in new[] { r.legL, r.legR })
        {
            Prim(Cap, lg, new Vector3(0, -.2f, 0), new Vector3(.2f * hip, .2f, .21f * hip), mPants);               // thigh
            Prim(S, lg, new Vector3(0, -.4f, .01f), new Vector3(.15f, .15f, .16f), mPants);                         // knee
            Prim(Cap, lg, new Vector3(0, -.57f, 0), new Vector3(.13f, .17f, .14f), mPants);                        // shin
            Prim(S, lg, new Vector3(0, -.5f, -.035f), new Vector3(.15f, .2f, .16f), mPants);                      // calf muscle
            Prim(PrimitiveType.Cylinder, lg, new Vector3(0, -.71f, 0), new Vector3(.2f, .06f, .2f), mBoot);        // boot shaft
            Prim(Cube, lg, new Vector3(0, -.8f, .08f), new Vector3(.21f, .12f, .4f), mBoot);                       // foot
            Prim(S, lg, new Vector3(0, -.79f, .27f), new Vector3(.21f, .12f, .16f), mBoot);                        // toe
        }
        // pelvis, waist, chest, shoulders, neck: a V-shaped man or a more hourglass woman
        Prim(S, m, new Vector3(0, -.2f, 0), new Vector3(.54f * hip, .36f, .38f), mPants);                          // hips
        Prim(S, m, new Vector3(0, .05f, 0), new Vector3((fem ? .38f : .46f), .46f, .34f), mCloth);                 // waist
        Prim(Cube, m, new Vector3(0, -.05f, 0), new Vector3((fem ? .4f : .47f), .06f, .34f), mBelt);               // belt
        Prim(S, m, new Vector3(0, .32f, 0), new Vector3((fem ? .52f : .64f) * (fem ? 1f : sh), .6f, .4f), mCloth);     // rib cage
        Prim(S, m, new Vector3(0, .5f, -.01f), new Vector3((fem ? .58f : .74f) * (fem ? 1f : sh), .3f, .36f), mCloth);   // shoulder line
        if (!fem) { foreach (int s in new[] { -1, 1 }) Prim(S, m, new Vector3(s * .12f, .39f, .15f), new Vector3(.22f, .17f, .13f), mCloth); }   // pectorals
        else { foreach (int s in new[] { -1, 1 }) Prim(S, m, new Vector3(s * .1f, .35f, .15f), new Vector3(.19f, .17f, .15f), mCloth); }       // bust
        if (!fem) Prim(Cube, m, new Vector3(0, .26f, .185f), new Vector3(.34f, .22f, .05f), mClothDk);                // chest rig
        Prim(PrimitiveType.Cylinder, m, new Vector3(0, .72f, 0), new Vector3(.14f, .1f, .14f), mSkinDk);           // neck
        foreach (int s in new[] { -1, 1 }) Prim(Cap, m, new Vector3(s * .07f, .66f, -.01f), new Vector3(.1f, .09f, .1f), mCloth, new Vector3(0, 0, s * -35f));   // trapezius
        // head and face
        Face(g, m, L, mSkin, mSkinDk, mLip, mHair, mWhite, mIris, mPupil);
        if (uni && cls <= 4) Prim(S, m, new Vector3(0, 1.1f, -.01f), new Vector3(.6f, .34f, .62f), mTeam);       // helmet in the team colour
        // arms: shoulder, upper arm, elbow joint, bare forearm and a hand. The arms are posed each frame so the hands meet the rifle (see CreatureRig.HoldRifle).
        float ax = (fem ? .42f : .52f);
        r.armL = Pivot(m, new Vector3(-ax, .55f, 0)); r.armR = Pivot(m, new Vector3(ax, .55f, 0));
        foreach (int s in new[] { -1, 1 }) Prim(S, m, new Vector3(s * (ax - .02f), .56f, 0), Vector3.one * (uni ? (fem ? .21f : .25f) : (fem ? .19f : .23f)), uni ? mTeam : mCloth);   // shoulder cap (team colour)
        foreach (var arm in new[] { r.armL, r.armR })
        {
            float t = fem ? .85f : 1f; bool left = arm == r.armL;
            Prim(Cap, arm, new Vector3(0, -.19f, 0), new Vector3(.13f * t, .19f, .13f * t), mCloth);                // upper arm
            Prim(S, arm, new Vector3(0, -.38f, 0), new Vector3(.12f * t, .12f, .12f * t), mCloth);                // elbow
            var fore = Pivot(arm, new Vector3(0, -.38f, 0));                                                        // the elbow joint
            var hr = Pivot(fore, new Vector3(0, .38f, 0));                                                          // frame in which the forearm and hand are built (arm coordinates)
            Prim(Cap, hr, new Vector3(0, -.55f, 0), new Vector3(.11f * t, .17f, .11f * t), mSkin);                  // forearm (sleeve rolled up)
            Prim(Cap, hr, new Vector3(0, -.46f, 0), new Vector3(.16f * t, .06f, .16f * t), mCloth);                 // rolled cuff
            Hand(hr, left ? -1 : 1, mSkin, mSkinDk, t);
            if (left) r.foreL = fore; else r.foreR = fore;
        }
        // the rifle: held at the shoulder, right hand on the grip, left hand under the handguard
        var mWood = g.Solid(new Color(.3f, .19f, .1f));
        r.rifle = Pivot(m, new Vector3(fem ? .09f : .11f, .45f, .2f));
        Prim(Cube, r.rifle, new Vector3(0, 0, .12f), new Vector3(.07f, .1f, .5f), mMetal);                           // receiver
        Prim(Cube, r.rifle, new Vector3(0, -.01f, -.22f), new Vector3(.065f, .13f, .3f), mWood);                      // stock, against the shoulder
        Prim(Cube, r.rifle, new Vector3(0, -.01f, .5f), new Vector3(.075f, .08f, .34f), mWood);                       // handguard
        Prim(PrimitiveType.Cylinder, r.rifle, new Vector3(0, .015f, .82f), new Vector3(.035f, .2f, .035f), mMetal, new Vector3(90, 0, 0));   // barrel
        Prim(Cube, r.rifle, new Vector3(0, -.13f, .2f), new Vector3(.05f, .17f, .08f), mMetal, new Vector3(-12, 0, 0));      // magazine
        Prim(Cube, r.rifle, new Vector3(0, -.09f, -.04f), new Vector3(.045f, .12f, .05f), mMetal, new Vector3(15, 0, 0));    // pistol grip
        Prim(Cube, r.rifle, new Vector3(0, .075f, .1f), new Vector3(.03f, .05f, .12f), mMetal);                       // sight
        r.gripR = Pivot(r.rifle, new Vector3(0, -.08f, -.04f)); r.gripL = Pivot(r.rifle, new Vector3(0, -.06f, .46f)); r.muzzle = Pivot(r.rifle, new Vector3(0, .015f, 1.05f));
        if (uni) Uniform(g, m, cls, team, uniColor, false);
    }

    // Everything on the head. The head is an egg shape; each feature sits on its surface, so the sliders can reshape the face freely.
    static void Face(QuakerGame g, Transform m, QuakerLook L, Material mSkin, Material mSkinDk, Material mLip, Material mHair, Material mWhite, Material mIris, Material mPupil)
    {
        bool fem = L.female == 1;
        float eyeS = L.F(0), eyeSp = L.F(1), brow = L.F(2), nose = L.F(3), lip = L.F(4), mouth = L.F(5), chin = L.F(6), jaw = L.F(7), fore = L.F(8), cheek = L.F(9);
        float rx = .25f * (fem ? .94f : 1f), ry = .28f + fore * .035f, rz = .27f; var c = new Vector3(0, 1.0f + fore * .01f, .02f);
        System.Func<float, float, float> Zs = (dx, dy) => c.z + rz * Mathf.Sqrt(Mathf.Max(0f, 1f - (dx / rx) * (dx / rx) - (dy / ry) * (dy / ry)));
        Prim(S, m, c, new Vector3(rx * 2, ry * 2, rz * 2), mSkin);                                                                   // skull
        // jaw and chin (lower face)
        float jawW = .3f + jaw * .06f + (fem ? -.03f : .02f);
        Prim(S, m, new Vector3(0, c.y - .16f, c.z + .03f), new Vector3(jawW, .22f, .4f), mSkin);
        float chinY = c.y - .27f - chin * .03f;
        Prim(S, m, new Vector3(0, chinY + .02f, c.z + .15f), new Vector3(.12f + jaw * .02f, .09f + chin * .025f, .1f), mSkin);
        // cheeks
        float ck = .07f + cheek * .02f;
        foreach (int s in new[] { -1, 1 }) Prim(S, m, new Vector3(s * .13f, c.y - .075f, Zs(.13f, -.075f) - .03f), new Vector3(ck * 2f, ck * 1.5f, ck * 1.3f), mSkin);
        // ears
        foreach (int s in new[] { -1, 1 }) Prim(S, m, new Vector3(s * (rx - .005f), c.y - .02f, c.z - .01f), new Vector3(.05f, .12f, .08f), mSkinDk);
        // eyes
        float ex = .095f + eyeSp * .02f, ey = c.y + .04f, es = .07f + eyeS * .015f;
        foreach (int s in new[] { -1, 1 })
        {
            float z = Zs(ex, .04f);
            Prim(S, m, new Vector3(s * ex, ey, z - .004f), new Vector3(es * 1.5f, es * (fem ? 1.0f : .85f), .04f), mWhite);
            Prim(S, m, new Vector3(s * ex, ey, z + .008f), new Vector3(es * .85f, es * .85f, .03f), mIris);
            Prim(S, m, new Vector3(s * ex, ey, z + .016f), new Vector3(es * .4f, es * .4f, .025f), mPupil);
            Prim(Cube, m, new Vector3(s * ex, ey + .06f + brow * .02f + es * .3f, Zs(ex, .1f + brow * .02f) + .002f), new Vector3(es * 1.9f, fem ? .014f : .022f, .03f), mHair, new Vector3(0, 0, s * (fem ? -6f : 4f)));
        }
        // nose
        float ns = .05f + nose * .014f;
        Prim(S, m, new Vector3(0, c.y - .03f, Zs(0, -.03f) + .005f), new Vector3(ns * .8f, ns * 1.5f, ns * 1.3f), mSkinDk);
        Prim(S, m, new Vector3(0, c.y - .065f, Zs(0, -.065f) + .01f), new Vector3(ns * 1.3f, ns * .9f, ns * 1.1f), mSkinDk);
        // lips
        float ly = c.y - .135f, lw = .13f + mouth * .035f, lt = .028f + lip * .014f;
        Prim(S, m, new Vector3(0, ly + .008f, Zs(0, -.127f) + .003f), new Vector3(lw, lt * .8f, .04f), mLip);
        Prim(S, m, new Vector3(0, ly - .014f - lip * .004f, Zs(0, -.15f) + .003f), new Vector3(lw * .92f, lt * 1.1f, .045f), mLip);
        // hair
        Hair(m, L, c, rx, ry, rz, mHair);
    }

    static void Hair(Transform m, QuakerLook L, Vector3 c, float rx, float ry, float rz, Material mHair)
    {
        float top = c.y + ry * .5f;
        switch (L.hairStyle)
        {
            case 0: Prim(S, m, new Vector3(0, top, c.z - .015f), new Vector3(rx * 2.06f, ry * 1.5f, rz * 1.98f), mHair); break;                            // buzz cut: a thin skin-tight cap
            case 1: Prim(S, m, new Vector3(0, top + .015f, c.z - .02f), new Vector3(rx * 2.14f, ry * 1.5f, rz * 2.06f), mHair); break;
            case 2:
                Prim(S, m, new Vector3(0, top + .02f, c.z - .02f), new Vector3(rx * 2.16f, ry * 1.5f, rz * 2.08f), mHair);
                Prim(S, m, new Vector3(.1f, top + .1f, c.z + .1f), new Vector3(rx * 1.2f, ry * .6f, rz * 1.0f), mHair); break;
            case 3:
                Prim(S, m, new Vector3(0, top + .02f, c.z - .02f), new Vector3(rx * 2.18f, ry * 1.5f, rz * 2.1f), mHair);
                Prim(Cap, m, new Vector3(0, c.y - .22f, c.z - .16f), new Vector3(rx * 2.0f, .46f, rz * 1.0f), mHair);                                       // hangs down behind the head and on to the shoulders
                foreach (int s in new[] { -1, 1 }) Prim(Cap, m, new Vector3(s * (rx + .005f), c.y - .12f, c.z - .02f), new Vector3(.08f, .3f, .14f), mHair); break;
            case 4:
                Prim(S, m, new Vector3(0, top + .02f, c.z - .02f), new Vector3(rx * 2.16f, ry * 1.5f, rz * 2.08f), mHair);
                Prim(Cap, m, new Vector3(0, c.y - .05f, c.z - .3f), new Vector3(.1f, .3f, .1f), mHair, new Vector3(25f, 0, 0)); break;                          // ponytail
            default:
                Prim(S, m, new Vector3(0, top + .02f, c.z - .02f), new Vector3(rx * 2.16f, ry * 1.5f, rz * 2.08f), mHair);
                Prim(S, m, new Vector3(0, c.y + ry * .95f, c.z - .1f), Vector3.one * .17f, mHair); break;                                                     // bun
        }
    }
}

public static partial class CreatureBuilder
{
    // A hand: palm, back of the hand, four fingers of three joints each (curled round the rifle) and a thumb of two. Built along the arm's -y axis.
    static void Hand(Transform arm, int side, Material mSkin, Material mDk, float t)
    {
        Prim(S, arm, new Vector3(0, -.79f, .01f), new Vector3(.115f * t, .13f, .06f), mSkin);                         // palm and back of the hand
        Prim(S, arm, new Vector3(0, -.74f, .0f), new Vector3(.085f * t, .06f, .07f), mSkin);                          // heel of the hand
        float[] fx = { -.036f, -.012f, .012f, .036f }, fl = { .8f, 1f, .95f, .75f };                                  // little, ring, middle, index (side-dependent order): length factors
        for (int i = 0; i < 4; i++)
        {
            float x = fx[i] * t, L = fl[side < 0 ? i : 3 - i];
            float y = -.855f;
            var p = Pivot(arm, new Vector3(x, y, .015f));
            Prim(Cap, p, new Vector3(0, -.03f * L, .005f), new Vector3(.027f, .03f * L, .027f), mSkin);                  // proximal
            var p2 = Pivot(p, new Vector3(0, -.062f * L, .008f)); p2.localEulerAngles = new Vector3(-38f, 0, 0);
            Prim(Cap, p2, new Vector3(0, -.025f * L, 0), new Vector3(.024f, .025f * L, .024f), mSkin);                    // middle
            var p3 = Pivot(p2, new Vector3(0, -.052f * L, 0)); p3.localEulerAngles = new Vector3(-45f, 0, 0);
            Prim(Cap, p3, new Vector3(0, -.02f * L, 0), new Vector3(.021f, .02f * L, .021f), mSkin);                      // tip
            Prim(S, p, new Vector3(0, 0, 0), Vector3.one * .03f, mDk);                                                     // knuckle
        }
        var th = Pivot(arm, new Vector3(.055f * side * t, -.77f, .035f)); th.localEulerAngles = new Vector3(-20f, 0, side * -40f);
        Prim(Cap, th, new Vector3(0, -.03f, 0), new Vector3(.03f, .035f, .03f), mSkin);                                   // thumb base
        var th2 = Pivot(th, new Vector3(0, -.065f, 0)); th2.localEulerAngles = new Vector3(-30f, 0, 0);
        Prim(Cap, th2, new Vector3(0, -.025f, 0), new Vector3(.026f, .027f, .026f), mSkin);                               // thumb tip
    }
}
