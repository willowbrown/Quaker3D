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

