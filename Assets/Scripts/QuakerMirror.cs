using UnityEngine;

// A floor-to-ceiling mirror on the north wall of the town hall. A second camera stands where your eyes would be if you were behind the wall
// (your reflection point), looks back through the mirror's rectangle and draws into a picture shown on the panel. It only draws while you are
// in front of the mirror and facing it. Your own body is drawn too, on a layer that only the mirror camera shows.
public partial class QuakerGame
{
    const int MirBodyLayer = 30, MirPanelLayer = 31;
    Camera mirCam; RenderTexture mirRT; Vector3 mirC; float mirW, mirH;
    Transform mirBody; CreatureRig mirRig; int mirBodyKey = -1;

    // centre of the mirror, its width along x and height; it faces +z (into the room)
    void BuildMirror(Vector3 c, float w, float h)
    {
        var sh = Resources.Load<Shader>("Shaders/QuakerMirror"); if (sh == null) return;
        mirC = c; mirW = w; mirH = h;
        mirRT = new RenderTexture(1024, 1024, 24, RenderTextureFormat.ARGB32) { name = "MirrorRT", antiAliasing = 1 }; mirRT.Create();
        var mat = new Material(sh) { mainTexture = mirRT };
        var go = new GameObject("Mirror"); go.layer = MirPanelLayer; go.transform.SetParent(levelRoot.transform, false);
        float x0 = c.x - w * .5f, x1 = c.x + w * .5f, y0 = c.y - h * .5f, y1 = c.y + h * .5f, z = c.z;
        var m = new Mesh();
        m.vertices = new[] { new Vector3(x1, y0, z), new Vector3(x1, y1, z), new Vector3(x0, y1, z), new Vector3(x0, y0, z) };      // seen from +z, larger x is on the left
        m.uv = new[] { new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1), new Vector2(0, 0) };
        m.triangles = new[] { 0, 1, 2, 0, 2, 3 }; m.RecalculateNormals(); m.RecalculateBounds();
        go.AddComponent<MeshFilter>().sharedMesh = m; var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;
        var fm = Solid(new Color(.08f, .07f, .06f));                                                                   // a dark frame down both sides
        for (int s = -1; s <= 1; s += 2)
        {
            var f = GameObject.CreatePrimitive(PrimitiveType.Cube); Destroy(f.GetComponent<Collider>()); f.transform.SetParent(levelRoot.transform, false);
            f.transform.position = new Vector3(c.x + s * (w * .5f + .08f), c.y, z + .01f); f.transform.localScale = new Vector3(.16f, h, .06f); f.GetComponent<Renderer>().sharedMaterial = fm;
        }
        var cg = new GameObject("MirrorCamera"); cg.transform.SetParent(levelRoot.transform, false);
        mirCam = cg.AddComponent<Camera>(); mirCam.enabled = false; mirCam.targetTexture = mirRT;
    }

    void MirrorBodyUpdate(PlayerState ps)
    {
        int key = mode == GameMode.Team ? ps.cls * 4 + ps.team + 1 : 0;
        if (mirBody == null || key != mirBodyKey)
        {
            if (mirBody) Destroy(mirBody.gameObject);
            var g = new GameObject("MirrorBody"); mirBody = g.transform; mirBodyKey = key;
            bool tm = mode == GameMode.Team; int c = Mathf.Clamp(ps.cls, 0, 8); float sz = tm ? (c == 4 ? 1.2f : c == 0 ? .92f : 1f) : 1f;
            mirRig = tm ? CreatureBuilder.Build(this, CreatureType.Soldier, mirBody, CreatureBuilder.ClassColors[c], sz, c, TeamColor(ps.team), QuakerLook.Mine) : CreatureBuilder.Build(this, CreatureType.Soldier, mirBody, AvatarColor(ps.id), sz, -1, default, QuakerLook.Mine);
            foreach (var t in g.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = MirBodyLayer;
            mirBody.position = cc.transform.position; mirBody.rotation = Quaternion.Euler(0, yaw, 0);
        }
        mirBody.position = cc.transform.position; mirBody.rotation = Quaternion.Euler(0, yaw, 0);
        if (mirRig) { mirRig.stance = ps.stance; mirRig.aimPitch = pitch; }
        mirBody.gameObject.SetActive(ps.alive);
    }

    void LateUpdate()
    {
        if (mirCam == null || cam == null || cc == null || !players.TryGetValue(localId, out var ps)) return;
        var main = cam.GetComponent<Camera>(); if (main == null) return;
        main.cullingMask &= ~(1 << MirBodyLayer);                                                     // your own eyes never see the body
        MirrorBodyUpdate(ps);
        Vector3 e = cam.position; float d = e.z - mirC.z;                                              // distance in front of the mirror
        if (d < .4f || d > 32f || Mathf.Abs(e.x - mirC.x) > 40f) return;
        if (Vector3.Dot(cam.forward, (mirC - e).normalized) < .05f) return;                            // not looking towards it
        mirCam.CopyFrom(main); mirCam.targetTexture = mirRT; mirCam.enabled = false;
        mirCam.cullingMask = main.cullingMask | (1 << MirBodyLayer); mirCam.cullingMask &= ~(1 << MirPanelLayer);
        Vector3 pv = new Vector3(e.x, e.y, mirC.z - d);                                                // your reflection point, behind the wall
        mirCam.transform.SetPositionAndRotation(pv, Quaternion.LookRotation(Vector3.forward, Vector3.up));
        float far = Mathf.Max(60f, main.farClipPlane);
        mirCam.projectionMatrix = Matrix4x4.Frustum((mirC.x - mirW * .5f) - pv.x, (mirC.x + mirW * .5f) - pv.x, (mirC.y - mirH * .5f) - pv.y, (mirC.y + mirH * .5f) - pv.y, d, far);
        mirCam.Render();
    }

    // test flag -mirrorlook: stand in the town hall facing the mirror
    void MirrorLook() { Teleport(new Vector3(118f, cc.transform.position.y, 73f)); yaw = 180f; pitch = 0f; }
}
