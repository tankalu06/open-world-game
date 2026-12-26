using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// Builds the iPhone version as an Xcode project in TitanGame/Builds/iOS, then switches the editor back to Mac.
/// Open Builds/iOS/Unity-iPhone.xcodeproj in Xcode, pick your Apple ID team under Signing, plug in the phone, press Run.
/// Writes progress to AutoTest/build-ios.txt. Menu: Titan Game/Build iPhone (Xcode project); CommandWatcher: "buildios".
/// </summary>
public static class BuildiOS
{
    static string Log => Path.Combine(Application.dataPath, "..", "AutoTest", "build-ios.txt");
    static void Note(string s) { File.AppendAllText(Log, $"{System.DateTime.Now:HH:mm:ss}  {s}\n"); Debug.Log("[BuildiOS] " + s); }

    [MenuItem("Titan Game/Build iPhone (Xcode project)")]
    public static void Build() => BuildFor(false);
    /// <summary>The same build for the iOS Simulator on this Mac (Builds/iOSSim), to test the phone version unattended.</summary>
    public static void BuildSim() => BuildFor(true);

    static void BuildFor(bool sim)
    {
        File.WriteAllText(Log, "");
        if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.iOS, BuildTarget.iOS))
        {
            Note("FAILED: iOS Build Support isn't installed. In Unity Hub: Installs > (this Unity) > Add modules > iOS Build Support.");
            return;
        }
        // Input: both systems, so the menus (drawn with Unity's immediate-mode GUI) get phone taps as clicks.
        var ps = Unsupported.GetSerializedAssetInterfaceSingleton("PlayerSettings");
        var so = new SerializedObject(ps);
        var aih = so.FindProperty("activeInputHandler");
        if (aih != null && aih.intValue != 2) { aih.intValue = 2; so.ApplyModifiedProperties(); Note("input handling set to Both"); }
        // Fog is switched on in code (DayNightCycle), not in the scene, so builds must keep every fog variant of every
        // shader, or everything that uses fog silently doesn't draw on the phone (that was the 'only sky' bug).
        var gs = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset")[0]);
        void SetInt(string prop, int v) { var p = gs.FindProperty(prop); if (p != null) p.intValue = v; }
        SetInt("m_FogStripping", 1); SetInt("m_FogKeepLinear", 1); SetInt("m_FogKeepExp", 1); SetInt("m_FogKeepExp2", 1);
        gs.ApplyModifiedProperties(); AssetDatabase.SaveAssets();
        Note("fog variants: keep all");
        PlayerSettings.strictShaderVariantMatching = false;   // a missing variant falls back to the nearest one instead of drawing magenta
        // The app itself.
        PlayerSettings.companyName = "Tanish Kalutota";
        PlayerSettings.productName = "The Last Wall";
        PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.iOS, "com.tanishkalutota.thelastwall");
        PlayerSettings.bundleVersion = "0.1";
        PlayerSettings.iOS.buildNumber = System.DateTime.Now.ToString("yyMMddHHmm");
        PlayerSettings.iOS.targetOSVersionString = "15.0";
        PlayerSettings.iOS.targetDevice = iOSTargetDevice.iPhoneAndiPad;
        PlayerSettings.iOS.appleEnableAutomaticSigning = true;
        PlayerSettings.iOS.requiresFullScreen = true;
        PlayerSettings.iOS.hideHomeButton = true;
        PlayerSettings.iOS.deferSystemGesturesMode = UnityEngine.iOS.SystemGestureDeferMode.All;   // edge swipes don't yank you out mid-fight
        PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.iOS, ScriptingImplementation.IL2CPP);
        PlayerSettings.SetArchitecture(UnityEditor.Build.NamedBuildTarget.iOS, 1);   // ARM64
        // Landscape only, either way round.
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
        PlayerSettings.allowedAutorotateToLandscapeLeft = true;
        PlayerSettings.allowedAutorotateToLandscapeRight = true;
        PlayerSettings.allowedAutorotateToPortrait = false;
        PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
        PlayerSettings.statusBarHidden = true;

        PlayerSettings.iOS.sdkVersion = sim ? iOSSdkVersion.SimulatorSDK : iOSSdkVersion.DeviceSDK;
        if (sim) PlayerSettings.iOS.simulatorSdkArchitecture = AppleMobileArchitectureSimulator.ARM64;
        string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Builds", sim ? "iOSSim" : "iOS"));
        Directory.CreateDirectory(outDir);
        var scenes = System.Array.ConvertAll(EditorBuildSettings.scenes, s => s.path);
        Note($"building {scenes.Length} scene(s) for iPhone into {outDir} (the first iOS build re-imports textures for the phone: this can take a while)");
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = scenes, locationPathName = outDir, target = BuildTarget.iOS, targetGroup = BuildTargetGroup.iOS, options = BuildOptions.None
        });
        var sum = report.summary;
        Note($"RESULT: {sum.result}  ({sum.totalErrors} errors, {sum.totalWarnings} warnings, {sum.totalTime.TotalMinutes:0.0} min, {sum.totalSize / (1024 * 1024)} MB)");
        if (sum.result != BuildResult.Succeeded)
            foreach (var step in report.steps) foreach (var m in step.messages) if (m.type == LogType.Error || m.type == LogType.Exception) Note("  error: " + m.content);
        else Note("Xcode project: " + Path.Combine(outDir, "Unity-iPhone.xcodeproj"));
        PlayerSettings.iOS.sdkVersion = iOSSdkVersion.DeviceSDK;
        // Back to the Mac so Play in the editor stays as it was.
        EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Standalone, BuildTarget.StandaloneOSX);
        Note("switched the editor back to Mac");
    }
}
