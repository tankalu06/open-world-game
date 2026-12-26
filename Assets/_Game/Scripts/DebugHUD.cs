using UnityEngine;

/// <summary>
/// Temporary on-screen readout: FPS, speed, ground state, gas and both hooks.
/// Put it on the Player.
/// </summary>
public class DebugHUD : MonoBehaviour
{
    public PlayerController player;
    public InputReader input;
    public GasTank gas;
    public GasThrusters thrusters;

    GrappleHook[] hooks = new GrappleHook[0];
    float smoothedDelta = 1f / 60f;
    GUIStyle style;

    void Start()
    {
        if (player == null) player = FindFirstObjectByType<PlayerController>();
        if (input == null) input = FindFirstObjectByType<InputReader>();
        if (player != null)
        {
            if (gas == null) gas = player.GetComponent<GasTank>();
            if (thrusters == null) thrusters = player.GetComponent<GasThrusters>();
            hooks = player.GetComponentsInChildren<GrappleHook>();
        }
    }

    void Update()
    {
        smoothedDelta = Mathf.Lerp(smoothedDelta, Time.unscaledDeltaTime, 0.05f);
    }

    void OnGUI()
    {
        if (!ControlsPanel.ShowDebug) return;   // F1 shows the debug numbers
        if (style == null)
        {
            style = new GUIStyle(GUI.skin.label) { fontSize = 18 };
            style.normal.textColor = Color.white;
        }

        GUI.Box(new Rect(10, 10, 300, 215), GUIContent.none);
        float y = 15f;
        float fps = 1f / Mathf.Max(0.0001f, smoothedDelta);
        Line(ref y, $"FPS: {fps:0}");

        if (player != null)
        {
            Vector3 v = player.Body.linearVelocity;
            float horizontal = new Vector2(v.x, v.z).magnitude;
            Line(ref y, $"Speed: {player.Speed:0.0} m/s");
            Line(ref y, $"Horizontal: {horizontal:0.0}  Vertical: {v.y:0.0}");
            Line(ref y, $"Grounded: {(player.Grounded ? "yes" : "no")}" + (thrusters != null && thrusters.IsBoosting ? "   BOOST" : ""));
        }

        if (gas != null)
        {
            Line(ref y, $"Gas: {gas.Current:0}" + (gas.AtResupply ? "  (refilling)" : ""));
            // Gas bar
            var back = new Rect(20, y, 270, 12);
            Color old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.6f);
            GUI.DrawTexture(back, Texture2D.whiteTexture);
            GUI.color = gas.Fraction > 0.25f ? new Color(0.75f, 0.9f, 1f) : new Color(1f, 0.6f, 0.2f);
            GUI.DrawTexture(new Rect(back.x, back.y, back.width * gas.Fraction, back.height), Texture2D.whiteTexture);
            GUI.color = old;
            y += 18f;
        }

        foreach (GrappleHook h in hooks)
        {
            if (h == null) continue;
            string state = h.IsAttached ? $"rope {h.RopeLength:0.0} m" : h.CurrentState.ToString();
            Line(ref y, $"Hook {h.side}: {state}");
        }

        if (input != null && !input.MouseCaptured)
        {
            GUI.Label(new Rect(Screen.width / 2f - 170, Screen.height / 2f + 20, 340, 25),
                "Click to capture the mouse  ·  Esc to release", style);
        }
    }

    void Line(ref float y, string text)
    {
        GUI.Label(new Rect(20, y, 290, 25), text, style);
        y += 24f;
    }
}
