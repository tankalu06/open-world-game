using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem.EnhancedTouch;
using ETouch = UnityEngine.InputSystem.EnhancedTouch.Touch;

/// <summary>What the on-screen controls are doing this frame; InputReader merges it with keyboard, mouse and pad.</summary>
public static class TouchInput
{
    public static bool Active;                 // touch controls are showing
    public static Vector2 Move;                // left thumb stick, 0..1
    public static Vector2 LookDelta;           // degrees this frame
    public static bool GasHeld, HookLeftHeld, HookRightHeld, ReelHeld;
    public static bool GasPressed, SlashPressed, StrikePressed, SwapPressed, DrawPressed, FlipPressed, BackFlipPressed, ReelPressed, PausePressed, MountPressed, CallPressed;
    public static bool HorseButtons;           // the HORSE / CALL buttons show only where there's a horse
    public static void ClearPresses() { GasPressed = SlashPressed = StrikePressed = SwapPressed = DrawPressed = FlipPressed = BackFlipPressed = ReelPressed = PausePressed = MountPressed = CallPressed = false; }
}

/// <summary>
/// Phone controls, laid out for two thumbs in landscape:
///  - LEFT half: a thumb stick that appears wherever you put your thumb (move / steer in the air).
///  - RIGHT half: drag anywhere that isn't a button to look around.
///  - Buttons (right thumb): GAS (hold: boost / jump), L and R hooks (hold, like Q and E), SLASH, LOCK (lock-on strike),
///    REEL (hold: reel in on a rope; tap in the air with no rope: twist), flips ↻ / ↺, and small DRAW, SWAP and pause buttons.
/// Shows itself on phones and tablets; in the editor press F8 to try it (the mouse acts as a finger).
/// Added by GameBootstrap. The layout scales with the screen's height, so it suits any phone.
/// </summary>
[DefaultExecutionOrder(-110)]   // before InputReader reads it
public class TouchControls : MonoBehaviour
{
    [Tooltip("Degrees of camera turn per screen-height of finger drag")]
    public float lookSensitivity = 160f;
    public static bool ForceOn;   // editor preview (F8) and tests
    /// <summary>Auto-test: when set, these fingers are used instead of the real screen.</summary>
    public static List<Finger> TestFingers;

    public enum Ctrl { None, Stick, Look, Gas, HookL, HookR, Slash, Lock, Reel, Flip, BackFlip, Draw, Swap, Pause, Mount, Call }
    struct Button { public Ctrl id; public Vector2 centre; public float radius; public string label; public bool hold; }
    readonly List<Button> buttons = new List<Button>();
    readonly Dictionary<int, Ctrl> owner = new Dictionary<int, Ctrl>();
    readonly Dictionary<int, Vector2> stickOrigin = new Dictionary<int, Vector2>();
    readonly HashSet<Ctrl> held = new HashSet<Ctrl>();
    Vector2 stickBase, stickKnob; bool stickShown;
    Texture2D disc, ring;
    float layoutW, layoutH;
    bool mouseFinger;

    /// <summary>One finger this frame (screen pixels, origin bottom-left like Unity's touch positions).</summary>
    public struct Finger { public int id; public UnityEngine.InputSystem.TouchPhase phase; public Vector2 pos, delta; }
    readonly List<Finger> fingers = new List<Finger>();

    void OnEnable() { if (!EnhancedTouchSupport.enabled) EnhancedTouchSupport.Enable(); }

    bool ShouldShow() => ForceOn || Application.isMobilePlatform;

    void Update()
    {
#if UNITY_EDITOR
        var kb = UnityEngine.InputSystem.Keyboard.current;
        if (kb != null && kb.f8Key.wasPressedThisFrame) ForceOn = !ForceOn;
#endif
        TouchInput.Active = ShouldShow() && !InputReader.MenuOpen;
        if (!ShouldShow()) { Release(); return; }
        fingers.Clear();
        if (TestFingers != null) { Process(TestFingers, Screen.width, Screen.height); return; }
        foreach (var t in ETouch.activeTouches)
            fingers.Add(new Finger { id = t.touchId, phase = t.phase, pos = t.screenPosition, delta = t.delta });
#if UNITY_EDITOR
        // In the editor the mouse is one finger.
        var m = UnityEngine.InputSystem.Mouse.current;
        if (ForceOn && m != null && fingers.Count == 0)
        {
            Vector2 p = m.position.ReadValue();
            if (m.leftButton.wasPressedThisFrame) { mouseFinger = true; fingers.Add(new Finger { id = 999, phase = UnityEngine.InputSystem.TouchPhase.Began, pos = p }); }
            else if (mouseFinger && m.leftButton.isPressed) fingers.Add(new Finger { id = 999, phase = UnityEngine.InputSystem.TouchPhase.Moved, pos = p, delta = m.delta.ReadValue() });
            else if (mouseFinger) { mouseFinger = false; fingers.Add(new Finger { id = 999, phase = UnityEngine.InputSystem.TouchPhase.Ended, pos = p }); }
        }
#endif
        Process(fingers, Screen.width, Screen.height);
    }

    void Release()
    {
        owner.Clear(); held.Clear(); stickShown = false;
        TouchInput.Move = TouchInput.LookDelta = Vector2.zero;
        TouchInput.GasHeld = TouchInput.HookLeftHeld = TouchInput.HookRightHeld = TouchInput.ReelHeld = false;
    }

    void Layout(float w, float h)
    {
        if (Mathf.Approximately(w, layoutW) && Mathf.Approximately(h, layoutH) && buttons.Count > 0) return;
        layoutW = w; layoutH = h;
        buttons.Clear();
        float u = h / 10f;   // one unit = a tenth of the screen height
        void B(Ctrl id, float fromRight, float fromBottom, float r, string label, bool hold) =>
            buttons.Add(new Button { id = id, centre = new Vector2(w - fromRight * u, fromBottom * u), radius = r * u, label = label, hold = hold });
        B(Ctrl.Gas, 1.7f, 1.7f, 1.15f, "GAS", true);
        B(Ctrl.HookR, 1.5f, 4.35f, 0.85f, "R", true);
        B(Ctrl.HookL, 4.3f, 1.45f, 0.85f, "L", true);
        B(Ctrl.Slash, 3.85f, 3.75f, 0.8f, "SLASH", false);
        B(Ctrl.Lock, 6.3f, 1.2f, 0.65f, "LOCK", false);
        B(Ctrl.Reel, 3.3f, 5.95f, 0.65f, "REEL", true);
        B(Ctrl.Flip, 1.3f, 6.65f, 0.55f, "FLIP", false);
        B(Ctrl.BackFlip, 2.05f, 8.0f, 0.5f, "BACK", false);
        B(Ctrl.Draw, 6.0f, 3.1f, 0.5f, "DRAW", false);
        B(Ctrl.Swap, 5.6f, 5.0f, 0.5f, "SWAP", false);
        buttons.Add(new Button { id = Ctrl.Call, centre = new Vector2(2.0f * u, h - 0.75f * u), radius = 0.5f * u, label = "CALL", hold = false });
        buttons.Add(new Button { id = Ctrl.Mount, centre = new Vector2(3.35f * u, h - 0.75f * u), radius = 0.5f * u, label = "HORSE", hold = false });
        buttons.Add(new Button { id = Ctrl.Pause, centre = new Vector2(0.75f * u, h - 0.75f * u), radius = 0.5f * u, label = "II", hold = false });
    }

    Ctrl HitButton(Vector2 p)
    {
        Ctrl best = Ctrl.None; float bestD = float.MaxValue;
        foreach (var b in buttons)
        {
            if ((b.id == Ctrl.Mount || b.id == Ctrl.Call) && !TouchInput.HorseButtons) continue;
            float d = Vector2.Distance(p, b.centre);
            if (d < b.radius * 1.15f && d < bestD) { bestD = d; best = b.id; }   // a little generous: thumbs are fat
        }
        return best;
    }

    /// <summary>Turns this frame's fingers into control state. Public so the auto-test can drive it with made-up touches.</summary>
    public void Process(List<Finger> fs, float w, float h)
    {
        Layout(w, h);
        TouchInput.ClearPresses();
        TouchInput.LookDelta = Vector2.zero;
        Vector2 move = Vector2.zero; bool stickActive = false;
        foreach (var f in fs)
        {
            bool began = f.phase == UnityEngine.InputSystem.TouchPhase.Began;
            bool ended = f.phase == UnityEngine.InputSystem.TouchPhase.Ended || f.phase == UnityEngine.InputSystem.TouchPhase.Canceled;
            if (began || !owner.ContainsKey(f.id))
            {
                Ctrl c = HitButton(f.pos);
                if (c == Ctrl.None) c = f.pos.x < w * 0.42f ? Ctrl.Stick : Ctrl.Look;
                owner[f.id] = c;
                if (c == Ctrl.Stick) stickOrigin[f.id] = f.pos;
                else if (c != Ctrl.Look) Press(c);
            }
            Ctrl mine = owner[f.id];
            if (mine == Ctrl.Stick)
            {
                Vector2 o = stickOrigin[f.id];
                float range = h * 0.13f;
                Vector2 d = f.pos - o;
                // The base follows a thumb that strays too far, so you never run out of stick.
                if (d.magnitude > range) { o = f.pos - d.normalized * range; stickOrigin[f.id] = o; d = f.pos - o; }
                move = d / range; stickActive = !ended;
                stickBase = o; stickKnob = f.pos;
            }
            else if (mine == Ctrl.Look && !began)
            {
                TouchInput.LookDelta += new Vector2(f.delta.x, f.delta.y) / h * lookSensitivity;
            }
            if (ended) { if (mine != Ctrl.Stick && mine != Ctrl.Look) held.Remove(mine); owner.Remove(f.id); stickOrigin.Remove(f.id); }
        }
        // Fingers that vanished without an end event (the app lost focus): let go of everything they held.
        var live = new HashSet<int>(); foreach (var f in fs) live.Add(f.id);
        var gone = new List<int>(); foreach (var kv in owner) if (!live.Contains(kv.Key)) gone.Add(kv.Key);
        foreach (int id in gone) { held.Remove(owner[id]); owner.Remove(id); stickOrigin.Remove(id); }
        stickShown = stickActive;
        TouchInput.Move = stickActive ? Vector2.ClampMagnitude(move, 1f) : Vector2.zero;
        TouchInput.GasHeld = held.Contains(Ctrl.Gas);
        TouchInput.HookLeftHeld = held.Contains(Ctrl.HookL);
        TouchInput.HookRightHeld = held.Contains(Ctrl.HookR);
        TouchInput.ReelHeld = held.Contains(Ctrl.Reel);
    }

    void Press(Ctrl c)
    {
        foreach (var b in buttons) if (b.id == c && b.hold) held.Add(c);
        switch (c)
        {
            case Ctrl.Gas: TouchInput.GasPressed = true; break;
            case Ctrl.Slash: TouchInput.SlashPressed = true; break;
            case Ctrl.Lock: TouchInput.StrikePressed = true; break;
            case Ctrl.Swap: TouchInput.SwapPressed = true; break;
            case Ctrl.Draw: TouchInput.DrawPressed = true; break;
            case Ctrl.Flip: TouchInput.FlipPressed = true; break;
            case Ctrl.BackFlip: TouchInput.BackFlipPressed = true; break;
            case Ctrl.Reel: TouchInput.ReelPressed = true; break;
            case Ctrl.Pause: TouchInput.PausePressed = true; break;
            case Ctrl.Mount: TouchInput.MountPressed = true; break;
            case Ctrl.Call: TouchInput.CallPressed = true; break;
        }
    }

    public Vector2 ButtonCentre(Ctrl c) { foreach (var b in buttons) if (b.id == c) return b.centre; return Vector2.zero; }

    // ---------------------------------------------------------------- drawing
    Texture2D Circle(bool filled)
    {
        const int S = 128;
        var t = new Texture2D(S, S, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(S / 2f, S / 2f)) / (S / 2f);
                float a = filled ? Mathf.Clamp01((1f - d) * 30f) * Mathf.Lerp(0.55f, 0.35f, d)
                                 : Mathf.Clamp01((1f - d) * 30f) * Mathf.Clamp01((d - 0.86f) * 30f);
                t.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        t.Apply();
        return t;
    }

    // ---- Pause (the II button): Resume or Quit to the mission menu ----
    public static bool Paused { get; private set; }
    public static void Resume() { Paused = false; InputReader.MenuOpen = false; Time.timeScale = 1f; }
    void LateUpdate()
    {
        if (TouchInput.PausePressed && !Paused) { Paused = true; InputReader.MenuOpen = true; Time.timeScale = 0f; }
    }
    void PausePanel()
    {
        float w = Screen.width, h = Screen.height, bw = h * 0.5f, bh = h * 0.12f;
        GUI.color = new Color(0f, 0f, 0f, 0.6f); GUI.DrawTexture(new Rect(0, 0, w, h), Texture2D.whiteTexture); GUI.color = Color.white;
        var st = new GUIStyle(GUI.skin.button) { fontSize = Mathf.RoundToInt(h * 0.04f), fontStyle = FontStyle.Bold };
        if (GUI.Button(new Rect((w - bw) / 2f, h * 0.35f, bw, bh), "RESUME", st)) { Paused = false; InputReader.MenuOpen = false; Time.timeScale = 1f; }
        if (GUI.Button(new Rect((w - bw) / 2f, h * 0.35f + bh * 1.3f, bw, bh), "QUIT TO MENU", st))
        {
            Paused = false; InputReader.MenuOpen = false; Time.timeScale = 1f;
            UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex);
        }
    }

    GUIStyle label;
    void OnGUI()
    {
        if (Paused) { PausePanel(); return; }
        if (!TouchInput.Active || Event.current.type != EventType.Repaint) return;
        if (disc == null) { disc = Circle(true); ring = Circle(false); }
        if (label == null) label = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
        float h = Screen.height;
        label.fontSize = Mathf.RoundToInt(h * 0.026f);
        foreach (var b in buttons)
        {
            if ((b.id == Ctrl.Mount || b.id == Ctrl.Call) && !TouchInput.HorseButtons) continue;
            bool on = held.Contains(b.id);
            Rect r = new Rect(b.centre.x - b.radius, h - b.centre.y - b.radius, b.radius * 2f, b.radius * 2f);
            GUI.color = new Color(0.08f, 0.1f, 0.12f, on ? 0.75f : 0.45f); GUI.DrawTexture(r, disc);
            GUI.color = b.id == Ctrl.HookL ? new Color(0.45f, 0.8f, 1f, 0.9f) : b.id == Ctrl.HookR ? new Color(1f, 0.78f, 0.35f, 0.9f) : new Color(1f, 1f, 1f, on ? 0.95f : 0.6f);
            GUI.DrawTexture(r, ring);
            GUI.color = new Color(1f, 1f, 1f, 0.9f);
            GUI.Label(r, b.label, label);
        }
        if (stickShown)
        {
            float R = h * 0.13f, k = h * 0.055f;
            GUI.color = new Color(0.08f, 0.1f, 0.12f, 0.35f); GUI.DrawTexture(new Rect(stickBase.x - R, h - stickBase.y - R, R * 2f, R * 2f), disc);
            GUI.color = new Color(1f, 1f, 1f, 0.5f); GUI.DrawTexture(new Rect(stickBase.x - R, h - stickBase.y - R, R * 2f, R * 2f), ring);
            GUI.color = new Color(1f, 1f, 1f, 0.7f); GUI.DrawTexture(new Rect(stickKnob.x - k, h - stickKnob.y - k, k * 2f, k * 2f), disc);
        }
        GUI.color = Color.white;
    }
}
