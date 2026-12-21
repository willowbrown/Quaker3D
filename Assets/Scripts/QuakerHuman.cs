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

        // legs
        r.legL = Pivot(m, new Vector3(-.2f * hip, -.35f, 0)); r.legR = Pivot(m, new Vector3(.2f * hip, -.35f, 0));
        foreach (var lg in new[] { r.legL, r.legR })
        {
            Prim(Cap, lg, new Vector3(0, -.4f, 0), new Vector3(.27f * hip, .42f, .27f), mPants);
            Prim(Cube, lg, new Vector3(0, -.78f, .08f), new Vector3(.27f, .15f, .44f), mBoot);
            Prim(S, lg, new Vector3(0, -.7f, 0), new Vector3(.29f, .22f, .29f), mBoot);
        }
        // pelvis, belt, torso, neck
        Prim(S, m, new Vector3(0, -.24f, 0), new Vector3(.62f * hip, .34f, .42f), mPants);
        Prim(Cube, m, new Vector3(0, -.06f, 0), new Vector3(.58f * (fem ? .92f : 1f), .07f, .41f), mBelt);
        Prim(S, m, new Vector3(0, .24f, 0), new Vector3(.6f * sh, .86f, .38f), mCloth);
        Prim(S, m, new Vector3(0, .5f, .0f), new Vector3(.74f * sh, .36f, .42f), mCloth);
        if (!fem) Prim(Cube, m, new Vector3(0, .3f, .22f), new Vector3(.4f, .3f, .06f), mClothDk);         // chest rig
        else { Prim(S, m, new Vector3(-.11f, .38f, .17f), new Vector3(.2f, .19f, .16f), mCloth); Prim(S, m, new Vector3(.11f, .38f, .17f), new Vector3(.2f, .19f, .16f), mCloth); }
        Prim(PrimitiveType.Cylinder, m, new Vector3(0, .78f, 0), new Vector3(.17f, .09f, .17f), mSkinDk);
        // head and face
        Face(g, m, L, mSkin, mSkinDk, mLip, mHair, mWhite, mIris, mPupil);
        if (uni && cls <= 4) Prim(S, m, new Vector3(0, 1.1f, -.01f), new Vector3(.6f, .34f, .62f), mTeam);       // helmet in the team colour
        // arms
        float ax = (fem ? .46f : .55f);
        r.armL = Pivot(m, new Vector3(-ax, .55f, 0)); r.armR = Pivot(m, new Vector3(ax, .55f, 0));
        Prim(S, m, new Vector3(-ax + .06f, .6f, 0), Vector3.one * (uni ? .27f : .24f), uni ? mTeam : mCloth);
        Prim(S, m, new Vector3(ax - .06f, .6f, 0), Vector3.one * (uni ? .27f : .24f), uni ? mTeam : mCloth);
        foreach (var arm in new[] { r.armL, r.armR })
        {
            Prim(Cap, arm, new Vector3(0, -.32f, 0), new Vector3(.2f, .32f, .2f), mCloth);
            Prim(Cap, arm, new Vector3(0, -.62f, 0), new Vector3(.16f, .12f, .16f), mSkin);               // bare forearm
            Prim(S, arm, new Vector3(0, -.8f, .02f), Vector3.one * .19f, mSkin);                           // hand
        }
        Prim(Cube, r.armR, new Vector3(0, -.8f, .02f), new Vector3(.1f, .8f, .12f), mMetal);               // rifle along the arm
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
