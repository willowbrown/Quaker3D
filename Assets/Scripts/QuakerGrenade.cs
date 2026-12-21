using UnityEngine;

// Bots lob hand grenades at an enemy who ducked out of sight behind cover. The host works out the throw and the damage; every machine
// (the host included) plays the same arc from the same two points, sent as a Shot message with the special weapon number GrenadeW.
public partial class QuakerGame
{
    public const int GrenadeW = 200;
    const float GrenadeRadius = 5f, GrenadeDmg = 85f;

    public static float GrenadeFlight(float dist) => Mathf.Clamp(dist / 11f, .8f, 2f);
    public static float GrenadeApex(float dist) => 3.2f + dist * .08f;

    // can a grenade fly from a to b without hitting anything on the way up and over?
    bool GrenadeArcClear(Vector3 a, Vector3 b)
    {
        float dist = Vector3.Distance(a, b), apex = GrenadeApex(dist);
        for (int i = 1; i < 14; i++)
        {
            float s = i / 14f; Vector3 pt = Vector3.Lerp(a, b, s) + Vector3.up * (4f * apex * s * (1f - s));
            var cols = Physics.OverlapSphere(pt, .25f, ~0, QueryTriggerInteraction.Ignore);
            foreach (var c in cols) if (c.GetComponentInParent<PlayerAvatar>() == null && c.GetComponentInParent<Enemy>() == null) return false;
        }
        return true;
    }

    // host: this bot throws at the spot where the enemy it lost sight of is probably still crouching
    bool BotThrowGrenade(PlayerState p, BotBrain b, float t, Vector3 eye)
    {
        if (t < b.nextGrenade || t - b.seenAt > 5f || p.hasFlag || p.cloak) return false;
        Vector3 aim = b.seenPos;
        if (players.TryGetValue(b.seenId, out var foe))
        {
            if (!foe.alive || foe.ghost) return false;
            if ((foe.pos - b.seenPos).magnitude < 4f) aim = foe.pos;              // still close to where it was last seen: the bot hears it
        }
        aim += new Vector3(Random.Range(-1.2f, 1.2f), 0, Random.Range(-1.2f, 1.2f));
        Vector3 from = p.pos + Vector3.up * 1.3f, to = new Vector3(aim.x, p.pos.y - .9f, aim.z);
        float d = Vector3.Distance(from, to); if (d < 6f || d > 24f) return false;
        if (!GrenadeArcClear(from, to)) { b.nextGrenade = t + 1.5f; return false; }
        b.nextGrenade = t + 7f + Random.value * 5f;
        Vector3 flat = to - p.pos; p.yaw = Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg;
        if (botDebug) Debug.Log($"[Quaker] GRENADE {p.name} -> ({to.x:0},{to.z:0}) dist={d:0}");
        BroadcastShot(p.id, from, to, false, GrenadeW);
        StartCoroutine(GrenadeBlastAfter(GrenadeFlight(d), to + Vector3.up * .3f, p.id));
        return true;
    }

    System.Collections.IEnumerator GrenadeBlastAfter(float delay, Vector3 pt, int shooter)
    {
        yield return new WaitForSeconds(delay);
        if (phase != Phase.Playing || !players.TryGetValue(shooter, out var sh)) yield break;
        foreach (var q in new System.Collections.Generic.List<PlayerState>(players.Values))
        {
            if (!CanHurt(sh, q.id) || !q.alive) continue;
            float d = Vector3.Distance(q.Body, pt); if (d >= GrenadeRadius) continue;
            ApplyDamage(q.id, Mathf.Max(5, Mathf.RoundToInt(GrenadeDmg * (1f - d / GrenadeRadius))), shooter);
        }
    }

    // every machine: the visible grenade and its bang
    void SpawnGrenadeFx(Vector3 from, Vector3 to, int shooter)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Sphere); DestroyImmediate(g.GetComponent<Collider>());
        g.transform.position = from; g.transform.localScale = Vector3.one * .22f; g.GetComponent<Renderer>().sharedMaterial = Solid(new Color(.2f, .27f, .16f));
        var gf = g.AddComponent<GrenadeFx>(); gf.game = this; gf.from = from; gf.to = to; gf.flight = GrenadeFlight(Vector3.Distance(from, to)); gf.apex = GrenadeApex(Vector3.Distance(from, to));
        if (players.TryGetValue(shooter, out var sp) && sp.avatar != null && sp.avatar.rig != null) sp.avatar.rig.lastShot = Time.time;
    }

    public void GrenadeBang(Vector3 pt)
    {
        Sfx.Play(Sfx.Explosion, pt);
        var f = GameObject.CreatePrimitive(PrimitiveType.Sphere); DestroyImmediate(f.GetComponent<Collider>());
        f.transform.position = pt + Vector3.up * .3f; f.transform.localScale = Vector3.one * 4.5f; f.GetComponent<Renderer>().sharedMaterial = Glow(new Color(1f, .6f, .15f));
        var ff = f.AddComponent<FxFade>(); ff.life = .4f; ff.explode = true;
        ShakeCam(pt, .25f);
    }
}

public class GrenadeFx : MonoBehaviour
{
    public QuakerGame game; public Vector3 from, to; public float flight = 1f, apex = 4f; float t;
    void Update()
    {
        t += Time.deltaTime; float s = Mathf.Clamp01(t / flight);
        transform.position = Vector3.Lerp(from, to, s) + Vector3.up * (4f * apex * s * (1f - s));
        transform.Rotate(300f * Time.deltaTime, 200f * Time.deltaTime, 0);
        if (s >= 1f) { if (game != null) game.GrenadeBang(to); Destroy(gameObject); }
    }
}
