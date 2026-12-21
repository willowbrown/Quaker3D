using System.Collections.Generic;
using UnityEngine;

// The forest round the Open Field: real photographs of spruce trees (cut out, see-through background) standing on crossed upright pictures.
// The pictures are in Resources/Trees, drawn by the unlit cut-out shader in Resources/Shaders.
public partial class QuakerGame
{
    static Texture2D[] treePics; static Shader cutoutShader;

    void BuildForest(int cellsW, int cellsH)
    {
        if (treePics == null)
        {
            treePics = new Texture2D[5];
            for (int i = 0; i < treePics.Length; i++) treePics[i] = Resources.Load<Texture2D>("Trees/spruce" + i);
            cutoutShader = Resources.Load<Shader>("Shaders/QuakerCutout");
        }
        if (cutoutShader == null) { Debug.LogWarning("Q3 forest: the cut-out shader is missing"); return; }
        foreach (var t in treePics) if (t == null) { Debug.LogWarning("Q3 forest: a tree picture is missing"); return; }

        float fw = cellsW * Cell, fh = cellsH * Cell;
        // grass under the trees, all the way out, so nothing floats when you look over the walls from a roof
        var ground = GameObject.CreatePrimitive(PrimitiveType.Cube); Destroy(ground.GetComponent<Collider>()); ground.name = "ForestGround"; ground.transform.SetParent(levelRoot.transform);
        ground.transform.position = new Vector3(fw * .5f, -.2f, fh * .5f); ground.transform.localScale = new Vector3(fw + 900f, .2f, fh + 900f);
        ground.GetComponent<Renderer>().sharedMaterial = Mat(new Color(.13f, .26f, .08f));

        var rng = new System.Random(7711);
        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        var verts = new List<Vector3>[treePics.Length]; var uvs = new List<Vector2>[treePics.Length]; var tris = new List<int>[treePics.Length];
        for (int i = 0; i < treePics.Length; i++) { verts[i] = new List<Vector3>(); uvs[i] = new List<Vector2>(); tris[i] = new List<int>(); }
        int made = 0;
        for (int n = 0; n < 150; n++)
        {
            int side = rng.Next(4); float off = R(10f, 90f), span = 90f;
            Vector3 p = side == 0 ? new Vector3(-off, 0, R(-span, fh + span)) : side == 1 ? new Vector3(fw + off, 0, R(-span, fh + span))
                : side == 2 ? new Vector3(R(-span, fw + span), 0, -off) : new Vector3(R(-span, fw + span), 0, fh + off);
            int pic = rng.Next(treePics.Length); float tex = (float)treePics[pic].width / treePics[pic].height;
            float ht = R(20f, 38f), wd = ht * tex * R(.9f, 1.15f), yaw = R(0f, 180f);
            for (int k = 0; k < 2; k++)                                                      // two pictures crossed, so the tree has body from every side
            {
                var rot = Quaternion.Euler(0, yaw + k * 90f, 0); var hw = rot * new Vector3(wd * .5f, 0, 0);
                int b = verts[pic].Count; var baseP = p + Vector3.down * .5f;
                verts[pic].Add(baseP - hw); verts[pic].Add(baseP + hw); verts[pic].Add(baseP + hw + Vector3.up * ht); verts[pic].Add(baseP - hw + Vector3.up * ht);
                uvs[pic].Add(new Vector2(0, 0)); uvs[pic].Add(new Vector2(1, 0)); uvs[pic].Add(new Vector2(1, 1)); uvs[pic].Add(new Vector2(0, 1));
                tris[pic].AddRange(new[] { b, b + 2, b + 1, b, b + 3, b + 2 });
            }
            made++;
        }
        for (int i = 0; i < treePics.Length; i++)
        {
            if (verts[i].Count == 0) continue;
            var mesh = new Mesh { name = "Spruce" + i, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(verts[i]); mesh.SetUVs(0, uvs[i]); mesh.SetTriangles(tris[i], 0); mesh.RecalculateBounds();
            var go = new GameObject("Spruces" + i); go.transform.SetParent(levelRoot.transform);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mat = new Material(cutoutShader) { mainTexture = treePics[i], color = new Color(1.2f, 1.25f, 1.15f, 1f) };
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        }
        Debug.Log("Q3 forest: " + made + " photo trees placed");
        foreach (var a in System.Environment.GetCommandLineArgs()) if (a == "-forestlook") Invoke(nameof(ForestLook), 4f);
    }

    // test flag: stand on the red headquarters roof and look out over the trees
    void ForestLook() { Teleport(new Vector3(8f * Cell, WallH + RoofLift + 1.2f, 20f * Cell)); yaw = 270f; pitch = 3f; }
}
