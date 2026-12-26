using System.Collections;
using System.IO;
using System.Text;
using UnityEngine;

/// <summary>
/// Self-check for the phone build. If the file "phonecheck.txt" is in the app's Documents folder at launch (put there
/// from the Mac with devicectl), the game checks itself: which shaders and textures work on this device, where the
/// camera and player are, what's drawn, and screenshots of the menu, the start of a mission and running with the
/// stick. Everything goes to Documents/phonecheck/ for the Mac to copy back. Does nothing otherwise.
/// </summary>
public class PhoneCheck : MonoBehaviour
{
    static string Dir => Path.Combine(Application.persistentDataPath, "phonecheck");
    readonly StringBuilder log = new StringBuilder();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        string flag = Path.Combine(Application.persistentDataPath, "phonecheck.txt");
        if (!File.Exists(flag)) return;
        File.Delete(flag);
        var go = new GameObject("PhoneCheck");
        DontDestroyOnLoad(go);
        go.AddComponent<PhoneCheck>();
    }

    // Rendering experiments: each changes one thing and takes a screenshot, to find why lit objects don't draw.
    IEnumerator Experiments()
    {
        var urp = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
        var ground = GameObject.Find("Ground");
        if (ground != null && ground.TryGetComponent(out Renderer gr))
            L($"ground: shader {gr.sharedMaterial.shader.name}, queue {gr.sharedMaterial.renderQueue}, passes {gr.sharedMaterial.passCount}, keywords [{string.Join(" ", gr.sharedMaterial.shaderKeywords)}], visible {gr.isVisible}, bounds {gr.bounds.center} {gr.bounds.size}, layer {ground.layer}, cull mask {(Camera.main.cullingMask & (1 << ground.layer)) != 0}");
        L($"urp: shadows dist {(urp != null ? urp.shadowDistance : -1)}, hdr {(urp != null && urp.supportsHDR)}, msaa {(urp != null ? urp.msaaSampleCount : -1)}, srp batcher {UnityEngine.Rendering.GraphicsSettings.useScriptableRenderPipelineBatching}, depth tex {(urp != null && urp.supportsCameraDepthTexture)}, opaque tex {(urp != null && urp.supportsCameraOpaqueTexture)}");
        UnityEngine.Rendering.GraphicsSettings.useScriptableRenderPipelineBatching = false;
        yield return new WaitForSecondsRealtime(0.5f); yield return Shot("4_nobatch");
        UnityEngine.Rendering.GraphicsSettings.useScriptableRenderPipelineBatching = true;
        if (urp != null) { float sd = urp.shadowDistance; urp.shadowDistance = 0f; yield return new WaitForSecondsRealtime(0.5f); yield return Shot("5_noshadow"); urp.shadowDistance = sd; }
        if (urp != null) { bool h = urp.supportsHDR; urp.supportsHDR = !h; yield return new WaitForSecondsRealtime(0.5f); yield return Shot("6_hdrflip"); urp.supportsHDR = h; }
        if (urp != null) { bool d = urp.supportsCameraDepthTexture, o = urp.supportsCameraOpaqueTexture; urp.supportsCameraDepthTexture = false; urp.supportsCameraOpaqueTexture = false; yield return new WaitForSecondsRealtime(0.5f); yield return Shot("7_nodepthtex"); urp.supportsCameraDepthTexture = d; urp.supportsCameraOpaqueTexture = o; }
        var unlit = new Material(Shader.Find("Universal Render Pipeline/Unlit")); unlit.color = new Color(0.8f, 0.3f, 0.2f);
        var lit = new Material(Shader.Find("Universal Render Pipeline/Lit")); lit.color = new Color(0.3f, 0.8f, 0.3f);
        var cam = Camera.main;
        var a = GameObject.CreatePrimitive(PrimitiveType.Cube); a.transform.position = cam.transform.position + cam.transform.forward * 5f - cam.transform.right * 1.5f; a.GetComponent<Renderer>().sharedMaterial = unlit; Destroy(a.GetComponent<Collider>());
        var b = GameObject.CreatePrimitive(PrimitiveType.Cube); b.transform.position = cam.transform.position + cam.transform.forward * 5f + cam.transform.right * 1.5f; b.GetComponent<Renderer>().sharedMaterial = lit; Destroy(b.GetComponent<Collider>());
        var c = GameObject.CreatePrimitive(PrimitiveType.Cube); c.transform.position = cam.transform.position + cam.transform.forward * 5f + cam.transform.up * 1.5f; Destroy(c.GetComponent<Collider>());
        if (ground != null) c.GetComponent<Renderer>().sharedMaterial = ground.GetComponent<Renderer>().sharedMaterial;
        yield return new WaitForSecondsRealtime(0.3f); yield return Shot("8_cubes");
        L($"cameras: {Camera.allCamerasCount}: " + string.Join(", ", System.Array.ConvertAll(Camera.allCameras, k => $"{k.name} depth {k.depth} clear {k.clearFlags} target {(k.targetTexture != null)} rect {k.rect}")));
        var cd = cam.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
        if (cd != null) L($"cam data: type {cd.renderType}, stack {cd.cameraStack?.Count}, depth tex {cd.requiresDepthTexture}, renderer? , fog {RenderSettings.fog} {RenderSettings.fogMode} {RenderSettings.fogDensity} {RenderSettings.fogStartDistance}-{RenderSettings.fogEndDistance}, sky {(RenderSettings.skybox != null ? RenderSettings.skybox.shader.name : "none")}");
        var sky = RenderSettings.skybox; RenderSettings.skybox = null; var cf = cam.clearFlags; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.magenta;
        yield return new WaitForSecondsRealtime(0.4f); yield return Shot("9_nosky");
        RenderSettings.skybox = sky; cam.clearFlags = cf;
        bool fog = RenderSettings.fog; RenderSettings.fog = false; yield return new WaitForSecondsRealtime(0.4f); yield return Shot("10_nofog"); RenderSettings.fog = fog;
        if (urp != null) { float rs = urp.renderScale; urp.renderScale = 1f; yield return new WaitForSecondsRealtime(0.4f); yield return Shot("11_scale1"); urp.renderScale = rs; }
        if (urp != null) { int m = urp.msaaSampleCount; urp.msaaSampleCount = 4; yield return new WaitForSecondsRealtime(0.4f); yield return Shot("12_msaa4"); urp.msaaSampleCount = m; }
        if (cd != null) { cd.requiresDepthTexture = true; if (urp != null) urp.supportsCameraDepthTexture = true; yield return new WaitForSecondsRealtime(0.4f); yield return Shot("13_depthtex"); }
        float near = cam.nearClipPlane, far = cam.farClipPlane; cam.nearClipPlane = 0.3f; cam.farClipPlane = 1000f; yield return new WaitForSecondsRealtime(0.4f); yield return Shot("14_clip"); cam.nearClipPlane = near; cam.farClipPlane = far;
        foreach (var mb in FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None)) if (mb.GetType().Name == "DayNightCycle") mb.enabled = false;
        yield return new WaitForSecondsRealtime(0.4f); yield return Shot("15_nodaynight");
    }

    void L(string s) { log.AppendLine($"{Time.realtimeSinceStartup:0.0}  {s}"); Debug.Log("[PhoneCheck] " + s); File.WriteAllText(Path.Combine(Dir, "log.txt"), log.ToString()); }

    IEnumerator Start()
    {
        Directory.CreateDirectory(Dir);
        L($"device {SystemInfo.deviceModel}, GPU {SystemInfo.graphicsDeviceName} ({SystemInfo.graphicsDeviceType}), screen {Screen.width}x{Screen.height}, quality {QualitySettings.names[QualitySettings.GetQualityLevel()]}, RP {(UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline != null ? UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline.name : "none")}");
        L($"texture arrays supported {SystemInfo.supports2DArrayTextures}, max texture {SystemInfo.maxTextureSize}");
        foreach (var n in new[] { "TitanGame/Realistic", "TitanGame/Toon", "Universal Render Pipeline/Lit", "Universal Render Pipeline/Unlit", "Universal Render Pipeline/Particles/Unlit", "Skybox/Panoramic", "Sprites/Default" })
        { var sh = Shader.Find(n); L($"shader {n}: {(sh == null ? "MISSING" : sh.isSupported ? "ok" : "NOT SUPPORTED")}"); }
        var alb = Resources.Load<Texture2DArray>("Surfaces/SurfaceAlbedoArray");
        L($"surface albedo array: {(alb != null ? alb.width + "x" + alb.height + "x" + alb.depth + " " + alb.format : "MISSING (not loaded as an array)")}");
        yield return new WaitForSecondsRealtime(4f);
        Report("menu");
        yield return Shot("1_menu");
        var md = FindAnyObjectByType<MissionDirector>();
        if (md != null) { md.StartMission(MissionDirector.MissionType.Training); L("started Training"); }
        yield return null; Cutscene.SkipNow();
        yield return new WaitForSecondsRealtime(4f);
        Report("training start");
        yield return Shot("2_play");
        // Run forward with the stick for two seconds.
        var fs = new System.Collections.Generic.List<TouchControls.Finger>(); TouchControls.TestFingers = fs;
        Vector2 o = new Vector2(Screen.width * 0.15f, Screen.height * 0.3f);
        fs.Add(new TouchControls.Finger { id = 1, phase = UnityEngine.InputSystem.TouchPhase.Began, pos = o });
        yield return null;
        for (float t = 0f; t < 2f; t += Time.unscaledDeltaTime)
        { fs.Clear(); fs.Add(new TouchControls.Finger { id = 1, phase = UnityEngine.InputSystem.TouchPhase.Moved, pos = o + new Vector2(0f, Screen.height * 0.1f) }); yield return null; }
        fs.Clear(); fs.Add(new TouchControls.Finger { id = 1, phase = UnityEngine.InputSystem.TouchPhase.Ended, pos = o }); yield return null;
        TouchControls.TestFingers = null;
        Report("after running");
        yield return Shot("3_run");
        // The expedition: the frontier, the horse, frame rate out on the plains.
        var md2 = FindAnyObjectByType<MissionDirector>();
        if (md2 != null)
        {
            md2.StartMission(MissionDirector.MissionType.Expedition1);
            yield return null; Cutscene.SkipNow();
            yield return new WaitForSecondsRealtime(3f);
            int frames = 0; float t0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t0 < 3f) { frames++; yield return null; }
            L($"expedition: {frames / 3f:0} fps, post {(Camera.main.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>()?.renderPostProcessing)}");
            yield return Shot("10_expedition");
            Horse.TestCall = true; yield return new WaitForSecondsRealtime(5f);
            Horse.TestMount = true; yield return null; yield return null;
            Horse.UseTestMove = true; Horse.TestMove = new Vector2(0f, 1f); Horse.TestGallop = true;
            yield return new WaitForSecondsRealtime(4f);
            frames = 0; t0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t0 < 2f) { frames++; yield return null; }
            L($"galloping: {frames / 2f:0} fps, ridden {Horse.Ridden}");
            yield return Shot("11_gallop");
            Horse.UseTestMove = false;
        }
        L("DONE");
    }

    void Report(string when)
    {
        var cam = Camera.main;
        var player = FindAnyObjectByType<PlayerController>();
        L($"--- {when}: timeScale {Time.timeScale}, menu {InputReader.MenuOpen}, touch {TouchInput.Active}");
        if (cam != null)
        {
            var data = cam.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            L($"camera at {cam.transform.position} looking {cam.transform.forward}, near {cam.nearClipPlane} far {cam.farClipPlane}, fov {cam.fieldOfView:0}, post {(data != null ? data.renderPostProcessing.ToString() : "?")}, enabled {cam.enabled}");
            int vis = 0, total = 0; var shaders = new System.Collections.Generic.Dictionary<string, int>();
            foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (!r.enabled) continue; total++;
                if (r.isVisible) vis++;
                var m = r.sharedMaterial; string k = m == null ? "(no material)" : m.shader == null ? "(no shader)" : m.shader.name + (m.shader.isSupported ? "" : " NOT SUPPORTED");
                shaders.TryGetValue(k, out int c); shaders[k] = c + 1;
            }
            L($"renderers {total}, visible to the camera {vis}");
            foreach (var kv in shaders) L($"   {kv.Value} x {kv.Key}");
            if (Physics.Raycast(cam.transform.position, cam.transform.forward, out RaycastHit hit, 500f)) L($"camera looks at {hit.collider.name} {hit.distance:0} m away");
            else L("camera looks at nothing solid within 500 m");
        }
        if (player != null) L($"player at {player.transform.position}, grounded {player.Grounded}, velocity {player.Body.linearVelocity}");
    }

    IEnumerator Shot(string name)
    {
        yield return new WaitForEndOfFrame();
        var tex = ScreenCapture.CaptureScreenshotAsTexture();
        File.WriteAllBytes(Path.Combine(Dir, name + ".jpg"), tex.EncodeToJPG(80));
        Destroy(tex);
        L("screenshot " + name);
    }
}
