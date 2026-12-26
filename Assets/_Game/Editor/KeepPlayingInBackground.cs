#if UNITY_EDITOR
using UnityEditor;

/// <summary>
/// Editor-only helper: keeps Play mode ticking at full speed even when the Unity window
/// isn't focused (used for automated overnight testing). Toggle it from the Titan Game menu.
/// </summary>
[InitializeOnLoad]
public static class KeepPlayingInBackground
{
    const string Key = "TitanGame.KeepPlayingInBackground";

    static KeepPlayingInBackground()
    {
        EditorApplication.update += Tick;
    }

    static void Tick()
    {
        if (EditorApplication.isPlaying && !EditorApplication.isPaused && EditorPrefs.GetBool(Key, true))
            EditorApplication.QueuePlayerLoopUpdate();
    }

    [MenuItem("Titan Game/Keep Playing In Background")]
    static void Toggle() => EditorPrefs.SetBool(Key, !EditorPrefs.GetBool(Key, true));

    [MenuItem("Titan Game/Keep Playing In Background", true)]
    static bool ToggleValidate()
    {
        Menu.SetChecked("Titan Game/Keep Playing In Background", EditorPrefs.GetBool(Key, true));
        return true;
    }
}
#endif
