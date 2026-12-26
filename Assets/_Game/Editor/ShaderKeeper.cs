using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// The game builds most of its materials in code (the realistic city, skin, hair, blood, particles, sky), so a phone
/// build would strip the shader variants it needs and draw nothing. These "keeper" materials, one per look the code
/// asks for, live in Resources so every needed variant ships. Run again if a new look is added (CommandWatcher: "keepshaders").
/// </summary>
public static class ShaderKeeper
{
    const string Dir = "Assets/_Game/Resources/ShaderKeep";

    [MenuItem("Titan Game/Make Shader Keeper Materials")]
    public static void Make()
    {
        Directory.CreateDirectory(Dir);
        void M(string name, string shader, System.Action<Material> setup = null)
        {
            var sh = Shader.Find(shader);
            if (sh == null) { Debug.LogWarning("[ShaderKeeper] no shader " + shader); return; }
            var m = new Material(sh) { name = name };
            setup?.Invoke(m);
            string p = $"{Dir}/{name}.mat";
            AssetDatabase.DeleteAsset(p);
            AssetDatabase.CreateAsset(m, p);
        }
        void Cut(Material m) { m.SetFloat("_AlphaClip", 1f); m.EnableKeyword("_ALPHATEST_ON"); m.SetFloat("_Cull", 0f); m.renderQueue = 2450; }
        void Nrm(Material m) { m.EnableKeyword("_NORMALMAP"); m.SetTexture("_BumpMap", Texture2D.normalTexture); }
        M("Keep_Lit", "Universal Render Pipeline/Lit");
        M("Keep_LitNormal", "Universal Render Pipeline/Lit", Nrm);
        M("Keep_LitCutout", "Universal Render Pipeline/Lit", Cut);
        M("Keep_LitCutoutNormal", "Universal Render Pipeline/Lit", m => { Cut(m); Nrm(m); });
        M("Keep_LitMetal", "Universal Render Pipeline/Lit", m => m.SetFloat("_Metallic", 1f));
        M("Keep_LitTransparent", "Universal Render Pipeline/Lit", m => { m.SetFloat("_Surface", 1f); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.renderQueue = 3000; });
        M("Keep_Unlit", "Universal Render Pipeline/Unlit");
        M("Keep_ParticlesUnlit", "Universal Render Pipeline/Particles/Unlit");
        M("Keep_ParticlesUnlitTransparent", "Universal Render Pipeline/Particles/Unlit", m => { m.SetFloat("_Surface", 1f); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.renderQueue = 3000; });
        M("Keep_ParticlesAdditive", "Universal Render Pipeline/Particles/Unlit", m => { m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 2f); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.renderQueue = 3000; });
        M("Keep_Realistic", "TitanGame/Realistic");
        M("Keep_Terrain", "TitanGame/Terrain", m => { });
        M("Keep_RealisticVC", "TitanGame/Realistic", m => { if (m.HasProperty("_UseVertexColor")) m.SetFloat("_UseVertexColor", 1f); });
        M("Keep_Toon", "TitanGame/Toon");
        M("Keep_Sky", "Skybox/Panoramic");
        M("Keep_Sprites", "Sprites/Default");
        AssetDatabase.SaveAssets();
        Debug.Log("[ShaderKeeper] keeper materials made");
        File.AppendAllText(Path.Combine(Application.dataPath, "..", "AutoTest", "build-ios.txt"), $"{System.DateTime.Now:HH:mm:ss}  shader keeper materials made\n");
    }
}
