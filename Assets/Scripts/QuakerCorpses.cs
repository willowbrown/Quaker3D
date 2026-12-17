using System.Collections.Generic;
using UnityEngine;

// Leaves a broken, bloody husk behind when an enemy dies: a copy of the creature's own body, toppled over,
// with limbs torn off and scattered, blood-soaked and surrounded by bone and entrails.
public partial class QuakerGame
{
    readonly Queue<GameObject> corpses = new Queue<GameObject>();
    List<GameObject> showObjs = new List<GameObject>();

    public void SpawnCorpse(CreatureRig rig, Vector3 pos, float mult = 1f)
    {
        if (rig == null || rig.model == null || levelRoot == null) return;
        float floorY = 0f;
        { var hits = Physics.RaycastAll(pos, Vector3.down, 6f, ~0, QueryTriggerInteraction.Ignore); float bestD = 99f; foreach (var h in hits) { if (h.collider.GetComponentInParent<Enemy>() != null || h.collider.GetComponentInParent<PlayerAvatar>() != null) continue; if (h.distance < bestD) { bestD = h.distance; floorY = h.point.y; } } }
        var root = new GameObject("Corpse"); root.transform.SetParent(levelRoot.transform); root.transform.position = pos;
        var src = rig.model;
        var clone = Instantiate(src.gameObject, src.position, src.rotation);
        clone.transform.localScale = src.lossyScale;
        clone.transform.SetParent(root.transform, true);
        foreach (var c in clone.GetComponentsInChildren<Collider>(true)) Destroy(c);
        foreach (var mb in clone.GetComponentsInChildren<MonoBehaviour>(true)) Destroy(mb);

        // dull, blood-soaked version of each part's original colour (eyes and glows go dead)
        var srcR = src.GetComponentsInChildren<Renderer>(true); var dst = clone.GetComponentsInChildren<Renderer>(true);
        var dried = new Color(.34f, .03f, .03f);
        for (int i = 0; i < dst.Length && i < srcR.Length; i++)
        {
            int idx = rig.renders != null ? System.Array.IndexOf(rig.renders, srcR[i]) : -1;
            Material om = idx >= 0 && rig.orig != null && idx < rig.orig.Length && rig.orig[idx] ? rig.orig[idx] : srcR[i].sharedMaterial;
            Color col = om ? om.color : Color.gray;
            dst[i].sharedMaterial = Solid(Color.Lerp(col * .55f, dried, Random.Range(.25f, .55f)));
        }

        // topple the body onto its side
        root.transform.rotation = Quaternion.Euler(0, Random.Range(0f, 360f), 0) * Quaternion.Euler(0, 0, (Random.value < .5f ? 1 : -1) * Random.Range(72f, 90f));

        // tear parts off: the two biggest pieces (torso, head) stay, the rest are torn away, scattered or kept
        var order = new List<Renderer>(dst); order.RemoveAll(r => r == null || r.transform == clone.transform);
        order.Sort((a, b) => b.bounds.size.sqrMagnitude.CompareTo(a.bounds.size.sqrMagnitude));
        for (int i = 2; i < order.Count; i++)
        {
            var r = order[i]; if (!r) continue;
            float roll = Random.value;
            if (roll < .22f) DestroyImmediate(r.gameObject);
            else if (roll < .6f)
            {
                var t = r.transform; t.SetParent(root.transform, true);
                t.position = pos + new Vector3(Random.Range(-1.5f, 1.5f), 0, Random.Range(-1.5f, 1.5f)) * Mathf.Sqrt(mult);
                t.rotation = Random.rotation;
                t.position += Vector3.up * (floorY + .03f - r.bounds.min.y);
            }
        }

        // rest the rest of the body on the floor
        var all = root.GetComponentsInChildren<Renderer>();
        if (all.Length == 0) { Destroy(root); return; }
        Bounds bb = all[0].bounds; foreach (var r in all) bb.Encapsulate(r.bounds);
        root.transform.position += Vector3.up * (floorY + .03f - bb.min.y);
        bb.center += Vector3.up * (floorY + .03f - bb.min.y);

        // gore: blood soaking the body, bone shards, entrails
        var bloodM = Solid(new Color(.42f, .02f, .02f)); var boneM = Solid(new Color(.85f, .82f, .7f)); var gutM = Solid(new Color(.65f, .16f, .22f));
        Vector3 ex = bb.extents;
        for (int i = 0; i < 6; i++)
        {
            var s = GameObject.CreatePrimitive(PrimitiveType.Sphere); Destroy(s.GetComponent<Collider>());
            s.transform.SetParent(root.transform, true);
            s.transform.position = bb.center + new Vector3(Random.Range(-ex.x, ex.x), Random.Range(-ex.y, ex.y) * .6f, Random.Range(-ex.z, ex.z)) * .8f;
            s.transform.position = new Vector3(s.transform.position.x, Mathf.Max(floorY + .08f, s.transform.position.y), s.transform.position.z);
            s.transform.localScale = new Vector3(Random.Range(.35f, .7f), .16f, Random.Range(.35f, .7f)) * Mathf.Sqrt(mult);
            s.GetComponent<Renderer>().sharedMaterial = bloodM;
        }
        for (int i = 0; i < 4; i++)
        {
            var b = GameObject.CreatePrimitive(PrimitiveType.Cylinder); Destroy(b.GetComponent<Collider>());
            b.transform.SetParent(root.transform, true);
            b.transform.position = bb.center + new Vector3(Random.Range(-ex.x, ex.x), Random.Range(-ex.y, ex.y) * .5f, Random.Range(-ex.z, ex.z)) * .9f;
            b.transform.position = new Vector3(b.transform.position.x, Mathf.Max(floorY + .1f, b.transform.position.y), b.transform.position.z);
            b.transform.rotation = Random.rotation; b.transform.localScale = new Vector3(.07f, Random.Range(.18f, .4f), .07f) * Mathf.Sqrt(mult);
            b.GetComponent<Renderer>().sharedMaterial = boneM;
        }
        for (int i = 0; i < 5; i++)
        {
            var g = GameObject.CreatePrimitive(i % 2 == 0 ? PrimitiveType.Capsule : PrimitiveType.Sphere); Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(root.transform, true);
            g.transform.position = new Vector3(pos.x, floorY, pos.z) + new Vector3(Random.Range(-1.1f, 1.1f), .1f, Random.Range(-1.1f, 1.1f)) * Mathf.Sqrt(mult);
            g.transform.rotation = Random.rotation; g.transform.localScale = new Vector3(.14f, Random.Range(.15f, .35f), .14f) * Mathf.Sqrt(mult);
            g.GetComponent<Renderer>().sharedMaterial = gutM;
        }
        BloodPool(new Vector3(bb.center.x, floorY, bb.center.z), mult * 1.4f, true);      // this pool stays for good
        root.AddComponent<CorpseDecay>();

        corpses.Enqueue(root);
        while (corpses.Count > 40) { var old = corpses.Dequeue(); if (old) Destroy(old); }
    }
}

// The body rots away: it darkens and its pieces shrink to nothing one after another (small bits first, torso and head last),
// until only the blood pool on the floor is left.
public class CorpseDecay : MonoBehaviour
{
    const float Hold = 10f, Span = 45f;
    public static float Speed = 1f;                       // test hook: -decayspeed N
    Renderer[] rs; Vector3[] scale0; Color[] col0; float[] start; float t; MaterialPropertyBlock mpb;

    void Start()
    {
        rs = GetComponentsInChildren<Renderer>(); mpb = new MaterialPropertyBlock();
        scale0 = new Vector3[rs.Length]; col0 = new Color[rs.Length]; start = new float[rs.Length];
        var order = new System.Collections.Generic.List<int>(); for (int i = 0; i < rs.Length; i++) order.Add(i);
        order.Sort((a, b) => rs[a].bounds.size.sqrMagnitude.CompareTo(rs[b].bounds.size.sqrMagnitude));
        for (int k = 0; k < order.Count; k++)
        {
            int i = order[k]; scale0[i] = rs[i].transform.localScale;
            col0[i] = rs[i].sharedMaterial ? rs[i].sharedMaterial.color : Color.gray;
            start[i] = Mathf.Clamp01((order.Count <= 1 ? 0f : k / (float)(order.Count - 1)) * .65f + Random.Range(0f, .08f));
        }
    }

    void Update()
    {
        t += Time.deltaTime * Speed; if (t < Hold) return;
        float p = Mathf.Clamp01((t - Hold) / Span);
        bool any = false;
        for (int i = 0; i < rs.Length; i++)
        {
            if (rs[i] == null) continue;
            float k = Mathf.Clamp01((p - start[i]) / .3f);                      // each piece takes 30% of the time to waste away
            if (k >= 1f) { Destroy(rs[i].gameObject); rs[i] = null; continue; }
            any = true;
            rs[i].transform.localScale = scale0[i] * (1f - k * k);
            mpb.SetColor("_Color", Color.Lerp(col0[i], new Color(.16f, .1f, .06f), Mathf.Clamp01(p * 1.6f)));      // rotting: dark and dry
            rs[i].SetPropertyBlock(mpb);
        }
        if (!any || p >= 1f) Destroy(gameObject);
    }
}
