using UnityEngine;

/// <summary>
/// Makes sure the core game components exist when Play starts, even if they were never added in the
/// Inspector: TitanAI on every titan, PlayerHealth on the player, CameraShake on the main camera, GameFeel (sounds, slow-mo) and the MissionDirector (titan spawns, mission HUD).
/// Nothing to set up: it runs by itself.
/// </summary>
public static class GameBootstrap
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void FirstLoad()
    {
        // Also set things up every time a scene is (re)loaded, e.g. pressing R to retry a mission.
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
        Init();
    }

    static void OnSceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
    {
        if (mode == UnityEngine.SceneManagement.LoadSceneMode.Single) Init();
    }

    static bool mobileSet, postOff;
    /// <summary>True once post-processing has been switched off because it failed on this device.</summary>
    public static bool PostOff => postOff;
    static int renderFailures;
    static void Init()
    {
        var reader = Object.FindFirstObjectByType<InputReader>();
        if (reader != null && reader.GetComponent<TouchControls>() == null) reader.gameObject.AddComponent<TouchControls>();
        if (Application.isMobilePlatform && !mobileSet)
        {
            // Phones: draw at about 720 lines (sharp enough on a small screen, far lighter for the GPU, and the
            // HUD and menus come out a readable size), 60 fps, and never dim the screen mid-fight.
            mobileSet = true;
            float k = Mathf.Min(1f, 720f / Mathf.Max(1, Screen.height));
            Screen.SetResolution(Mathf.RoundToInt(Screen.width * k), Mathf.RoundToInt(Screen.height * k), true);
            Application.targetFrameRate = 60;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            Screen.orientation = ScreenOrientation.LandscapeLeft;
            Screen.autorotateToLandscapeLeft = Screen.autorotateToLandscapeRight = true;
            Screen.autorotateToPortrait = Screen.autorotateToPortraitUpsideDown = false;
            Screen.orientation = ScreenOrientation.AutoRotation;
            // Safety net: if the phone's post-processing keeps failing (a black screen), turn it off and keep playing.
            Application.logMessageReceived += (msg, stack, type) =>
            {
                if (type != LogType.Exception && type != LogType.Error) return;
                if (!msg.Contains("Render Graph Execution error") && !stack.Contains("PostProcessPass")) return;
                if (++renderFailures < 3 || postOff) return;
                postOff = true;
                foreach (var cam in Object.FindObjectsByType<Camera>(FindObjectsSortMode.None))
                {
                    var data = cam.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
                    if (data != null) data.renderPostProcessing = false;
                }
                Debug.LogWarning("[Mobile] post-processing failed on this device: turned it off");
            };
        }
        if (postOff)
            foreach (var cam in Object.FindObjectsByType<Camera>(FindObjectsSortMode.None))
            {
                var data = cam.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
                if (data != null) data.renderPostProcessing = false;
            }
        var player = Object.FindFirstObjectByType<PlayerController>();
        if (player != null && player.GetComponent<PlayerHealth>() == null) player.gameObject.AddComponent<PlayerHealth>();
        if (player != null && player.GetComponent<GearTricks>() == null) player.gameObject.AddComponent<GearTricks>();
        if (player != null && player.GetComponent<GearFX>() == null) player.gameObject.AddComponent<GearFX>();
        if (player != null && player.GetComponent<PlayerAvatar>() == null) player.gameObject.AddComponent<PlayerAvatar>();
        if (player != null && player.GetComponent<Shifter>() == null) player.gameObject.AddComponent<Shifter>();

        foreach (TitanBody t in Object.FindObjectsByType<TitanBody>(FindObjectsSortMode.None))
            if (t.GetComponent<TitanAI>() == null) t.gameObject.AddComponent<TitanAI>();

        if (Camera.main != null && Camera.main.GetComponent<CameraShake>() == null)
            Camera.main.gameObject.AddComponent<CameraShake>();
        if (Camera.main != null && Camera.main.GetComponent<GrabCloseUp>() == null)
            Camera.main.gameObject.AddComponent<GrabCloseUp>();
            Camera.main.gameObject.AddComponent<KillCam>();

        if (Object.FindFirstObjectByType<GameFeel>() == null)
            new GameObject("GameFeel").AddComponent<GameFeel>();

        if (Object.FindFirstObjectByType<DayNightCycle>() == null)
            new GameObject("DayNightCycle").AddComponent<DayNightCycle>();

        if (Object.FindFirstObjectByType<GraphicsStyle>() == null)
            new GameObject("GraphicsStyle").AddComponent<GraphicsStyle>();

        if (Object.FindFirstObjectByType<MissionDirector>() == null)
            new GameObject("MissionDirector").AddComponent<MissionDirector>();

        if (Object.FindFirstObjectByType<ControlsPanel>() == null)
            new GameObject("ControlsPanel").AddComponent<ControlsPanel>();

        if (Object.FindFirstObjectByType<UpgradeShop>() == null)
            new GameObject("UpgradeShop").AddComponent<UpgradeShop>();
    }
}
