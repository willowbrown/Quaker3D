using UnityEditor;
using UnityEngine;

// Import settings for the tree photographs: soft see-through edges, and distant trees keep their body when the mip levels shrink them.
public class QuakerTreeImport : AssetPostprocessor
{
    void OnPreprocessTexture()
    {
        if (!assetPath.StartsWith("Assets/Resources/Trees/")) return;
        var ti = (TextureImporter)assetImporter;
        ti.alphaSource = TextureImporterAlphaSource.FromInput; ti.alphaIsTransparency = true;
        ti.mipmapEnabled = true; ti.mipMapsPreserveCoverage = true; ti.alphaTestReferenceValue = 0.4f;
        ti.wrapMode = TextureWrapMode.Clamp; ti.filterMode = FilterMode.Trilinear; ti.anisoLevel = 2;
        ti.sRGBTexture = true; ti.textureCompression = TextureImporterCompression.CompressedHQ;
    }
}
