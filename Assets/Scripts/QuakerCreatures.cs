using UnityEngine;

public enum CreatureType { Grunt, Hound, Floater, Boss, Soldier, Undead }

// Animates a creature built by CreatureBuilder. Works on host and clients alike: it derives walking speed
// from how the transform moves and "attacking" from how close a living player is.
public class CreatureRig : MonoBehaviour
{
    public QuakerGame game; public CreatureType type;
    public Transform model, armL, armR, legL, legR, jaw, tail;
    static readonly bool forceAim = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-charaim") >= 0;
    public float lastShot = -99f, raise;                                   // time of the last shot and how far the rifle is raised to the cheek (0 low ready, 1 aiming)
    public Transform foreL, foreR, rifle, gripL, gripR, muzzle;      // soldiers: elbow joints and the rifle with the places the hands go
    public Transform[] legs4;
    public Renderer[] renders; public Material[] orig;
    public Color gibColor = Color.red;
    public float attackRange = 3.4f;
    public float aimPitch;                       // soldiers only
    public int stance; float stK;                // soldiers only: 0 stand, 1 sit, 2 prone (stK eases toward it)
    Vector3 lastPos, modelBase; float phase, speed, seed; bool attacking, init;

    float P(float stand, float sit, float prone) => stK <= 1f ? Mathf.Lerp(stand, sit, stK) : Mathf.Lerp(sit, prone, stK - 1f);

    // Sitting: legs straight out in front, body low. Prone: lying face down along the ground, rifle still aimed where you look.
    void PoseStance(float sw)
    {
        float sc = model.localScale.y;
        float tilt = P(0f, 0f, 90f);
        model.localPosition = new Vector3(modelBase.x, P(modelBase.y, -.98f + .4f * sc, -1f + .32f * sc), modelBase.z);
        model.localRotation = Quaternion.Euler(tilt, 0, 0);
        legL.localRotation = Quaternion.Euler(P(sw, -88f, sw * .3f), 0, P(0f, 8f, 4f)); legR.localRotation = Quaternion.Euler(P(-sw, -88f, -sw * .3f), 0, P(0f, -8f, -4f));
        armR.localRotation = Quaternion.Euler(-90f + aimPitch - tilt, 0, 0);
        armL.localRotation = Quaternion.Euler(-70f + aimPitch - tilt, 0, 15f);
    }

    // A soldier holds the rifle the way a real one does: stock in the shoulder, right hand on the grip, left hand under the handguard, elbows bent and tucked in.
    // The rifle points where the soldier aims; each arm is solved as two bones (upper arm .38 long, forearm to the palm .41) reaching for its grip.
    void HoldRifle()
    {
        float tilt = P(0f, 0f, 90f);
        raise = Mathf.MoveTowards(raise, (Time.time - lastShot < 2.5f || forceAim) ? 1f : 0f, Time.deltaTime * 5f);
        rifle.localPosition = Vector3.Lerp(new Vector3(.13f, .36f, .24f), new Vector3(.04f, .73f, .2f), raise);                 // low ready, then stock to the shoulder with the sights at eye level
        rifle.localRotation = Quaternion.Euler(Mathf.Lerp(32f, aimPitch, raise) - tilt, 0, 0);
        Reach(armL, foreL, gripL, -1); Reach(armR, foreR, gripR, 1);
    }
    void Reach(Transform sh, Transform fore, Transform tgt, int side)
    {
        float sc = model.lossyScale.y, a = .38f * sc, b = .41f * sc;
        Vector3 S = sh.position, d = tgt.position - S; float L = Mathf.Clamp(d.magnitude, Mathf.Abs(a - b) + .02f, a + b - .005f); Vector3 u = d.sqrMagnitude > 1e-6f ? d.normalized : Vector3.forward;
        float cosT = Mathf.Clamp((a * a + L * L - b * b) / (2f * a * L), -1f, 1f), sinT = Mathf.Sqrt(1f - cosT * cosT);
        Vector3 pole = model.TransformDirection(new Vector3(side * .7f, -1f, -.25f)); Vector3 pp = pole - u * Vector3.Dot(pole, u); pp = pp.sqrMagnitude > 1e-6f ? pp.normalized : Vector3.down;
        Vector3 E = S + u * (a * cosT) + pp * (a * sinT), T = S + u * L;
        sh.rotation = DownAlong(E - S, model.forward); fore.rotation = DownAlong(T - E, model.forward);
    }
    static Quaternion DownAlong(Vector3 dir, Vector3 fwd)           // a rotation whose local -y points along dir
    {
        Vector3 y = -dir.normalized; Vector3 z = fwd - y * Vector3.Dot(fwd, y); if (z.sqrMagnitude < 1e-5f) z = Vector3.right; return Quaternion.LookRotation(z.normalized, y);
    }

    public void SetFlash(bool on)
    {
        if (renders == null) return;
        var white = on ? game.Solid(Color.white) : null;
        for (int i = 0; i < renders.Length; i++) if (renders[i]) renders[i].sharedMaterial = on ? white : orig[i];
    }

    bool NearPlayer()
    {
        foreach (var p in game.players.Values)
        {
            if (!p.alive) continue;
            Vector3 d = p.pos - transform.position;
            if (Mathf.Abs(d.y) < 2.5f && new Vector2(d.x, d.z).magnitude < attackRange) return true;
        }
        return false;
    }

    void Update()
    {
        if (game == null || model == null) return;
        if (!init) { init = true; lastPos = transform.position; modelBase = model.localPosition; seed = Random.value * 10f; }
        Vector3 d = transform.position - lastPos; d.y = 0; lastPos = transform.position;
        float sp = Time.deltaTime > 0 ? d.magnitude / Time.deltaTime : 0; if (sp > 30) sp = 0;
        speed = Mathf.Lerp(speed, sp, Time.deltaTime * 8f);
        phase += speed * Time.deltaTime * (type == CreatureType.Hound ? 2.4f : 1.7f);
        float amp = Mathf.Clamp01(speed / 2.5f), t = Time.time + seed;
        attacking = type != CreatureType.Soldier && NearPlayer();

        switch (type)
        {
            case CreatureType.Grunt:
            case CreatureType.Boss:
            case CreatureType.Soldier:
            case CreatureType.Undead:
                {
                    float sw = Mathf.Sin(phase) * 45f * amp;
                    legL.localRotation = Quaternion.Euler(sw, 0, 0); legR.localRotation = Quaternion.Euler(-sw, 0, 0);
                    if (type == CreatureType.Soldier || type == CreatureType.Undead)
                    {
                        armR.localRotation = Quaternion.Euler(-90f + aimPitch, 0, 0);
                        armL.localRotation = Quaternion.Euler(-70f + aimPitch, 0, 15f);
                    }
                    else if (type == CreatureType.Undead)
                    {
                        float a = (attacking ? -85f : -62f) + Mathf.Sin(t * (attacking ? 9f : 2.2f)) * (attacking ? 22f : 10f);       // arms reaching out, swaying
                        armL.localRotation = Quaternion.Euler(a, 0, 6f); armR.localRotation = Quaternion.Euler(a + Mathf.Sin(t * 1.7f) * 14f, 0, -6f);
                    }
                    else if (attacking)
                    {
                        float a = -75f + Mathf.Sin(t * 10f) * 35f;
                        armL.localRotation = Quaternion.Euler(a, 0, 0); armR.localRotation = Quaternion.Euler(-a - 150f, 0, 0);
                    }
                    else { armL.localRotation = Quaternion.Euler(-sw * .8f, 0, 0); armR.localRotation = Quaternion.Euler(sw * .8f, 0, 0); }
                    model.localPosition = modelBase + Vector3.up * Mathf.Abs(Mathf.Sin(phase)) * .07f * amp;
                    model.localRotation = Quaternion.Euler(amp * 8f + (attacking ? 12f : 0), 0, 0);
                    stK = Mathf.MoveTowards(stK, type == CreatureType.Soldier ? stance : 0, Time.deltaTime * 4f);
                    if (stK > .01f) PoseStance(sw);
                    if (rifle != null) HoldRifle();
                    break;
                }
            case CreatureType.Hound:
                {
                    float s = Mathf.Sin(phase) * 40f * amp;
                    if (legs4 != null && legs4.Length == 4)
                    {
                        legs4[0].localRotation = Quaternion.Euler(s, 0, 0); legs4[1].localRotation = Quaternion.Euler(-s, 0, 0);
                        legs4[2].localRotation = Quaternion.Euler(-s, 0, 0); legs4[3].localRotation = Quaternion.Euler(s, 0, 0);
                    }
                    if (tail) tail.localRotation = Quaternion.Euler(-30f, Mathf.Sin(t * 6f) * 30f, 0);
                    if (jaw) jaw.localRotation = Quaternion.Euler(attacking ? 22f + Mathf.Sin(t * 12f) * 14f : 3f, 0, 0);
                    model.localPosition = modelBase + Vector3.up * Mathf.Abs(Mathf.Sin(phase * 2f)) * .06f * amp;
                    model.localRotation = Quaternion.Euler(attacking ? -8f : 0, 0, 0);
                    break;
                }
            case CreatureType.Floater:
                {
                    model.localPosition = modelBase + Vector3.up * Mathf.Sin(t * 2f) * .2f;
                    model.localRotation = Quaternion.Euler(amp * 12f, 0, Mathf.Sin(t * 1.3f) * 4f);
                    if (jaw) jaw.localRotation = Quaternion.Euler(attacking ? 28f + Mathf.Sin(t * 11f) * 12f : 6f, 0, 0);
                    break;
                }
        }
    }
}

// Builds creatures out of real 3D parts: spheres, capsules, boxes and a procedural cone mesh for
// horns, claws, teeth and spikes.
public static partial class CreatureBuilder
{
    static Mesh cone;
    public static Mesh Cone()
    {
        if (cone) return cone;
        const int n = 14;
        var v = new System.Collections.Generic.List<Vector3>(); var tri = new System.Collections.Generic.List<int>();
        Vector3 apex = new Vector3(0, 1, 0), c = Vector3.zero;
        for (int i = 0; i < n; i++)
        {
            float a0 = i * Mathf.PI * 2 / n, a1 = (i + 1) * Mathf.PI * 2 / n;
            Vector3 b0 = new Vector3(Mathf.Cos(a0) * .5f, 0, Mathf.Sin(a0) * .5f), b1 = new Vector3(Mathf.Cos(a1) * .5f, 0, Mathf.Sin(a1) * .5f);
            int k = v.Count; v.Add(b0); v.Add(apex); v.Add(b1); tri.Add(k); tri.Add(k + 1); tri.Add(k + 2);       // side
            k = v.Count; v.Add(c); v.Add(b0); v.Add(b1); tri.Add(k); tri.Add(k + 1); tri.Add(k + 2);             // base
        }
        cone = new Mesh { name = "Cone" };
        cone.SetVertices(v); cone.SetTriangles(tri, 0); cone.RecalculateNormals(); cone.RecalculateBounds();
        return cone;
    }

    static GameObject Prim(PrimitiveType t, Transform parent, Vector3 pos, Vector3 scale, Material m, Vector3 euler = default)
    {
        var g = GameObject.CreatePrimitive(t);
        Object.DestroyImmediate(g.GetComponent<Collider>());
        g.transform.SetParent(parent, false);
        g.transform.localPosition = pos; g.transform.localScale = scale; g.transform.localEulerAngles = euler;
        g.GetComponent<Renderer>().sharedMaterial = m;
        return g;
    }

    static GameObject ConeP(Transform parent, Vector3 pos, Vector3 euler, float radius, float height, Material m)
    {
        var g = new GameObject("cone");
        g.AddComponent<MeshFilter>().sharedMesh = Cone(); g.AddComponent<MeshRenderer>().sharedMaterial = m;
        g.transform.SetParent(parent, false);
        g.transform.localPosition = pos; g.transform.localEulerAngles = euler; g.transform.localScale = new Vector3(radius * 2, height, radius * 2);
        return g;
    }

    static Transform Pivot(Transform parent, Vector3 pos)
    {
        var g = new GameObject("pivot"); g.transform.SetParent(parent, false); g.transform.localPosition = pos; return g.transform;
    }

    const PrimitiveType S = PrimitiveType.Sphere, Cap = PrimitiveType.Capsule, Cube = PrimitiveType.Cube;

    public static CreatureRig Build(QuakerGame game, CreatureType type, Transform root, Color skin, float scale, int cls = -1, Color team = default, QuakerLook look = null)
    {
        var rig = root.gameObject.AddComponent<CreatureRig>();
        rig.game = game; rig.type = type; rig.gibColor = skin;
        var model = new GameObject("model").transform;
        model.SetParent(root, false); model.localScale = Vector3.one * scale;
        rig.model = model;

        if (type == CreatureType.Hound) Hound(game, rig, model, skin);
        else if (type == CreatureType.Floater) Floater(game, rig, model, skin);
        else if (type == CreatureType.Soldier) HumanSoldier(game, rig, model, look ?? QuakerLook.Random(Random.Range(1, 100000)), skin, cls, team);
        else Humanoid(game, rig, model, type, skin, cls, team);

        rig.attackRange = type == CreatureType.Boss ? 4.6f : type == CreatureType.Hound ? 3.2f : 3.4f;
        rig.renders = root.GetComponentsInChildren<Renderer>();
        rig.orig = new Material[rig.renders.Length];
        for (int i = 0; i < rig.renders.Length; i++) rig.orig[i] = rig.renders[i].sharedMaterial;
        return rig;
    }

    // One body colour per Team Battle class (the team shows on the helmet, shoulder pads and a band round the head).
    public static readonly Color[] ClassColors =
    {
        new Color(.55f, .85f, .2f),   // 0 Runner: lime
        new Color(.72f, .62f, .38f),  // 1 Trooper: khaki
        new Color(.95f, .5f, .1f),    // 2 Burner: orange
        new Color(.58f, .32f, .72f),  // 3 Bomber: purple
        new Color(.34f, .36f, .42f),  // 4 Tank: steel grey
        new Color(.95f, .8f, .15f),   // 5 Builder: yellow
        new Color(.96f, .96f, .96f),  // 6 Healer: white
        new Color(.18f, .5f, .26f),   // 7 Marksman: forest green
        new Color(.2f, .2f, .27f),    // 8 Infiltrator: near black
    };

    // The extras that make each class look like its job.
    static void Uniform(QuakerGame g, Transform m, int cls, Color team, Color c, bool band = true)
    {
        var mTeam = g.Solid(team); var mC = g.Solid(c); var mDk = g.Solid(c * .55f); var mWhite = g.Solid(Color.white);
        var mBlack = g.Solid(new Color(.09f, .09f, .11f)); var mMetal = g.Solid(new Color(.2f, .2f, .23f)); var mRed = g.Solid(new Color(.9f, .1f, .1f));
        if (band) Prim(PrimitiveType.Cylinder, m, new Vector3(0, 1.0f, .02f), new Vector3(.63f, .035f, .63f), mTeam);          // team band round the head
        switch (cls)
        {
            case 0:     // Runner: racing stripe and a light kit
                Prim(Cube, m, new Vector3(0, .28f, .3f), new Vector3(.1f, .78f, .03f), mWhite);
                Prim(Cube, m, new Vector3(0, -.02f, .0f), new Vector3(.62f, .07f, .42f), mWhite);
                break;
            case 1:     // Trooper: helmet cover and ammo pouches
                Prim(S, m, new Vector3(0, 1.08f, 0), new Vector3(.62f, .3f, .62f), mDk);
                Prim(Cube, m, new Vector3(-.28f, -.04f, .27f), new Vector3(.2f, .16f, .1f), mDk); Prim(Cube, m, new Vector3(.28f, -.04f, .27f), new Vector3(.2f, .16f, .1f), mDk);
                break;
            case 2:     // Burner: gas mask and fuel tanks
                Prim(Cube, m, new Vector3(0, .9f, .28f), new Vector3(.26f, .2f, .12f), mBlack);
                foreach (float sx in new[] { -.2f, .2f }) { Prim(PrimitiveType.Cylinder, m, new Vector3(sx, .35f, -.4f), new Vector3(.22f, .4f, .22f), mMetal); Prim(S, m, new Vector3(sx, .78f, -.4f), Vector3.one * .2f, mC); }
                break;
            case 3:     // Bomber: rocket on the back and a bandolier
                Prim(PrimitiveType.Cylinder, m, new Vector3(0, .42f, -.38f), new Vector3(.2f, .55f, .2f), mMetal);
                ConeP(m, new Vector3(0, 1.02f, -.38f), Vector3.zero, .1f, .26f, mRed);
                Prim(Cube, m, new Vector3(0, .3f, .3f), new Vector3(.1f, 1.0f, .05f), mDk, new Vector3(0, 0, 35f));
                break;
            case 4:     // Tank: heavy plates
                Prim(Cube, m, new Vector3(-.68f, .74f, 0), new Vector3(.34f, .22f, .56f), mMetal); Prim(Cube, m, new Vector3(.68f, .74f, 0), new Vector3(.34f, .22f, .56f), mMetal);
                Prim(Cube, m, new Vector3(0, .26f, .3f), new Vector3(.8f, .64f, .1f), mMetal);
                Prim(Cube, m, new Vector3(0, -.12f, .27f), new Vector3(.66f, .2f, .1f), mMetal);
                break;
            case 5:     // Builder: yellow hard hat, tool belt, backpack
                Prim(S, m, new Vector3(0, 1.1f, 0), new Vector3(.64f, .34f, .66f), mC);
                Prim(PrimitiveType.Cylinder, m, new Vector3(0, 1.04f, .04f), new Vector3(.76f, .025f, .76f), mC);
                Prim(Cube, m, new Vector3(.4f, -.14f, 0), new Vector3(.1f, .4f, .1f), mMetal);
                Prim(Cube, m, new Vector3(0, .3f, -.34f), new Vector3(.5f, .55f, .22f), mDk);
                break;
            case 6:     // Healer: white cap, red cross front and back, medic pack
                Prim(S, m, new Vector3(0, 1.1f, 0), new Vector3(.62f, .28f, .62f), mWhite);
                Prim(Cube, m, new Vector3(0, .34f, .31f), new Vector3(.36f, .1f, .04f), mRed); Prim(Cube, m, new Vector3(0, .34f, .31f), new Vector3(.1f, .36f, .04f), mRed);
                Prim(Cube, m, new Vector3(0, .3f, -.34f), new Vector3(.55f, .6f, .24f), mWhite);
                Prim(Cube, m, new Vector3(0, .32f, -.465f), new Vector3(.3f, .08f, .03f), mRed); Prim(Cube, m, new Vector3(0, .32f, -.465f), new Vector3(.08f, .3f, .03f), mRed);
                break;
            case 7:     // Marksman: wide-brimmed hat and a leafy ghillie cape
                Prim(PrimitiveType.Cylinder, m, new Vector3(0, 1.14f, 0), new Vector3(.9f, .02f, .9f), mDk);
                Prim(S, m, new Vector3(0, 1.22f, 0), new Vector3(.5f, .3f, .5f), mDk);
                for (int i = 0; i < 7; i++) Prim(Cube, m, new Vector3(-.5f + i * .17f, .62f - (i % 2) * .06f, -.1f), new Vector3(.12f, .2f, .34f), i % 2 == 0 ? mDk : mC, new Vector3(0, 0, (i - 3) * 6f));
                break;
            case 8:     // Infiltrator: black hood, scarf and a red visor
                Prim(S, m, new Vector3(0, 1.0f, 0), new Vector3(.62f, .62f, .64f), mBlack);
                Prim(Cube, m, new Vector3(0, .98f, .3f), new Vector3(.38f, .1f, .08f), g.Glow(new Color(1f, .2f, .2f)));
                Prim(Cube, m, new Vector3(0, .76f, .12f), new Vector3(.56f, .14f, .46f), mBlack);
                break;
        }
    }

    static void Humanoid(QuakerGame g, CreatureRig r, Transform m, CreatureType type, Color skin, int cls = -1, Color team = default)
    {
        bool uni = type == CreatureType.Soldier && cls >= 0;                 // a Team Battle soldier: class colours and uniform, team colours on the helmet and shoulders
        var mTeam = uni ? g.Solid(team) : null;
        bool soldier = type == CreatureType.Soldier, boss = type == CreatureType.Boss, undead = type == CreatureType.Undead;
        var mCloth = g.Solid(new Color(.22f, .26f, .15f)); var mHelm = g.Solid(new Color(.2f, .24f, .17f)); var mGrey = g.Solid(new Color(.52f, .6f, .5f));
        var mSkin = g.Solid(skin); var mDark = g.Solid(skin * 0.55f); var mLight = g.Solid(Color.Lerp(skin, Color.white, .25f));
        var mBone = g.Solid(new Color(.92f, .87f, .72f)); var mMetal = g.Solid(new Color(.18f, .18f, .2f));
        var mEye = g.Glow(undead ? new Color(.35f, 1f, .2f) : soldier ? new Color(.2f, .9f, 1f) : boss ? new Color(1f, .35f, .05f) : new Color(1f, .9f, .1f));
        m.localPosition = new Vector3(0, 0.1f, 0);

        // legs
        r.legL = Pivot(m, new Vector3(-.22f, -.35f, 0)); r.legR = Pivot(m, new Vector3(.22f, -.35f, 0));
        foreach (var lg in new[] { r.legL, r.legR })
        {
            Prim(Cap, lg, new Vector3(0, -.4f, 0), new Vector3(.3f, .42f, .3f), undead ? mCloth : soldier && !uni ? mMetal : mDark);
            Prim(Cube, lg, new Vector3(0, -.78f, .08f), new Vector3(.32f, .14f, .46f), mDark);
            if (undead) Prim(Cube, lg, new Vector3(0, -.78f, .08f), new Vector3(.34f, .16f, .48f), mMetal);
            if (!soldier && !undead) for (int i = -1; i <= 1; i++) ConeP(lg, new Vector3(i * .1f, -.8f, .3f), new Vector3(90, 0, 0), .035f, .14f, mBone);
        }
        // torso / pelvis
        Prim(Cube, m, new Vector3(0, -.28f, 0), new Vector3(.6f, .25f, .4f), mDark);
        if (undead)
        {
            Prim(Cube, m, new Vector3(0, .25f, 0), new Vector3(.8f, .78f, .46f), mCloth);                         // tattered tunic
            Prim(Cube, m, new Vector3(0, .12f, .0f), new Vector3(.84f, .06f, .5f), mMetal);                       // belt
            for (int i = 0; i < 4; i++) Prim(Cap, m, new Vector3(-.2f, .42f - i * .12f, .24f), new Vector3(.05f, .24f, .05f), mBone, new Vector3(0, 0, 90));   // exposed ribs
            Prim(Cube, m, new Vector3(-.2f, .3f, .235f), new Vector3(.34f, .5f, .03f), mDark);                    // torn-open chest
            Prim(Cube, m, new Vector3(.18f, .3f, .27f), new Vector3(.3f, .45f, .06f), mMetal);                    // scrap of armor plate
        }
        else if (soldier)
        {
            Prim(Cube, m, new Vector3(0, .25f, 0), new Vector3(.85f, .8f, .5f), mSkin);
            Prim(Cube, m, new Vector3(0, .28f, .26f), new Vector3(.6f, .5f, .06f), mMetal);
        }
        else
        {
            Prim(S, m, new Vector3(0, .2f, 0), new Vector3(.9f, 1.0f, .65f), mSkin);
            Prim(S, m, new Vector3(0, -.05f, .12f), new Vector3(.7f, .5f, .5f), mLight);
            for (int i = 0; i < 3; i++) ConeP(m, new Vector3(0, .7f - i * .35f, -.28f - i * .02f), new Vector3(-62, 0, 0), .07f, .32f, mDark);
        }
        // head
        if (undead)
        {
            Prim(S, m, new Vector3(0, .98f, .04f), new Vector3(.5f, .55f, .52f), mGrey);                          // grey, rotting face
            Prim(S, m, new Vector3(0, 1.17f, 0), new Vector3(.64f, .38f, .64f), mHelm);                            // battered helmet
            Prim(Cube, m, new Vector3(0, 1.06f, .03f), new Vector3(.62f, .05f, .6f), mHelm);                       // rim
            Prim(S, m, new Vector3(-.12f, .99f, .25f), new Vector3(.12f, .1f, .08f), mEye);
            Prim(S, m, new Vector3(.12f, .99f, .25f), new Vector3(.1f, .08f, .08f), mEye);
            Prim(Cube, m, new Vector3(0, .83f, .26f), new Vector3(.22f, .09f, .05f), mDark);                       // gaping mouth
            for (int i = -2; i <= 2; i++) ConeP(m, new Vector3(i * .045f, .86f, .285f), new Vector3(180, 0, 0), .018f, .06f, mBone);
        }
        else if (soldier)
        {
            Prim(S, m, new Vector3(0, 1.0f, .02f), new Vector3(.55f, .55f, .58f), uni && cls <= 4 ? mTeam : mMetal);
            Prim(Cube, m, new Vector3(0, .98f, .26f), new Vector3(.42f, .13f, .1f), mEye);
        }
        else
        {
            Prim(S, m, new Vector3(0, .98f, .05f), new Vector3(.52f, .5f, .5f), mSkin);
            Prim(S, m, new Vector3(-.13f, 1.03f, .28f), new Vector3(.12f, .09f, .08f), mEye);
            Prim(S, m, new Vector3(.13f, 1.03f, .28f), new Vector3(.12f, .09f, .08f), mEye);
            for (int i = -2; i <= 2; i++) ConeP(m, new Vector3(i * .07f, .84f, .3f), new Vector3(180, 0, 0), .028f, .09f, mBone);
            ConeP(m, new Vector3(-.2f, 1.2f, 0), new Vector3(0, 0, 25), .07f, boss ? .55f : .4f, mBone);
            ConeP(m, new Vector3(.2f, 1.2f, 0), new Vector3(0, 0, -25), .07f, boss ? .55f : .4f, mBone);
            if (boss)
            {
                ConeP(m, new Vector3(-.28f, 1.1f, -.05f), new Vector3(0, 0, 65), .06f, .38f, mBone);
                ConeP(m, new Vector3(.28f, 1.1f, -.05f), new Vector3(0, 0, -65), .06f, .38f, mBone);
                ConeP(m, new Vector3(-.75f, .85f, 0), new Vector3(0, 0, 50), .1f, .5f, mBone);
                ConeP(m, new Vector3(.75f, .85f, 0), new Vector3(0, 0, -50), .1f, .5f, mBone);
                Prim(S, m, new Vector3(0, .35f, .3f), new Vector3(.28f, .28f, .28f), mEye);
            }
        }
        // arms
        r.armL = Pivot(m, new Vector3(-.55f, .55f, 0)); r.armR = Pivot(m, new Vector3(.55f, .55f, 0));
        Prim(S, m, new Vector3(-.5f, .6f, 0), Vector3.one * (soldier || undead ? .32f : .3f), uni ? mTeam : soldier || undead ? mMetal : mDark);
        Prim(S, m, new Vector3(.5f, .6f, 0), Vector3.one * (soldier || undead ? .32f : .3f), uni ? mTeam : soldier || undead ? mMetal : mDark);
        foreach (var arm in new[] { r.armL, r.armR })
        {
            Prim(Cap, arm, new Vector3(0, -.38f, 0), new Vector3(.2f, .38f, .2f), undead ? mCloth : mSkin);
            Prim(S, arm, new Vector3(0, -.78f, 0), Vector3.one * .22f, undead ? mGrey : mDark);
            if (!soldier && !undead) for (int i = -1; i <= 1; i++) ConeP(arm, new Vector3(i * .07f, -.88f, .05f), new Vector3(180, 0, 0), .03f, .22f, mBone);
        }
        if (soldier) Prim(Cube, r.armR, new Vector3(0, -.8f, 0), new Vector3(.12f, .85f, .16f), mMetal);   // rifle along the arm
        if (uni) Uniform(g, m, cls, team, skin);
        if (undead)                                                                                          // minigun: housing, ammo drum, ring plates and six barrels
        {
            Prim(Cube, r.armR, new Vector3(0, -.62f, 0), new Vector3(.3f, .55f, .3f), mMetal);
            Prim(S, r.armR, new Vector3(.02f, -.55f, -.3f), new Vector3(.4f, .4f, .4f), mDark);
            foreach (float py in new[] { -.92f, -1.4f }) Prim(PrimitiveType.Cylinder, r.armR, new Vector3(0, py, 0), new Vector3(.3f, .02f, .3f), mMetal);
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI / 3f;
                Prim(PrimitiveType.Cylinder, r.armR, new Vector3(Mathf.Cos(a) * .09f, -1.2f, Mathf.Sin(a) * .09f), new Vector3(.045f, .45f, .045f), i % 2 == 0 ? mMetal : mDark);
            }
            Prim(PrimitiveType.Cylinder, r.armR, new Vector3(0, -1.2f, 0), new Vector3(.12f, .45f, .12f), mDark);
            Prim(Cube, r.armL, new Vector3(0, -.8f, .05f), new Vector3(.1f, .1f, .1f), mMetal);
        }    }

    static void Hound(QuakerGame g, CreatureRig r, Transform m, Color skin)
    {
        var mSkin = g.Solid(skin); var mDark = g.Solid(skin * 0.55f); var mLight = g.Solid(Color.Lerp(skin, Color.white, .2f));
        var mBone = g.Solid(new Color(.92f, .87f, .72f)); var mEye = g.Glow(new Color(1f, .15f, .1f));
        m.localPosition = new Vector3(0, -0.1f, 0);
        Prim(Cap, m, new Vector3(0, -.15f, -.05f), new Vector3(.62f, .85f, .62f), mSkin, new Vector3(90, 0, 0));
        Prim(S, m, new Vector3(0, -.05f, .45f), new Vector3(.7f, .7f, .6f), mLight);
        Prim(S, m, new Vector3(0, .02f, .88f), Vector3.one * .5f, mSkin);                   // head
        Prim(Cube, m, new Vector3(0, -.06f, 1.2f), new Vector3(.3f, .2f, .45f), mSkin);     // snout
        Prim(S, m, new Vector3(-.15f, .12f, 1.0f), new Vector3(.1f, .08f, .08f), mEye);
        Prim(S, m, new Vector3(.15f, .12f, 1.0f), new Vector3(.1f, .08f, .08f), mEye);
        ConeP(m, new Vector3(-.17f, .25f, .8f), new Vector3(-15, 0, 15), .07f, .3f, mDark);  // ears
        ConeP(m, new Vector3(.17f, .25f, .8f), new Vector3(-15, 0, -15), .07f, .3f, mDark);
        for (int i = -1; i <= 1; i += 2) ConeP(m, new Vector3(i * .1f, -.14f, 1.33f), new Vector3(180, 0, 0), .025f, .1f, mBone);   // fangs
        r.jaw = Pivot(m, new Vector3(0, -.17f, .98f));
        Prim(Cube, r.jaw, new Vector3(0, -.03f, .2f), new Vector3(.24f, .07f, .38f), mDark);
        for (int i = -1; i <= 1; i += 2) ConeP(r.jaw, new Vector3(i * .08f, 0, .36f), Vector3.zero, .022f, .09f, mBone);
        r.legs4 = new Transform[4]; int k = 0;
        foreach (float z in new[] { .5f, -.45f })
            foreach (float x in new[] { -.28f, .28f })
            {
                var lg = Pivot(m, new Vector3(x, -.3f, z)); r.legs4[k++] = lg;
                Prim(Cap, lg, new Vector3(0, -.35f, 0), new Vector3(.2f, .36f, .2f), mDark);
                Prim(Cube, lg, new Vector3(0, -.7f, .06f), new Vector3(.22f, .1f, .32f), mDark);
                for (int c = -1; c <= 1; c += 2) ConeP(lg, new Vector3(c * .06f, -.7f, .24f), new Vector3(90, 0, 0), .025f, .1f, mBone);
            }
        r.tail = Pivot(m, new Vector3(0, .05f, -.8f));
        ConeP(r.tail, new Vector3(0, 0, 0), new Vector3(-100, 0, 0), .1f, .8f, mDark);
        for (int i = 0; i < 5; i++) ConeP(m, new Vector3(0, .24f, .6f - i * .28f), new Vector3(-12, 0, 0), .06f, .28f, mDark);
    }

    static void Floater(QuakerGame g, CreatureRig r, Transform m, Color skin)
    {
        var mSkin = g.Solid(skin); var mDark = g.Solid(skin * 0.55f); var mBone = g.Solid(new Color(.92f, .87f, .72f));
        var mWhite = g.Solid(new Color(.95f, .95f, .9f)); var mIris = g.Glow(new Color(1f, .1f, .05f)); var mPupil = g.Solid(Color.black);
        m.localPosition = new Vector3(0, 0.35f, 0);
        Prim(S, m, Vector3.zero, new Vector3(1.5f, 1.4f, 1.5f), mSkin);
        Prim(S, m, new Vector3(0, .1f, .55f), new Vector3(.7f, .7f, .55f), mWhite);        // eyeball
        Prim(S, m, new Vector3(0, .1f, .78f), new Vector3(.34f, .34f, .2f), mIris);
        Prim(S, m, new Vector3(0, .1f, .88f), new Vector3(.14f, .22f, .1f), mPupil);
        r.jaw = Pivot(m, new Vector3(0, -.3f, .35f));
        Prim(S, r.jaw, new Vector3(0, -.12f, .15f), new Vector3(1.0f, .25f, .8f), mDark);
        for (int i = -3; i <= 3; i++) ConeP(r.jaw, new Vector3(i * .12f, -.02f, .45f), Vector3.zero, .04f, .2f, mBone);
        for (int i = -3; i <= 3; i++) ConeP(m, new Vector3(i * .1f, -.3f, .6f), new Vector3(180, 0, 0), .03f, .13f, mBone);
        ConeP(m, new Vector3(-.3f, .65f, .1f), new Vector3(0, 0, 20), .1f, .5f, mBone);
        ConeP(m, new Vector3(.3f, .65f, .1f), new Vector3(0, 0, -20), .1f, .5f, mBone);
        for (int i = 0; i < 8; i++)
        {
            var p = Pivot(m, new Vector3(0, .05f, 0)); p.localEulerAngles = new Vector3(0, i * 45f + 22f, 0);
            if (i == 0 || i == 7) continue;                   // keep the face clear
            ConeP(p, new Vector3(0, 0, .72f), new Vector3(90, 0, 0), .09f, .38f, mDark);
        }
        for (int i = 0; i < 4; i++)
        {
            float a = i * Mathf.PI / 2 + .4f;
            Prim(Cap, m, new Vector3(Mathf.Cos(a) * .3f, -.85f, Mathf.Sin(a) * .3f), new Vector3(.12f, .3f, .12f), mDark, new Vector3(Mathf.Sin(a) * 15, 0, Mathf.Cos(a) * 15));
        }
    }
}

// Quick chunks that fly out when a creature dies.
public class Gib : MonoBehaviour
{
    public bool dripsBlood;
    Vector3 vel; float rotSpeed; Vector3 axis; float drip; bool landed;
    void Start() { vel = new Vector3(Random.Range(-4f, 4f), Random.Range(3f, 8f), Random.Range(-4f, 4f)); axis = Random.onUnitSphere; rotSpeed = Random.Range(200f, 700f); Destroy(gameObject, 3f); }
    void Update()
    {
        vel.y -= 20f * Time.deltaTime;
        transform.position += vel * Time.deltaTime;
        if (dripsBlood && !landed && QuakerGame.Instance && (drip -= Time.deltaTime) <= 0) { drip = .07f; QuakerGame.Instance.BloodBurst(transform.position, Vector3.down, 1, 1.2f); }
        if (transform.position.y < 0.15f)
        {
            var p = transform.position; p.y = 0.15f; transform.position = p;
            vel = new Vector3(vel.x * .3f, 0, vel.z * .3f); rotSpeed *= .5f;
            if (!landed && QuakerGame.Instance) { landed = true; QuakerGame.Instance.Splat(new Vector3(p.x, 0, p.z), Vector3.up, Random.Range(.5f, 1.1f), 30f); }
        }
        transform.Rotate(axis, rotSpeed * Time.deltaTime);
    }
}
