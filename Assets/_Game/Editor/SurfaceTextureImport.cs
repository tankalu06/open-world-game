using UnityEditor;
using UnityEngine;

/// <summary>
/// Imports the packed photo-texture sheets in Resources/Surfaces as texture arrays (4 x 3 cells, one
/// surface per cell): the colour sheet in sRGB, the normal/roughness sheet as linear data.
/// </summary>
public class SurfaceTextureImport : AssetPostprocessor
{
    void OnPreprocessTexture()
    {
        if (!assetPath.Replace('\\', '/').Contains("/Resources/Surfaces/")) return;
        var ti = (TextureImporter)assetImporter;
        bool normal = assetPath.Contains("Normal");
        ti.textureType = TextureImporterType.Default;
        ti.textureShape = TextureImporterShape.Texture2DArray;
        var s = new TextureImporterSettings();
        ti.ReadTextureSettings(s);
        s.flipbookColumns = 4;
        s.flipbookRows = 3;
        s.textureShape = TextureImporterShape.Texture2DArray;
        ti.SetTextureSettings(s);
        ti.sRGBTexture = !normal;
        ti.mipmapEnabled = true;
        ti.wrapMode = TextureWrapMode.Repeat;
        ti.filterMode = FilterMode.Trilinear;
        ti.anisoLevel = 8;
        ti.maxTextureSize = 2048;
        ti.textureCompression = TextureImporterCompression.CompressedHQ;
        ti.alphaSource = normal ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
    }
}
