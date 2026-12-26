using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Story framework (brief M4: "cutscenes, dialogue, mission scripting"). Plays a cutscene: the game
/// pauses, black letterbox bars slide in, the camera drifts slowly around a point of interest, and
/// lines of dialogue type out with the speaker's name. Click / Space / Enter advances, Esc skips.
/// Usage: Cutscene.Play(lines, focusPoint, onFinished).
/// </summary>
[DefaultExecutionOrder(160)] // after PlayerCamera and GrabCloseUp, so the cutscene camera wins
public class Cutscene : MonoBehaviour
{
    public struct Line
    {
        public string speaker;
        public string text;
        public Color colour;
        public Line(string speaker, string text, Color colour) { this.speaker = speaker; this.text = text; this.colour = colour; }
    }

    public static bool Playing => instance != null && instance.active;

    static Cutscene instance;
    List<Line> lines;
    int index;
    float typed;           // characters revealed
    float bars;            // letterbox 0..1
    bool active, closing;
    Vector3 focus;
    float orbit;
    System.Action onDone;
    float savedTimeScale = 1f;
    Camera cam;

    /// <summary>Auto-test: end the current cutscene straight away (runs its finish callback).</summary>
    public static void SkipNow()
    {
        if (instance != null && instance.active) instance.Finish();
    }

    public static void Play(List<Line> script, Vector3 focusPoint, System.Action onFinished = null)
    {
        if (instance == null) instance = new GameObject("Cutscene").AddComponent<Cutscene>();
        instance.Begin(script, focusPoint, onFinished);
    }

    void Begin(List<Line> script, Vector3 focusPoint, System.Action onFinished)
    {
        lines = script;
        index = 0;
        typed = 0f;
        focus = focusPoint;
        orbit = Random.Range(0f, 360f);
        onDone = onFinished;
        active = true;
        closing = false;
        savedTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
        Time.timeScale = 0f;
        cam = Camera.main;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = false;
    }

    void Update()
    {
        if (!active) return;
        float dt = Time.unscaledDeltaTime;
        bars = Mathf.MoveTowards(bars, closing ? 0f : 1f, dt * 2.5f);
        if (closing)
        {
            if (bars <= 0f) Finish();
            return;
        }

        Line line = lines[index];
        typed = Mathf.Min(line.text.Length, typed + dt * 45f);

        var kb = UnityEngine.InputSystem.Keyboard.current;
        var mouse = UnityEngine.InputSystem.Mouse.current;
        bool next = (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame))
                 || (mouse != null && mouse.leftButton.wasPressedThisFrame)
                 || (UnityEngine.InputSystem.Touchscreen.current != null && UnityEngine.InputSystem.Touchscreen.current.primaryTouch.press.wasPressedThisFrame);   // a tap on a phone
        bool skip = kb != null && kb.escapeKey.wasPressedThisFrame;
        if (skip) { closing = true; return; }
        if (next)
        {
            if (typed < line.text.Length) typed = line.text.Length;          // first press: finish the line
            else if (++index >= lines.Count) closing = true;                  // then: next line
            else typed = 0f;
        }
    }

    void LateUpdate()
    {
        if (!active || cam == null) return;
        // A slow, drifting crane shot around the point of interest.
        orbit += Time.unscaledDeltaTime * 6f;
        float r = 38f, h = 16f + Mathf.Sin(orbit * 0.05f) * 4f;
        Vector3 pos = focus + Quaternion.Euler(0f, orbit, 0f) * new Vector3(0f, h, -r);
        float w = Mathf.SmoothStep(0f, 1f, bars);
        cam.transform.SetPositionAndRotation(Vector3.Lerp(cam.transform.position, pos, w),
            Quaternion.Slerp(cam.transform.rotation, Quaternion.LookRotation(focus + Vector3.up * 8f - pos), w));
    }

    void Finish()
    {
        active = false;
        Time.timeScale = savedTimeScale;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        System.Action done = onDone;
        onDone = null;
        done?.Invoke();
    }

    void OnGUI()
    {
        if (!active && bars <= 0f) return;
        float w = Screen.width, h = Screen.height, bh = h * 0.13f * Mathf.SmoothStep(0f, 1f, bars);
        GUI.depth = -100;
        GUI.color = Color.black;
        GUI.DrawTexture(new Rect(0, 0, w, bh), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(0, h - bh, w, bh), Texture2D.whiteTexture);
        GUI.color = Color.white;
        if (!active || closing || bars < 0.95f) return;

        Line line = lines[index];
        float bw = Mathf.Min(820f, w - 60f), bx = (w - bw) * 0.5f, by = h - bh - 120f;
        GUI.color = new Color(0f, 0f, 0f, 0.6f);
        GUI.DrawTexture(new Rect(bx, by, bw, 108f), Texture2D.whiteTexture);
        GUI.color = line.colour;
        GUI.Label(new Rect(bx + 16f, by + 8f, bw, 24f), line.speaker.ToUpper(), new GUIStyle(GUI.skin.label) { fontSize = 15, fontStyle = FontStyle.Bold });
        GUI.color = Color.white;
        string shown = line.text.Substring(0, Mathf.Clamp((int)typed, 0, line.text.Length));
        GUI.Label(new Rect(bx + 16f, by + 32f, bw - 32f, 72f), shown, new GUIStyle(GUI.skin.label) { fontSize = 18, wordWrap = true });
        GUI.color = new Color(1f, 1f, 1f, 0.5f);
        GUI.Label(new Rect(bx, by + 110f, bw, 20f), "Click / Space: next    Esc: skip", new GUIStyle(GUI.skin.label) { fontSize = 12, alignment = TextAnchor.MiddleRight });
        GUI.color = Color.white;
    }
}
