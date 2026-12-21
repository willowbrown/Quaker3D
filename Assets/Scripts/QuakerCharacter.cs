using UnityEngine;

// The character screen: male or female, skin, hair, eye colour and sliders for the shape of the face, with a turning preview.
public partial class QuakerGame
{
    MenuPage charFrom = MenuPage.Single; Camera prevCam; RenderTexture prevRT; Transform prevRoot; string prevKey = ""; float prevYaw = ArgYaw();
    static float ArgYaw() { var a = System.Environment.GetCommandLineArgs(); for (int i = 0; i < a.Length - 1; i++) if (a[i] == "-charyaw" && float.TryParse(a[i + 1], out var v)) return v; return System.Array.IndexOf(a, "-charhand") >= 0 ? 0f : 12f; } Light prevLight; Vector2 charScroll;

    // the little "Character: Male / Female  [Customize]" line on the start pages
    void CharPicker()
    {
        var L = QuakerLook.Mine;
        GUILayout.BeginHorizontal();
        GUILayout.Label("Character", GUILayout.Width(80));
        int gsel = GUILayout.Toolbar(L.female, new[] { "Male", "Female" }, GUILayout.Height(34));
        if (gsel != L.female) { SetGender(L, gsel); QuakerLook.SaveMine(); }
        if (GUILayout.Button("Customize...", GUILayout.Height(34), GUILayout.Width(130))) { charFrom = page; page = MenuPage.Character; }
        GUILayout.EndHorizontal();
    }

    static void SetGender(QuakerLook L, int g) { L.female = g; L.hairStyle = g == 1 ? 4 : 1; }

    void DrawCharacterPage()
    {
        var L = QuakerLook.Mine;
        GUILayout.Label("CREATE YOUR CHARACTER", center);
        GUILayout.BeginHorizontal();
        GUILayout.BeginVertical(GUILayout.Width(440));
        charScroll = GUILayout.BeginScrollView(charScroll, GUILayout.Height(520));
        int gsel = GUILayout.Toolbar(L.female, new[] { "Male", "Female" }, GUILayout.Height(34)); if (gsel != L.female) SetGender(L, gsel);
        L.skin = Slide("Skin tone", L.skin);
        GUILayout.Label("Hair style"); L.hairStyle = GUILayout.SelectionGrid(L.hairStyle, QuakerLook.HairStyles, 3, GUILayout.Height(58));
        GUILayout.Label("Hair colour"); L.hairCol = GUILayout.SelectionGrid(L.hairCol, QuakerLook.HairNames, 4, GUILayout.Height(58));
        GUILayout.Label("Eye colour"); L.eyeCol = GUILayout.SelectionGrid(L.eyeCol, QuakerLook.EyeNames, 3, GUILayout.Height(58));
        GUILayout.Space(6); GUILayout.Label("Face");
        for (int i = 0; i < QuakerLook.NF; i++) L.f[i] = Slide(QuakerLook.FaceNames[i], L.f[i]);
        GUILayout.EndScrollView();
        GUILayout.EndVertical();
        GUILayout.BeginVertical();
        var rect = GUILayoutUtility.GetRect(300, 440);
        DrawPreview(rect, L);
        GUILayout.Label("Drag to turn", center);
        GUILayout.EndVertical();
        GUILayout.EndHorizontal();
        GUILayout.Space(8);
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Randomize", menuBtn, GUILayout.Height(44))) { var r = QuakerLook.Random(Random.Range(1, 100000), L.female); L.skin = r.skin; L.hairStyle = r.hairStyle; L.hairCol = r.hairCol; L.eyeCol = r.eyeCol; L.f = r.f; }
        if (GUILayout.Button("Done", menuBtn, GUILayout.Height(44))) { QuakerLook.SaveMine(); ClosePreview(); page = charFrom; }
        GUILayout.EndHorizontal();
    }

    int Slide(string label, int v)
    {
        GUILayout.BeginHorizontal(); GUILayout.Label(label, GUILayout.Width(130));
        var sr = GUILayoutUtility.GetRect(100, 22, GUILayout.ExpandWidth(true));
        GUI.color = new Color(.45f, .45f, .5f); GUI.DrawTexture(new Rect(sr.x, sr.y + 9, sr.width, 4), Texture2D.whiteTexture); GUI.color = Color.white;
        v = Mathf.RoundToInt(GUI.HorizontalSlider(sr, v, 0, 100));
        GUILayout.EndHorizontal(); return v;
    }

    void DrawPreview(Rect rect, QuakerLook L)
    {
        if (Event.current.type == EventType.MouseDrag && rect.Contains(Event.current.mousePosition)) { prevYaw -= Event.current.delta.x * .8f; Event.current.Use(); }
        if (Event.current.type != EventType.Repaint) return;
        string key = L.ToStr();
        if (prevCam == null)
        {
            var go = new GameObject("PreviewCam"); go.transform.position = new Vector3(0, -399.1f, 4.4f); go.transform.LookAt(new Vector3(0, -399.35f, 0));
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-charhand") >= 0) { go.transform.position = new Vector3(1.5f, -399.3f, .95f); go.transform.LookAt(new Vector3(.5f, -399.45f, .88f)); }
            prevCam = go.AddComponent<Camera>(); prevCam.enabled = false; prevCam.fieldOfView = 34f; prevCam.clearFlags = CameraClearFlags.SolidColor; prevCam.backgroundColor = new Color(.13f, .15f, .2f); prevCam.nearClipPlane = .1f; prevCam.farClipPlane = 30f;
            prevRT = new RenderTexture(300, 440, 24) { name = "PreviewRT" }; prevRT.Create(); prevCam.targetTexture = prevRT;
            var lg = new GameObject("PreviewLight"); lg.transform.position = new Vector3(1.6f, -397.5f, 3.2f); prevLight = lg.AddComponent<Light>(); prevLight.type = LightType.Point; prevLight.range = 14f; prevLight.intensity = 2.4f; prevLight.shadows = LightShadows.None;
            var lg2 = new GameObject("PreviewFill"); lg2.transform.SetParent(go.transform, false); var f = lg2.AddComponent<Light>(); f.type = LightType.Point; f.range = 12f; f.intensity = 1.0f; f.shadows = LightShadows.None;
        }
        if (prevRoot == null || key != prevKey)
        {
            if (prevRoot) Destroy(prevRoot.gameObject);
            prevRoot = new GameObject("PreviewBody").transform; prevRoot.position = new Vector3(0, -400f, 0); prevKey = key;
            CreatureBuilder.Build(this, CreatureType.Soldier, prevRoot, CreatureBuilder.ClassColors[1], 1f, -1, default, L);
        }
        prevRoot.rotation = Quaternion.Euler(0, prevYaw, 0);
        prevCam.Render();
        GUI.DrawTexture(rect, prevRT, ScaleMode.StretchToFill, false);
    }

    void ClosePreview()
    {
        if (prevRoot) Destroy(prevRoot.gameObject); prevRoot = null; prevKey = "";
        if (prevCam) { Destroy(prevCam.gameObject); prevCam = null; }
        if (prevLight) { Destroy(prevLight.gameObject); prevLight = null; }
        if (prevRT) { prevRT.Release(); prevRT = null; }
    }
}
