using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

public static class QuakerIconSetup
{
    [MenuItem("Quaker/Apply Game Icon")]
    public static void Apply()
    {
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Icons/QuakerIcon.png");
        if (tex == null) { Debug.LogError("Assets/Icons/QuakerIcon.png missing"); return; }
        var target = NamedBuildTarget.Unknown; // "Default Icon"
        int n = PlayerSettings.GetIcons(target, IconKind.Application).Length;
        var icons = new Texture2D[Mathf.Max(n, 1)];
        for (int i = 0; i < icons.Length; i++) icons[i] = tex;
        PlayerSettings.SetIcons(target, icons, IconKind.Application);
        PlayerSettings.productName = "Quaker 3D";
        AssetDatabase.SaveAssets();
        Debug.Log("Quaker icon applied.");
    }
}

