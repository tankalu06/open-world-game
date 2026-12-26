using UnityEditor;

/// <summary>
/// The realistic character models (MakeHuman bodies exported from Blender, in Resources/Characters, named
/// *Real.fbx): imported as Humanoid so any humanoid animation or the procedural rig can drive them, with
/// their embedded textures and URP materials.
/// </summary>
public class CharacterModelImport : AssetPostprocessor
{
    void OnPreprocessTexture()
    {
        string p = assetPath.Replace('\\', '/');
        if (p.Contains("/Resources/Nature/"))
        {
            // Sea and foliage textures: the ripple map is a normal map, foam is a mask, the rest are alpha-cut cards.
            var tn = (TextureImporter)assetImporter;
            if (p.EndsWith("OceanNormal.png")) tn.textureType = TextureImporterType.NormalMap;
            else if (p.EndsWith("Foam.png")) { tn.sRGBTexture = false; tn.wrapMode = UnityEngine.TextureWrapMode.Repeat; }
            else { tn.alphaIsTransparency = true; tn.mipmapEnabled = true; tn.mipMapsPreserveCoverage = true; tn.alphaTestReferenceValue = 0.45f; }
            if (p.EndsWith("OceanNormal.png")) tn.wrapMode = UnityEngine.TextureWrapMode.Repeat;
            return;
        }
        if (!(p.Contains("/Resources/Characters/") || p.Contains("/Resources/FX/") || p.Contains("/Resources/Animals/")) || !p.Contains("Textures/")) return;
        var ti = (TextureImporter)assetImporter;
        bool normal = p.Contains("_normal") || p.EndsWith("_n.png");
        if (normal) ti.textureType = TextureImporterType.NormalMap;
        ti.maxTextureSize = 2048;
        ti.textureCompression = TextureImporterCompression.CompressedHQ;
        ti.alphaIsTransparency = !normal;
    }

    void OnPreprocessModel()
    {
        string p = assetPath.Replace('\\', '/');
        if (p.Contains("/Resources/Animals/") && p.EndsWith(".fbx"))
        {
            // Animals (the horse): a legacy-animated rig with its clips (Idle, Walk, Trot, GallopBones) and its morph targets.
            var ai = (ModelImporter)assetImporter;
            ai.animationType = ModelImporterAnimationType.Legacy;
            ai.importAnimation = true;
            ai.importBlendShapes = true;
            ai.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            ai.globalScale = 1f;
            ai.isReadable = false;
            ai.resampleCurves = true;
            ai.animationCompression = ModelImporterAnimationCompression.Optimal;
            return;
        }
        if (!p.Contains("/Resources/Characters/") || !p.EndsWith("Real.fbx")) return;
        var mi = (ModelImporter)assetImporter;
        mi.animationType = ModelImporterAnimationType.Human;
        mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        mi.importAnimation = false;
        mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
        mi.materialLocation = ModelImporterMaterialLocation.InPrefab;
        mi.importBlendShapes = p.Contains("HookwardenLead");   // the lead's face expressions (Angry, Shout); titans have none
        mi.isReadable = true;   // the harness reads the body's surface to fit its straps
        mi.globalScale = 1f;
    }
}
