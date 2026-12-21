using System.Collections.Generic;
using UnityEngine;

// The scenery of the Open Field made from real photographs, shown on upright pictures with a see-through background:
//  - a forest of spruce trees round the field (photographs of whole trees, two pictures crossed),
//  - bushes on the grass (assembled from photographs of leafy sprigs, three pictures crossed).
// The pictures are in Resources/Trees, drawn by the unlit cut-out shader in Resources/Shaders.
public partial class QuakerGame
{
    static Texture2D[] treePics, bushPics; static Shader cutoutShader;

    // many upright pictures of one kind, merged into a single mesh so they cost one draw call
    class CardBatch
    {
        public Texture2D tex; public readonly List<Vector3> v = new List<Vector3>(); public readonly List<Vector2> uv = new List<Vector2>(); public readonly List<int> t = new List<int>();
        public void Add(Vector3 foot, float width, float height, float yaw)
        {
            var hw = Quaternion.Euler(0, yaw, 0) * new Vector3(width * .5f, 0, 0); int b = v.Count;
            v.Add(foot - hw); v.Add(foot + hw); v.Add(foot + hw + Vector3.up * height); v.Add(foot - hw + Vector3.up * height);
            uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(1, 0)); uv.Add(new Vector2(1, 1)); uv.Add(new Vector2(0, 1));
            t.AddRange(new[] { b, b + 2, b + 1, b, b + 3, b + 2 });
        }
    }

    bool LoadPictures()
    {
        if (treePics == null)
        {
            treePics = new Texture2D[5]; bushPics = new Texture2D[4];
            for (int i = 0; i < treePics.Length; i++) treePics[i] = Resources.Load<Texture2D>("Trees/spruce" + i);
            for (int i = 0; i < bushPics.Length; i++) bushPics[i] = Resources.Load<Texture2D>("Trees/bush" + i);
            cutoutShader = Resources.Load<Shader>("Shaders/QuakerCutout");
        }
        if (cutoutShader == null) { Debug.LogWarning("Q3 forest: the cut-out shader is missing"); return false; }
        foreach (var t in treePics) if (t == null) { Debug.LogWarning("Q3 forest: a tree picture is missing"); return false; }
        foreach (var t in bushPics) if (t == null) { Debug.LogWarning("Q3 forest: a bush picture is missing"); return false; }
        return true;
    }


    // a picture of one clump of grass blades, drawn in code: tapering blades that lean a little, dark at the root and bright at the tip
    static Texture2D MakeGrassTexture(int seed)
    {
        const int W = 128, H = 128; var px = new Color32[W * H]; var r = new System.Random(seed);
        for (int i = 0; i < px.Length; i++) px[i] = new Color32(30, 62, 18, 0);                      // see-through, with a dark green fringe so the edges do not show a halo
        float R(float a, float b) => a + (float)r.NextDouble() * (b - a);
        for (int k = 0; k < 13; k++)
        {
            float bx = R(10, W - 10), h = R(.5f, 1f) * (H - 2), lean = R(-26, 26), hw = R(3.5f, 6.5f), shade = R(.8f, 1.15f);
            for (int y = 0; y < h; y++)
            {
                float t = y / h, cx = bx + lean * t * t, half = hw * (1 - t) + .6f;
                for (int x = Mathf.Max(0, Mathf.FloorToInt(cx - half)); x <= Mathf.Min(W - 1, Mathf.CeilToInt(cx + half)); x++)
                {
                    float edge = 1f - Mathf.Abs(x - cx) / half * .35f;                               // the middle of a blade is a little brighter than its edges
                    px[y * W + x] = new Color32((byte)Mathf.Min(255, (26 + 92 * t) * shade * edge), (byte)Mathf.Min(255, (58 + 128 * t) * shade * edge), (byte)Mathf.Min(255, (14 + 38 * t) * shade * edge), 255);
                }
            }
        }
        var tex = new Texture2D(W, H, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        tex.SetPixels32(px); tex.Apply(true); return tex;
    }
    void FlushBatches(CardBatch[] batches, string name, Color tint)
    {
        for (int i = 0; i < batches.Length; i++)
        {
            var c = batches[i]; if (c.v.Count == 0) continue;
            var mesh = new Mesh { name = name + i, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(c.v); mesh.SetUVs(0, c.uv); mesh.SetTriangles(c.t, 0); mesh.RecalculateBounds();
            var go = new GameObject(name + i); go.transform.SetParent(levelRoot.transform);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = new Material(cutoutShader) { mainTexture = c.tex, color = tint };
        }
    }

    void BuildForest(int cellsW, int cellsH, QuakerLevels.LevelData data)
    {
        if (!LoadPictures()) return;
        float fw = cellsW * Cell, fh = cellsH * Cell;
        // grass under the trees, all the way out, so nothing floats when you look over the walls from a roof
        var ground = GameObject.CreatePrimitive(PrimitiveType.Cube); Destroy(ground.GetComponent<Collider>()); ground.name = "ForestGround"; ground.transform.SetParent(levelRoot.transform);
        ground.transform.position = new Vector3(fw * .5f, -.2f, fh * .5f); ground.transform.localScale = new Vector3(fw + 900f, .2f, fh + 900f);
        ground.GetComponent<Renderer>().sharedMaterial = Mat(new Color(.13f, .26f, .08f));

        var rng = new System.Random(7711);
        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);

        // ---- trees: a ring of spruces outside the walls
        var trees = new CardBatch[treePics.Length]; for (int i = 0; i < trees.Length; i++) trees[i] = new CardBatch { tex = treePics[i] };
        int made = 0;
        for (int n = 0; n < 150; n++)
        {
            int side = rng.Next(4); float off = R(10f, 90f), span = 90f;
            Vector3 p = side == 0 ? new Vector3(-off, 0, R(-span, fh + span)) : side == 1 ? new Vector3(fw + off, 0, R(-span, fh + span))
                : side == 2 ? new Vector3(R(-span, fw + span), 0, -off) : new Vector3(R(-span, fw + span), 0, fh + off);
            int pic = rng.Next(trees.Length); float aspect = (float)treePics[pic].width / treePics[pic].height;
            float ht = R(20f, 38f), wd = ht * aspect * R(.9f, 1.15f), yaw = R(0f, 180f);
            trees[pic].Add(p + Vector3.down * .5f, wd, ht, yaw); trees[pic].Add(p + Vector3.down * .5f, wd, ht, yaw + 90f);        // two pictures crossed, so the tree has body from every side
            made++;
        }
        FlushBatches(trees, "Spruces", new Color(1.2f, 1.25f, 1.15f, 1f));

        // ---- bushes: on the open grass, away from buildings and crates
        var bushes = new CardBatch[bushPics.Length]; for (int i = 0; i < bushes.Length; i++) bushes[i] = new CardBatch { tex = bushPics[i] };
        int bm = 0;
        for (int tries = 0; tries < 600 && bm < 80; tries++)
        {
            int cx = rng.Next(2, cellsW - 2), cz = rng.Next(2, cellsH - 2);
            if (data.lower[cz][cx] != '.' || data.roof[cz, cx]) continue;
            bool clear = true; for (int dz = -1; dz <= 1 && clear; dz++) for (int dx = -1; dx <= 1; dx++) if (data.lower[cz + dz][cx + dx] != '.') { clear = false; break; }
            if (!clear) continue;
            var p = new Vector3((cx + (float)rng.NextDouble()) * Cell, 0, (cz + (float)rng.NextDouble()) * Cell);
            foreach (var cr in data.crates) if ((cr.x - p.x) * (cr.x - p.x) + (cr.z - p.z) * (cr.z - p.z) < 9f) { clear = false; break; }
            if (!clear) continue;
            int pic = rng.Next(bushes.Length); float aspect = (float)bushPics[pic].width / bushPics[pic].height;
            float wd = R(2.4f, 4.4f), ht = wd / aspect, yaw = R(0f, 180f);
            for (int k = 0; k < 3; k++) bushes[pic].Add(p + Vector3.down * .04f, wd, ht, yaw + k * 60f);                             // three pictures crossed like a star
            bm++;
        }
        FlushBatches(bushes, "Bushes", new Color(1.1f, 1.2f, 1.05f, 1f));

        // ---- grass: thousands of small clumps of blades over the open ground (three crossed pictures each), so the field is not a bare green floor
        var tufts = new CardBatch[3]; for (int i = 0; i < tufts.Length; i++) tufts[i] = new CardBatch { tex = MakeGrassTexture(30 + i) };
        int gm = 0;
        for (int tries = 0; tries < 14000 && gm < 7000; tries++)
        {
            int cx = rng.Next(1, cellsW - 1), cz = rng.Next(1, cellsH - 1);
            if (data.lower[cz][cx] != '.' || data.roof[cz, cx]) continue;
            var p = new Vector3((cx + (float)rng.NextDouble()) * Cell, 0, (cz + (float)rng.NextDouble()) * Cell);
            float wd = R(1.3f, 2.4f), ht = wd * R(.28f, .42f), yaw = R(0f, 180f); var tb = tufts[rng.Next(tufts.Length)];
            for (int k = 0; k < 3; k++) tb.Add(p + Vector3.down * .03f, wd, ht, yaw + k * 60f);
            gm++;
        }
        FlushBatches(tufts, "Grass", new Color(1.1f, 1.15f, 1f, 1f));
        Debug.Log("Q3 forest: " + made + " photo trees, " + bm + " photo bushes and " + gm + " grass clumps placed");
        foreach (var a in System.Environment.GetCommandLineArgs()) { if (a == "-forestlook") Invoke(nameof(ForestLook), 4f); if (a == "-pickshow") Invoke(nameof(PickShow), 3f); if (a == "-mirrorlook") Invoke(nameof(MirrorLook), 1.5f); }
    }

    // test flag: a first-aid box, an ammunition crate and two armor vests lined up in front of the player on the grass
    void PickShow()
    {
        Teleport(new Vector3(60f, 1.1f, 80f)); yaw = 90f; pitch = 14f; Invoke(nameof(PickShow2), 1.5f);
    }
    void PickShow2()
    {
        var f = cam.transform.forward; f.y = 0; f.Normalize(); var r = new Vector3(f.z, 0, -f.x); var at = new Vector3(60f, .7f, 80f) + f * 3.2f;
        SpawnMedkit(at - r * 1.4f); SpawnPickup(at - r * .3f, false); SpawnArmorPickup(at + r * .9f, 2);
    }

    // test flag: stand on the red headquarters roof and look out over the trees (-bushlook: stand on the grass facing the bushes)
    void ForestLook()
    {
        bool bush = false; foreach (var a in System.Environment.GetCommandLineArgs()) if (a == "-bushlook") bush = true;
        if (bush) { Teleport(new Vector3(60f, 1.1f, 80f)); yaw = 90f; pitch = 4f; }
        else { Teleport(new Vector3(8f * Cell, WallH + RoofLift + 1.2f, 20f * Cell)); yaw = 270f; pitch = 3f; }
    }
}
