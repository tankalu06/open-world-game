using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Puts the iPhone build on a plugged-in iPhone without touching Xcode's window: finds your Apple ID team (from
/// Xcode's own settings once you've signed in there), finds the phone, builds and signs the Xcode project with
/// xcodebuild, installs it with devicectl and launches it. Runs in the background; progress in AutoTest/ios-deploy.txt.
/// CommandWatcher: "iosinfo" (what's signed in and plugged in) and "iosdeploy".
/// </summary>
public static class DeployiOS
{
    static string Root => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
    static string LogPath => Path.Combine(Root, "AutoTest", "ios-deploy.txt");
    static readonly object gate = new object();
    static void Note(string s) { lock (gate) File.AppendAllText(LogPath, $"{System.DateTime.Now:HH:mm:ss}  {s}\n"); }

    static string Run(string file, string args, int timeoutMs = 600000, bool logOutput = false)
    {
        var psi = new ProcessStartInfo(file, args) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Root };
        var sb = new StringBuilder();
        using (var p = new Process { StartInfo = psi })
        {
            p.OutputDataReceived += (_, e) => { if (e.Data == null) return; lock (sb) sb.AppendLine(e.Data); if (logOutput && Interesting(e.Data)) Note("   " + e.Data.Trim()); };
            p.ErrorDataReceived += (_, e) => { if (e.Data == null) return; lock (sb) sb.AppendLine(e.Data); if (logOutput && Interesting(e.Data)) Note("   " + e.Data.Trim()); };
            p.Start(); p.BeginOutputReadLine(); p.BeginErrorReadLine();
            if (!p.WaitForExit(timeoutMs)) { try { p.Kill(); } catch { } sb.AppendLine("(timed out)"); }
            p.WaitForExit();
            sb.AppendLine($"(exit {p.ExitCode})");
        }
        return sb.ToString();
    }
    static bool Interesting(string l) => l.Contains("error") || l.Contains("warning: ") && l.Contains("sign") || l.Contains("BUILD ") || l.Contains("Signing") || l.Contains("Provision") || l.Contains("** ");

    static string Team()
    {
        // Xcode keeps the signed-in teams in its preferences.
        string t = Run("/usr/bin/defaults", "read com.apple.dt.Xcode IDEProvisioningTeamByIdentifier", 20000);
        var m = Regex.Match(t, @"teamID\s*=\s*""?([A-Z0-9]{10})""?");
        if (!m.Success) { t = Run("/usr/bin/defaults", "read com.apple.dt.Xcode IDEProvisioningTeams", 20000); m = Regex.Match(t, @"teamID\s*=\s*""?([A-Z0-9]{10})""?"); }
        return m.Success ? m.Groups[1].Value : null;
    }

    static string Phone(out string name)
    {
        // A real, connected iPhone from devicectl's table (never a simulator).
        name = null;
        string t = Run("/usr/bin/xcrun", "devicectl list devices", 60000);
        foreach (var line in t.Split('\n'))
        {
            if (line.Contains("simulated") || line.StartsWith("Name") || line.StartsWith("---")) continue;
            var m = Regex.Match(line, @"([0-9A-Fa-f]{8}-[0-9A-Fa-f]{16}|[0-9A-Fa-f]{8}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{12})");
            if (!m.Success || line.Contains("unavailable") || line.Contains("Simulator")) continue;
            name = line.Substring(0, Mathf.Max(0, line.IndexOf("  "))).Trim();
            return m.Groups[1].Value;
        }
        return null;
    }

    /// <summary>Relaunch the game on the phone with its console attached for ~30 s and save what it prints.</summary>
    public static void Console()
    {
        File.WriteAllText(LogPath, "");
        new System.Threading.Thread(() =>
        {
            string udid = Phone(out string name);
            if (udid == null) { Note("STOPPED: no iPhone found"); return; }
            Note("relaunching with console on " + name);
            string o = Run("/usr/bin/xcrun", $"devicectl device process launch --console --terminate-existing --device {udid} com.tanishkalutota.thelastwall", 35000);
            File.WriteAllText(Path.Combine(Root, "Builds", "ios-console.txt"), o);
            Note("CONSOLE DONE (" + o.Length + " chars)");
        }).Start();
    }

    /// <summary>Put the self-check flag on the phone, relaunch, wait, and copy the results back to Builds/phonecheck.</summary>
    public static void PhoneCheck()
    {
        File.WriteAllText(LogPath, "");
        new System.Threading.Thread(() =>
        {
            string udid = Phone(out string name);
            if (udid == null) { Note("STOPPED: no iPhone found"); return; }
            const string app = "com.tanishkalutota.thelastwall";
            string flag = Path.Combine(Root, "Builds", "phonecheck.txt");
            File.WriteAllText(flag, "go");
            Note(Run("/usr/bin/xcrun", $"devicectl device copy to --device {udid} --domain-type appDataContainer --domain-identifier {app} --source \"{flag}\" --destination Documents/phonecheck.txt", 60000).Trim());
            Note(Run("/usr/bin/xcrun", $"devicectl device process launch --terminate-existing --device {udid} {app}", 60000).Trim());
            Note("waiting for the self-check...");
            System.Threading.Thread.Sleep(40000);
            string dest = Path.Combine(Root, "Builds", "phonecheck", System.DateTime.Now.ToString("HHmmss"));
            Directory.CreateDirectory(dest);
            foreach (var f in new[] { "log.txt", "1_menu.jpg", "2_play.jpg", "3_run.jpg", "4_nobatch.jpg", "5_noshadow.jpg", "6_hdrflip.jpg", "7_nodepthtex.jpg", "8_cubes.jpg", "10_expedition.jpg", "11_gallop.jpg" })
                Note(f + ": " + Run("/usr/bin/xcrun", $"devicectl device copy from --device {udid} --domain-type appDataContainer --domain-identifier {app} --source Documents/phonecheck/{f} --destination \"{Path.Combine(dest, f)}\"", 60000).Trim().Replace("\n", " "));
            File.WriteAllText(Path.Combine(Root, "Builds", "phonecheck", "latest.txt"), dest);
            Note("PHONECHECK DONE " + dest);
        }).Start();
    }

    /// <summary>Run "xcrun" with the arguments in AutoTest/xcrun.txt ({udid} is replaced) and write the output to AutoTest/xcrun-out.txt.</summary>
    public static void XcrunFromFile()
    {
        new System.Threading.Thread(() =>
        {
            string args = File.ReadAllText(Path.Combine(Root, "AutoTest", "xcrun.txt")).Trim().Replace("{udid}", Phone(out _) ?? "");
            string outp = Run("/usr/bin/xcrun", args, 120000);
            File.WriteAllText(Path.Combine(Root, "AutoTest", "xcrun-out.txt"), System.DateTime.Now.ToString("HH:mm:ss") + "  xcrun " + args + "\n" + outp + "\nXCRUN DONE\n");
        }).Start();
    }

    /// <summary>Run AutoTest/mac.sh with bash on the Mac (not the sandbox), output to AutoTest/mac-out.txt.</summary>
    public static void MacShell()
    {
        new System.Threading.Thread(() =>
        {
            string outPath = Path.Combine(Root, "AutoTest", "mac-out.txt");
            File.WriteAllText(outPath, System.DateTime.Now.ToString("HH:mm:ss") + "  running mac.sh\n");
            string outp = Run("/bin/bash", "\"" + Path.Combine(Root, "AutoTest", "mac.sh") + "\"", 1500000);
            File.AppendAllText(outPath, outp + "\nMAC DONE " + System.DateTime.Now.ToString("HH:mm:ss") + "\n");
        }).Start();
    }

    public static void Info()
    {
        File.WriteAllText(LogPath, "");
        new System.Threading.Thread(() =>
        {
            Note("xcode: " + Run("/usr/bin/xcodebuild", "-version", 30000).Replace("\n", " "));
            string team = Team();
            Note(team != null ? $"Apple ID team: {team}" : "Apple ID team: none yet (sign in to Xcode: Settings > Accounts > +)");
            Note("devices: " + Regex.Replace(Run("/usr/bin/xcrun", "devicectl list devices", 60000), @"\s+\n", "\n").Trim());
            Note("xctrace: " + Run("/usr/bin/xcrun", "xctrace list devices", 60000).Trim());
            string usb = Run("/usr/sbin/system_profiler", "SPUSBDataType SPUSBHostDataType", 60000);
            Note("usb iPhone: " + (usb.Contains("iPhone") ? "YES" : "no") + (usb.Contains("iPhone") ? " :: " + usb.Substring(System.Math.Max(0, usb.IndexOf("iPhone") - 10), System.Math.Min(300, usb.Length - System.Math.Max(0, usb.IndexOf("iPhone") - 10))).Replace("\n", " | ") : ""));
            Note("INFO DONE");
        }).Start();
    }

    public static void Deploy()
    {
        File.WriteAllText(LogPath, "");
        string proj = Path.Combine(Root, "Builds", "iOS", "Unity-iPhone.xcodeproj");
        string derived = Path.Combine(Root, "Builds", "iOSDerived");
        new System.Threading.Thread(() =>
        {
            try
            {
                string team = Team();
                if (team == null) { Note("STOPPED: no Apple ID in Xcode yet (Xcode > Settings > Accounts > + > Apple ID)."); return; }
                string udid = Phone(out string name);
                if (udid == null) { Note("STOPPED: no iPhone found. Plug it in, unlock it and tap Trust."); return; }
                Note($"team {team}, phone {name} ({udid})");
                Note("building and signing (the first time takes a few minutes)...");
                string outp = Run("/usr/bin/xcodebuild",
                    $"-project \"{proj}\" -scheme Unity-iPhone -configuration Release -destination \"id={udid}\" -derivedDataPath \"{derived}\" " +
                    $"-allowProvisioningUpdates -allowProvisioningDeviceRegistration DEVELOPMENT_TEAM={team} CODE_SIGN_STYLE=Automatic ENABLE_USER_SCRIPT_SANDBOXING=NO ENABLE_MODULE_VERIFIER=NO CLANG_ENABLE_EXPLICIT_MODULES=NO CLANG_WARN_QUOTED_INCLUDE_IN_FRAMEWORK_HEADER=NO GCC_TREAT_WARNINGS_AS_ERRORS=NO build", 3600000, true);
                File.WriteAllText(Path.Combine(Root, "Builds", "xcodebuild.log"), outp);
                if (!outp.Contains("** BUILD SUCCEEDED **")) { Note("BUILD FAILED (full log: Builds/xcodebuild.log)"); return; }
                string app = Path.Combine(derived, "Build", "Products", "Release-iphoneos", "TheLastWall.app");
                if (!Directory.Exists(app)) foreach (var d in Directory.GetDirectories(Path.Combine(derived, "Build", "Products", "Release-iphoneos"), "*.app")) app = d;
                Note("installing " + Path.GetFileName(app) + " on the phone...");
                string inst = Run("/usr/bin/xcrun", $"devicectl device install app --device {udid} \"{app}\"", 600000);
                Note(inst.Trim());
                if (!inst.Contains("App installed")) { Note("INSTALL FAILED"); return; }
                Note("launching...");
                string launch = Run("/usr/bin/xcrun", $"devicectl device process launch --device {udid} com.tanishkalutota.thelastwall", 120000);
                Note(launch.Trim());
                Note(launch.Contains("Launched") ? "DEPLOY DONE: the game is running on the phone" : "INSTALLED (open The Last Wall on the phone; if it says Untrusted Developer: Settings > General > VPN & Device Management > trust your Apple ID)");
            }
            catch (System.Exception e) { Note("ERROR " + e.Message); }
        }).Start();
    }
}
