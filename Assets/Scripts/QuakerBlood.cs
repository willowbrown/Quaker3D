using System.Collections.Generic;
using UnityEngine;

// Blood: droplets spray from hits and deaths, fly with gravity, and leave splats on any surface they land
// on. Splats start bright red, dry to dark red, then fade away.
public partial class QuakerGame
{
    public static QuakerGame Instance;
    void Awake() { Instance = this; }

    Material[] splatMats;
    readonly List<BloodSplat> splats = new();
    const int MaxSplats = 260;

    static Texture2D MakeSplatTex(int seed)
    {
        const int n = 64;
        var rng = new System.Random(seed * 131 + 7);
        var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        float p1 = (float)rng.NextDouble() * 6.28f, p2 = (float)rng.NextDouble() * 6.28f, p3 = (float)rng.NextDouble() * 6.28f;
        var dots = new List<Vector3>();
        for (int i = 0; i < 9; i++)
        {
            float a = (float)rng.NextDouble() * 6.28f, d = 21f + (float)rng.NextDouble() * 9f, r = 1.5f + (float)rng.NextDouble() * 3.2f;
            dots.Add(new Vector3(32 + Mathf.Cos(a) * d, 32 + Mathf.Sin(a) * d, r));
        }
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = x - 31.5f, dy = y - 31.5f, dist = Mathf.Sqrt(dx * dx + dy * dy), ang = Mathf.Atan2(dy, dx);
                float edge = 15f + 5f * Mathf.Sin(3 * ang + p1) + 3.5f * Mathf.Sin(7 * ang + p2) + 2f * Mathf.Sin(13 * ang + p3);
                float a = Mathf.Clamp01((edge - dist) / 2.5f + .5f);
                foreach (var d in dots) a = Mathf.Max(a, Mathf.Clamp01((d.z - Vector2.Distance(new Vector2(x, y), new Vector2(d.x, d.y))) / 1.5f + .5f));
                t.SetPixel(x, y, new Color(1, 1, 1, a));
            }
        t.Apply(); return t;
    }

    void EnsureBlood()
    {
        if (splatMats != null) return;
        var sh = Shader.Find("Sprites/Default");                 // unlit + alpha blended, always included in the build
        splatMats = new Material[4];
        for (int i = 0; i < 4; i++)
        {
            splatMats[i] = sh != null ? new Material(sh) : new Material(baseMat);
            splatMats[i].mainTexture = MakeSplatTex(i);
            splatMats[i].renderQueue = 3000 + i;
        }
    }

    public void Splat(Vector3 point, Vector3 normal, float size, float life = 25f)
    {
        EnsureBlood();
        splats.RemoveAll(s => s == null);
        var g = GameObject.CreatePrimitive(PrimitiveType.Quad);
        DestroyImmediate(g.GetComponent<Collider>());
        if (levelRoot) g.transform.SetParent(levelRoot.transform);
        g.transform.position = point + normal * (0.012f + Random.value * 0.012f);
        g.transform.rotation = Quaternion.LookRotation(-normal) * Quaternion.Euler(0, 0, Random.Range(0f, 360f));
        g.transform.localScale = Vector3.one * size;
        g.GetComponent<MeshRenderer>().sharedMaterial = splatMats[Random.Range(0, 4)];
        var s = g.AddComponent<BloodSplat>(); s.life = life;
        if (life >= 1e6f) return;                                   // a permanent stain: never faded, never culled
        splats.Add(s);
        if (splats.Count > MaxSplats) { if (splats[0]) Destroy(splats[0].gameObject); splats.RemoveAt(0); }
    }

    // A spray of droplets. dir = the direction the shot / blow travelled; most blood exits forward, some sprays back.
    public void BloodBurst(Vector3 pos, Vector3 dir, int count, float power)
    {
        for (int i = 0; i < count; i++)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            DestroyImmediate(g.GetComponent<Collider>());
            float sz = Random.Range(.05f, .13f);
            g.transform.position = pos + Random.insideUnitSphere * .15f; g.transform.localScale = Vector3.one * sz;
            g.GetComponent<Renderer>().sharedMaterial = Solid(Color.Lerp(new Color(.55f, .02f, .02f), new Color(.9f, .05f, .03f), Random.value));
            var d = g.AddComponent<BloodDrop>();
            Vector3 along = Random.value < .3f ? -dir : dir;
            d.vel = (along * Random.Range(.2f, 1.1f) + Random.onUnitSphere * .9f + Vector3.up * Random.Range(.1f, .7f)) * power * Random.Range(.5f, 1.3f);
            d.size = sz * 3.2f;
        }
    }

    // Blood pool under something that just died.
    public void BloodPool(Vector3 pos, float mult, bool permanent = false)
    {
        float fy = 0f; { var hs = Physics.RaycastAll(pos + Vector3.up * .6f, Vector3.down, 8f, ~0, QueryTriggerInteraction.Ignore); float bd = 99f; foreach (var h in hs) { if (h.collider.GetComponentInParent<Enemy>() != null || h.collider.GetComponentInParent<PlayerAvatar>() != null) continue; if (h.distance < bd) { bd = h.distance; fy = h.point.y; } } }   // the floor under it, on either level
        Vector3 p = new Vector3(pos.x, fy, pos.z);
        Splat(p, Vector3.up, Random.Range(1.7f, 2.4f) * mult, permanent ? 1e9f : 45f);
        for (int i = 0; i < 4; i++)
            Splat(p + new Vector3(Random.Range(-1.2f, 1.2f), 0, Random.Range(-1.2f, 1.2f)) * mult, Vector3.up, Random.Range(.6f, 1.2f) * mult, 35f);
    }
}

public class BloodDrop : MonoBehaviour
{
    public Vector3 vel; public float size = .3f; float life = 3f;
    void Update()
    {
        float dt = Time.deltaTime;
        vel.y -= 18f * dt;
        Vector3 step = vel * dt;
        if (step.sqrMagnitude > 0 && Physics.Raycast(transform.position, step.normalized, out var h, step.magnitude + .02f, ~0, QueryTriggerInteraction.Ignore)
            && h.collider.GetComponentInParent<Enemy>() == null && h.collider.GetComponentInParent<PlayerAvatar>() == null)
        {
            if (QuakerGame.Instance) QuakerGame.Instance.Splat(h.point, h.normal, size * Random.Range(.8f, 1.5f));
            Destroy(gameObject); return;
        }
        transform.position += step;
        life -= dt; if (life <= 0) Destroy(gameObject);
    }
}

public class BloodSplat : MonoBehaviour
{
    public float life = 25f; float age, next; MeshRenderer mr; MaterialPropertyBlock mpb;
    void Start() { mr = GetComponent<MeshRenderer>(); mpb = new MaterialPropertyBlock(); age = 0; Apply(); }
    void Update()
    {
        age += Time.deltaTime;
        if (age >= life) { Destroy(gameObject); return; }
        if (Time.time >= next) { next = Time.time + .1f; Apply(); }
    }
    void Apply()
    {
        float dry = Mathf.Clamp01(age / 6f);
        Color c = Color.Lerp(new Color(.85f, .02f, .02f), new Color(.38f, .02f, .03f), dry);
        float fadeStart = life * .55f;
        c.a = (age < fadeStart ? 1f : 1f - (age - fadeStart) / (life - fadeStart)) * .92f;
        mpb.SetColor("_Color", c); mr.SetPropertyBlock(mpb);
    }
}
