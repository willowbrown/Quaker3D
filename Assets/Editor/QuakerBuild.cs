using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class QuakerBuild
{
    const string ScenePath = "Assets/Scenes/Main.unity";

    // Materials are created at runtime, so make sure the shaders they use end up in the player.
    [MenuItem("Quaker/Include Shaders")]
    public static void EnsureShaders()
    {
        EnsurePadAxes();
        var gs = AssetDatabase.LoadAssetAtPath<Object>("ProjectSettings/GraphicsSettings.asset");
        var so = new SerializedObject(gs);
        var list = so.FindProperty("m_AlwaysIncludedShaders");
        foreach (var name in new[] { "Standard", "Unlit/Color", "Unlit/Texture", "Sprites/Default", "Legacy Shaders/Particles/Additive" })
        {
            var sh = Shader.Find(name);
            if (sh == null) { Debug.LogWarning("Shader not found: " + name); continue; }
            bool have = false;
            for (int i = 0; i < list.arraySize; i++) if (list.GetArrayElementAtIndex(i).objectReferenceValue == sh) have = true;
            if (have) continue;
            list.arraySize++; list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = sh;
            Debug.Log("Always-included shader added: " + name);
        }
        so.ApplyModifiedPropertiesWithoutUndo();
        AssetDatabase.SaveAssets();
    }

    // Game controller: ten raw joystick axes (PadAxis1..10) for the controller code to read.
    public static void EnsurePadAxes()
    {
        var asset = AssetDatabase.LoadAssetAtPath<Object>("ProjectSettings/InputManager.asset");
        var so = new SerializedObject(asset); var axes = so.FindProperty("m_Axes");
        for (int n = 1; n <= 10; n++)
        {
            string name = "PadAxis" + n; bool have = false;
            for (int i = 0; i < axes.arraySize; i++) if (axes.GetArrayElementAtIndex(i).FindPropertyRelative("m_Name").stringValue == name) have = true;
            if (have) continue;
            axes.arraySize++; var e = axes.GetArrayElementAtIndex(axes.arraySize - 1);
            e.FindPropertyRelative("m_Name").stringValue = name;
            foreach (var f in new[] { "descriptiveName", "descriptiveNegativeName", "negativeButton", "positiveButton", "altNegativeButton", "altPositiveButton" }) e.FindPropertyRelative(f).stringValue = "";
            e.FindPropertyRelative("gravity").floatValue = 0f; e.FindPropertyRelative("dead").floatValue = 0f; e.FindPropertyRelative("sensitivity").floatValue = 1f;
            e.FindPropertyRelative("snap").boolValue = false; e.FindPropertyRelative("invert").boolValue = false;
            e.FindPropertyRelative("type").intValue = 2; e.FindPropertyRelative("axis").intValue = n - 1; e.FindPropertyRelative("joyNum").intValue = 0;
            Debug.Log("Input axis added: " + name);
        }
        so.ApplyModifiedPropertiesWithoutUndo(); AssetDatabase.SaveAssets();
    }

    // macOS: one app that runs on both Apple Silicon and Intel Macs.
    [MenuItem("Quaker/Build Mac")]
    public static void BuildMac()
    {
        EnsureShaders();
        Directory.CreateDirectory("Builds/Mac");
        UnityEditor.OSXStandalone.UserBuildSettings.architecture = UnityEditor.Build.OSArchitecture.x64ARM64;
        PlayerSettings.defaultScreenWidth = 1280;
        PlayerSettings.defaultScreenHeight = 720;
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.resizableWindow = true;
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = "Builds/Mac/Quaker3D.app",
            target = BuildTarget.StandaloneOSX,
            options = BuildOptions.None
        });
        Debug.Log("Mac build result: " + report.summary.result + " errors=" + report.summary.totalErrors + " size=" + report.summary.totalSize);
        if (Application.isBatchMode && report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded) EditorApplication.Exit(1);
    }

    // Android tablets: a debug-signed APK (set QUAKER_ANDROID_X64=1 to add an x86_64 build for the emulator).
    [MenuItem("Quaker/Build Android")]
    public static void BuildAndroid()
    {
        EnsureShaders();
        Directory.CreateDirectory("Builds/Android");
        PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android, "net.wilbrown.quaker3d");
        PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
        bool x64 = System.Environment.GetEnvironmentVariable("QUAKER_ANDROID_X64") == "1";
        PlayerSettings.Android.targetArchitectures = x64 ? (AndroidArchitecture.ARM64 | AndroidArchitecture.X86_64) : AndroidArchitecture.ARM64;
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
        PlayerSettings.allowedAutorotateToPortrait = false; PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
        PlayerSettings.allowedAutorotateToLandscapeLeft = true; PlayerSettings.allowedAutorotateToLandscapeRight = true;
        PlayerSettings.Android.bundleVersionCode = 1;
        EditorUserBuildSettings.buildAppBundle = false;
        EditorUserBuildSettings.development = false;
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = x64 ? "Builds/Android/Quaker3D-emu.apk" : "Builds/Android/Quaker3D.apk",
            target = BuildTarget.Android,
            options = BuildOptions.None
        });
        Debug.Log("Android build result: " + report.summary.result + " errors=" + report.summary.totalErrors + " size=" + report.summary.totalSize);
        if (Application.isBatchMode && report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded) EditorApplication.Exit(1);
    }

    [MenuItem("Quaker/Build Windows")]
    public static void BuildWindows()
    {
        if (!File.Exists(ScenePath))
        {
            Directory.CreateDirectory("Assets/Scenes");
            var s = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorSceneManager.SaveScene(s, ScenePath);
        }
        EnsureShaders();
        PlayerSettings.defaultScreenWidth = 1280;
        PlayerSettings.defaultScreenHeight = 720;
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.resizableWindow = true;
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = "Builds/Windows/Quaker3D.exe",
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        });
        Debug.Log("Build result: " + report.summary.result + " size=" + report.summary.totalSize);
        if (Application.isBatchMode && report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded) EditorApplication.Exit(1);
    }
}

