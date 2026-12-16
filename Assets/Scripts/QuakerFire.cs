using UnityEngine;

// Real-looking fire for torches and braziers: soft additive flame puffs that rise, shrink and cool from white-yellow
// through orange to dark red, plus flying embers and a little smoke. Everything is generated in code.
public partial class QuakerGame
{
    static Texture2D puffTex; static Material fireMat, smokeMat;

    static Texture2D PuffTexture()
    {
        if (puffTex != null) return puffTex;
        const int N = 64; var px = new Color[N * N]; var rnd = new System.Random(5);
        float ox = (float)rnd.NextDouble() * 20f, oy = (float)rnd.NextDouble() * 20f;
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float u = (x + .5f) / N * 2f - 1f, v = (y + .5f) / N * 2f - 1f;
                float r = Mathf.Sqrt(u * u + v * v);
                float n = Mathf.PerlinNoise(ox + x * .09f, oy + y * .09f) * .55f + Mathf.PerlinNoise(ox + x * .22f, oy + y * .22f) * .3f + .15f;
                float a = Mathf.Clamp01(1f - r); a = a * a * (3f - 2f * a);
                a *= Mathf.Lerp(.55f, 1.1f, n);
                px[y * N + x] = new Color(1, 1, 1, Mathf.Clamp01(a));
            }
        puffTex = new Texture2D(N, N, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
        puffTex.SetPixels(px); puffTex.Apply(true); return puffTex;
    }

    static Material ParticleMat(bool additive)
    {
        var sh = additive ? Shader.Find("Legacy Shaders/Particles/Additive") : null;
        if (sh == null) sh = Shader.Find("Sprites/Default");
        var m = new Material(sh) { mainTexture = PuffTexture() };
        if (m.HasProperty("_TintColor")) m.SetColor("_TintColor", new Color(.5f, .5f, .5f, .5f));
        return m;
    }

    ParticleSystem NewPS(Transform parent, string name, Material m)
    {
        var go = new GameObject(name); if (parent != null) go.transform.SetParent(parent, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var r = go.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = m; r.renderMode = ParticleSystemRenderMode.Billboard;
        var main = ps.main; main.simulationSpace = ParticleSystemSimulationSpace.World; main.scalingMode = ParticleSystemScalingMode.Local; main.playOnAwake = true;
        return ps;
    }

    // scale 1 = a standing brazier; smaller for wall torches
    Transform MakeFire(Transform parent, Vector3 pos, float scale)
    {
        if (fireMat == null) { fireMat = ParticleMat(true); smokeMat = ParticleMat(false); }
        var root = new GameObject("fire"); root.transform.SetParent(parent, false); root.transform.localPosition = pos;

        // flames
        var f = NewPS(root.transform, "flames", fireMat);
        var m = f.main; m.loop = true; m.startLifetime = new ParticleSystem.MinMaxCurve(.55f * (.6f + scale * .4f), .95f * (.6f + scale * .4f));
        m.startSpeed = new ParticleSystem.MinMaxCurve(.5f * scale, 1.2f * scale); m.startSize = new ParticleSystem.MinMaxCurve(.35f * scale, .6f * scale);
        m.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.283f); m.startColor = new Color(1f, .85f, .5f, 1f); m.maxParticles = 80; m.gravityModifier = -.15f;
        var em = f.emission; em.rateOverTime = 34f * (.5f + scale * .5f);
        var sh = f.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 9f; sh.radius = .11f * scale; sh.rotation = new Vector3(-90, 0, 0);
        var col = f.colorOverLifetime; col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(new Color(1f, .95f, .65f), 0f), new GradientColorKey(new Color(1f, .62f, .12f), .35f), new GradientColorKey(new Color(.85f, .2f, .04f), .75f), new GradientColorKey(new Color(.35f, .05f, .02f), 1f) },
                  new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(.95f, .12f), new GradientAlphaKey(.6f, .6f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        var sz = f.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, .7f), new Keyframe(.25f, 1f), new Keyframe(1, .15f)));
        var nz = f.noise; nz.enabled = true; nz.strength = .55f * scale; nz.frequency = .9f; nz.scrollSpeed = 1.2f; nz.quality = ParticleSystemNoiseQuality.Medium;
        var rot = f.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-.9f, .9f);

        // bright core, a smaller denser puff at the base
        var c = NewPS(root.transform, "core", fireMat);
        var cm = c.main; cm.startLifetime = .35f; cm.startSpeed = .3f * scale; cm.startSize = new ParticleSystem.MinMaxCurve(.22f * scale, .34f * scale); cm.startColor = new Color(1f, 1f, .8f, .9f); cm.maxParticles = 30; cm.gravityModifier = -.1f;
        var ce = c.emission; ce.rateOverTime = 16f; var cs = c.shape; cs.shapeType = ParticleSystemShapeType.Sphere; cs.radius = .05f * scale;
        var cc = c.colorOverLifetime; cc.enabled = true; var cg = new Gradient();
        cg.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, .7f, .25f), 1f) }, new[] { new GradientAlphaKey(.9f, 0f), new GradientAlphaKey(0f, 1f) }); cc.color = cg;

        // embers
        var e = NewPS(root.transform, "embers", fireMat);
        var evm = e.main; evm.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.4f); evm.startSpeed = new ParticleSystem.MinMaxCurve(.8f * scale, 2.2f * scale); evm.startSize = new ParticleSystem.MinMaxCurve(.025f * scale, .05f * scale);
        evm.startColor = new Color(1f, .6f, .15f, 1f); evm.maxParticles = 24; evm.gravityModifier = -.05f;
        var ee = e.emission; ee.rateOverTime = 5f * scale; var es = e.shape; es.shapeType = ParticleSystemShapeType.Cone; es.angle = 24f; es.radius = .1f * scale; es.rotation = new Vector3(-90, 0, 0);
        var en = e.noise; en.enabled = true; en.strength = 1.1f; en.frequency = .6f;
        var ec = e.colorOverLifetime; ec.enabled = true; var eg = new Gradient();
        eg.SetKeys(new[] { new GradientColorKey(new Color(1f, .8f, .3f), 0f), new GradientColorKey(new Color(.9f, .2f, .05f), 1f) }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, .6f), new GradientAlphaKey(0f, 1f) }); ec.color = eg;

        // faint smoke above the flames
        var s = NewPS(root.transform, "smoke", smokeMat);
        s.transform.localPosition = new Vector3(0, .35f * scale, 0);
        var sm = s.main; sm.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.2f); sm.startSpeed = .5f * scale; sm.startSize = new ParticleSystem.MinMaxCurve(.5f * scale, .85f * scale);
        sm.startColor = new Color(.12f, .1f, .1f, .22f); sm.maxParticles = 24; sm.gravityModifier = -.08f; sm.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.283f);
        var se = s.emission; se.rateOverTime = 5f; var ss = s.shape; ss.shapeType = ParticleSystemShapeType.Cone; ss.angle = 14f; ss.radius = .08f * scale; ss.rotation = new Vector3(-90, 0, 0);
        var ssz = s.sizeOverLifetime; ssz.enabled = true; ssz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, .5f), new Keyframe(1, 1.6f)));
        var sc = s.colorOverLifetime; sc.enabled = true; var sg = new Gradient();
        sg.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, .25f), new GradientAlphaKey(0f, 1f) }); sc.color = sg;
        foreach (var p in root.GetComponentsInChildren<ParticleSystem>()) { p.Simulate(1.2f, true, true); p.Play(); }      // start already burning
        return root.transform;
    }
}
