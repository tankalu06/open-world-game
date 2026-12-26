#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

/// <summary>Titan Game > Run Auto-Test: presses Play and runs the AutoTest checks (report in AutoTest/report.txt).</summary>
public static class AutoTestMenu
{
    [MenuItem("Titan Game/Run Auto-Test")]
    public static void Run()
    {
        if (EditorApplication.isPlaying) { Debug.LogWarning("[AutoTest] Stop Play mode first."); return; }
        PlayerPrefs.SetInt(AutoTest.PrefKey, 1);
        PlayerPrefs.Save();
        EditorApplication.isPlaying = true;
    }

    [MenuItem("Titan Game/Run Gameplay Simulation")]
    public static void RunSim()
    {
        if (EditorApplication.isPlaying) { Debug.LogWarning("[AutoTest] Stop Play mode first."); return; }
        PlayerPrefs.SetInt(AutoTest.PrefKey, 4);
        PlayerPrefs.Save();
        EditorApplication.isPlaying = true;
    }

    [MenuItem("Titan Game/Run Boss Simulation")]
    public static void RunBossSim()
    {
        if (EditorApplication.isPlaying) { Debug.LogWarning("[AutoTest] Stop Play mode first."); return; }
        PlayerPrefs.SetInt(AutoTest.PrefKey, 5);
        PlayerPrefs.Save();
        EditorApplication.isPlaying = true;
    }

    [MenuItem("Titan Game/Run Newest Boss Simulation")]
    public static void RunNewestBossSim()
    {
        if (EditorApplication.isPlaying) { Debug.LogWarning("[AutoTest] Stop Play mode first."); return; }
        PlayerPrefs.SetInt(AutoTest.PrefKey, 6);
        PlayerPrefs.Save();
        EditorApplication.isPlaying = true;
    }

    [MenuItem("Titan Game/Run Gap Scan")]
    public static void RunGaps()
    {
        if (EditorApplication.isPlaying) { Debug.LogWarning("[AutoTest] Stop Play mode first."); return; }
        PlayerPrefs.SetInt(AutoTest.PrefKey, 3);
        PlayerPrefs.Save();
        EditorApplication.isPlaying = true;
    }

    [MenuItem("Titan Game/Run Wall and Rubble Test")]
    public static void RunWalls()
    {
        if (EditorApplication.isPlaying) { Debug.LogWarning("[AutoTest] Stop Play mode first."); return; }
        PlayerPrefs.SetInt(AutoTest.PrefKey, 7);
        PlayerPrefs.Save();
        EditorApplication.isPlaying = true;
    }

    [MenuItem("Titan Game/Take Menu Screenshots")]
    public static void RunMenuShots()
    {
        if (EditorApplication.isPlaying) { Debug.LogWarning("[AutoTest] Stop Play mode first."); return; }
        PlayerPrefs.SetInt(AutoTest.PrefKey, 8);
        PlayerPrefs.Save();
        EditorApplication.isPlaying = true;
    }

    [MenuItem("Titan Game/Take Character Shots")]
    public static void RunCharacterShots()
    {
        if (EditorApplication.isPlaying) { Debug.LogWarning("[AutoTest] Stop Play mode first."); return; }
        PlayerPrefs.SetInt(AutoTest.PrefKey, 9);
        PlayerPrefs.Save();
        EditorApplication.isPlaying = true;
    }

    [MenuItem("Titan Game/Run Gear Tricks Test")]
    public static void RunTricks()
    {
        if (EditorApplication.isPlaying) { Debug.LogWarning("[AutoTest] Stop Play mode first."); return; }
        PlayerPrefs.SetInt(AutoTest.PrefKey, 10);
        PlayerPrefs.Save();
        EditorApplication.isPlaying = true;
    }

    [MenuItem("Titan Game/Run Touch Controls Test")]
    public static void RunTiers()
    {
        if (EditorApplication.isPlaying) { Debug.LogWarning("[AutoTest] Stop Play mode first."); return; }
        PlayerPrefs.SetInt(AutoTest.PrefKey, 20);
        PlayerPrefs.Save();
        EditorApplication.isPlaying = true;
    }
    public static void RunRide()
    {
        if (EditorApplication.isPlaying) { Debug.LogWarning("[AutoTest] Stop Play mode first."); return; }
        PlayerPrefs.SetInt(AutoTest.PrefKey, 19);
        PlayerPrefs.Save();
        EditorApplication.isPlaying = true;
    }
    public static void RunShifter()
    {
        if (EditorApplication.isPlaying) { Debug.LogWarning("[AutoTest] Stop Play mode first."); return; }
        PlayerPrefs.SetInt(AutoTest.PrefKey, 18);
        PlayerPrefs.Save();
        EditorApplication.isPlaying = true;
    }
    public static void RunBones()
    {
        if (EditorApplication.isPlaying) { Debug.LogWarning("[AutoTest] Stop Play mode first."); return; }
        PlayerPrefs.SetInt(AutoTest.PrefKey, 17);
        PlayerPrefs.Save();
        EditorApplication.isPlaying = true;
    }

    public static void RunCoast()
    {
        if (EditorApplication.isPlaying) { Debug.LogWarning("[AutoTest] Stop Play mode first."); return; }
        PlayerPrefs.SetInt(AutoTest.PrefKey, 21);
        PlayerPrefs.Save();
        EditorApplication.isPlaying = true;
    }
    public static void RunDrowned()
    {
        if (EditorApplication.isPlaying) { Debug.LogWarning("[AutoTest] Stop Play mode first."); return; }
        PlayerPrefs.SetInt(AutoTest.PrefKey, 16);
        PlayerPrefs.Save();
        EditorApplication.isPlaying = true;
    }

    public static void RunExpedition()
    {
        if (EditorApplication.isPlaying) { Debug.LogWarning("[AutoTest] Stop Play mode first."); return; }
        PlayerPrefs.SetInt(AutoTest.PrefKey, 15);
        PlayerPrefs.Save();
        EditorApplication.isPlaying = true;
    }

    public static void RunTouch()
    {
        if (EditorApplication.isPlaying) { Debug.LogWarning("[AutoTest] Stop Play mode first."); return; }
        PlayerPrefs.SetInt(AutoTest.PrefKey, 14);
        PlayerPrefs.Save();
        EditorApplication.isPlaying = true;
    }

    [MenuItem("Titan Game/Run Kill Shot Test")]
    public static void RunKillCam()
    {
        if (EditorApplication.isPlaying) { Debug.LogWarning("[AutoTest] Stop Play mode first."); return; }
        PlayerPrefs.SetInt(AutoTest.PrefKey, 13);
        PlayerPrefs.Save();
        EditorApplication.isPlaying = true;
    }

    [MenuItem("Titan Game/Run House Collapse Test")]
    public static void RunCrush()
    {
        if (EditorApplication.isPlaying) { Debug.LogWarning("[AutoTest] Stop Play mode first."); return; }
        PlayerPrefs.SetInt(AutoTest.PrefKey, 12);
        PlayerPrefs.Save();
        EditorApplication.isPlaying = true;
    }

    [MenuItem("Titan Game/Run Gear Trials Test")]
    public static void RunTrials()
    {
        if (EditorApplication.isPlaying) { Debug.LogWarning("[AutoTest] Stop Play mode first."); return; }
        PlayerPrefs.SetInt(AutoTest.PrefKey, 11);
        PlayerPrefs.Save();
        EditorApplication.isPlaying = true;
    }

    [MenuItem("Titan Game/Run Mission Tests")]
    public static void RunMissions()
    {
        if (EditorApplication.isPlaying) { Debug.LogWarning("[AutoTest] Stop Play mode first."); return; }
        PlayerPrefs.SetInt(AutoTest.PrefKey, 2);
        PlayerPrefs.Save();
        EditorApplication.isPlaying = true;
    }
}
#endif
