#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Lets Claude drive the editor without the menus (works while the Mac's screen is locked).
/// Write one command into AutoTest/command.txt; the editor picks it up within a second, deletes it,
/// and appends what it did to AutoTest/command-log.txt.
/// Commands: refresh, missions, world, gameplay, bosses, newest, gaps, stop, save, status.
/// </summary>
[InitializeOnLoad]
public static class CommandWatcher
{
    static double next;
    static readonly string Folder = Path.Combine(Directory.GetCurrentDirectory(), "AutoTest");
    static string CmdFile => Path.Combine(Folder, "command.txt");
    static string LogFile => Path.Combine(Folder, "command-log.txt");

    static CommandWatcher()
    {
        EditorApplication.update += Poll;
        // Never recompile in the middle of someone's play session (it can hang the editor): wait until Play stops.
        EditorPrefs.SetInt("ScriptCompilationDuringPlay", 1);
        Note($"watcher loaded (compiling={EditorApplication.isCompiling}, playing={EditorApplication.isPlaying})");
    }

    static void Note(string s)
    {
        try { Directory.CreateDirectory(Folder); File.AppendAllText(LogFile, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss}  {s}\n"); } catch { }
    }

    static void Poll()
    {
        if (EditorApplication.timeSinceStartup < next) return;
        next = EditorApplication.timeSinceStartup + 1.0;
        if (!File.Exists(CmdFile)) return;
        string cmd;
        try { cmd = File.ReadAllText(CmdFile).Trim().ToLowerInvariant(); File.Delete(CmdFile); }
        catch (Exception e) { Note("could not read command: " + e.Message); return; }
        if (cmd.Length == 0) return;
        if (EditorApplication.isCompiling || EditorApplication.isUpdating) { Note($"'{cmd}' ignored: editor is compiling"); return; }
        bool playing = EditorApplication.isPlaying;
        switch (cmd)
        {
            case "refresh": if (Busy(cmd, playing)) break; AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport); Note("refreshed"); break;
            case "stop": EditorApplication.isPlaying = false; Note("stopped play mode"); break;
            case "save": EditorApplication.ExecuteMenuItem("File/Save"); AssetDatabase.SaveAssets(); Note("saved scene and assets"); break;
            case "status": Note($"status: playing={playing}, paused={EditorApplication.isPaused}"); break;
            case "world": if (Busy(cmd, playing)) break; AutoTestMenu.Run(); Note("started world auto-test"); break;
            case "missions": if (Busy(cmd, playing)) break; AutoTestMenu.RunMissions(); Note("started mission tests"); break;
            case "gameplay": if (Busy(cmd, playing)) break; AutoTestMenu.RunSim(); Note("started gameplay simulation"); break;
            case "bosses": if (Busy(cmd, playing)) break; AutoTestMenu.RunBossSim(); Note("started boss simulation"); break;
            case "newest": if (Busy(cmd, playing)) break; AutoTestMenu.RunNewestBossSim(); Note("started newest boss simulation"); break;
            case "walls": if (Busy(cmd, playing)) break; AutoTestMenu.RunWalls(); Note("started wall and rubble test"); break;
            case "menushots": if (Busy(cmd, playing)) break; AutoTestMenu.RunMenuShots(); Note("started menu screenshots"); break;
            case "charshots": if (Busy(cmd, playing)) break; AutoTestMenu.RunCharacterShots(); Note("started character shots"); break;
            case "tricks": if (Busy(cmd, playing)) break; AutoTestMenu.RunTricks(); Note("started gear tricks test"); break;
            case "trials": if (Busy(cmd, playing)) break; AutoTestMenu.RunTrials(); Note("started gear trials test"); break;
            case "buildios": if (playing) { Note("'buildios' ignored: stop Play mode first"); break; } Note("starting iPhone build"); BuildiOS.Build(); break;
            case "iosinfo": DeployiOS.Info(); Note("checking Xcode and devices"); break;
            case "keepshaders": ShaderKeeper.Make(); Note("made shader keeper materials"); break;
            case "qualitymobile": QualitySettings.SetQualityLevel(0, true); Note("editor quality: Mobile"); break;
            case "qualitypc": QualitySettings.SetQualityLevel(1, true); Note("editor quality: PC"); break;
            case "phonecheck": DeployiOS.PhoneCheck(); Note("running the phone self-check"); break;
            case "xcrun": DeployiOS.XcrunFromFile(); Note("running xcrun"); break;
            case "mac": DeployiOS.MacShell(); Note("running mac.sh"); break;
            case "buildsim": BuildiOS.BuildSim(); Note("built for the simulator"); break;
            case "ioslog": DeployiOS.Console(); Note("capturing the phone's console"); break;
            case "iosdeploy": DeployiOS.Deploy(); Note("deploying to the iPhone"); break;
            case "tiers": if (Busy(cmd, playing)) break; AutoTestMenu.RunTiers(); Note("started tiers test"); break;
            case "ride": if (Busy(cmd, playing)) break; AutoTestMenu.RunRide(); Note("started ride test"); break;
            case "shifter": if (Busy(cmd, playing)) break; AutoTestMenu.RunShifter(); Note("started shifter test"); break;
            case "bones": if (Busy(cmd, playing)) break; AutoTestMenu.RunBones(); Note("started bonefields test"); break;
            case "coast": if (Busy(cmd, playing)) break; AutoTestMenu.RunCoast(); Note("started salt coast test"); break;
            case "drowned": if (Busy(cmd, playing)) break; AutoTestMenu.RunDrowned(); Note("started drowned city test"); break;
            case "expedition": if (Busy(cmd, playing)) break; AutoTestMenu.RunExpedition(); Note("started expedition test"); break;
            case "touch": if (Busy(cmd, playing)) break; AutoTestMenu.RunTouch(); Note("started touch controls test"); break;
            case "killcam": if (Busy(cmd, playing)) break; AutoTestMenu.RunKillCam(); Note("started kill shot test"); break;
            case "crush": if (Busy(cmd, playing)) break; AutoTestMenu.RunCrush(); Note("started house collapse test"); break;
            case "gaps": if (Busy(cmd, playing)) break; AutoTestMenu.RunGaps(); Note("started gap scan"); break;
            default: Note($"unknown command '{cmd}'"); break;
        }
    }

    static bool Busy(string cmd, bool playing)
    {
        if (!playing) return false;
        Note($"'{cmd}' ignored: already in play mode");
        return true;
    }
}
#endif
