using UnityEngine;

/// <summary>
/// Crosshair plus two anchor markers: L and R rings sit exactly where each hook will land.
/// No ring = nothing in range for that hook. Put it on the Main Camera.
/// </summary>
public class AimReticle : MonoBehaviour
{
    public GrappleSettings settings;
    public PlayerController player;
    public Color leftColour = new Color(0.45f, 0.85f, 1f, 1f);
    public Color rightColour = new Color(1f, 0.75f, 0.3f, 1f);
    public Color crosshairColour = new Color(1f, 1f, 1f, 0.7f);

    Camera cam;
    GrappleHook leftHook, rightHook;
    bool leftValid, rightValid;
    AimAssist.Result leftResult, rightResult;
    Texture2D ring;
    GUIStyle labelStyle;

    void Start()
    {
        cam = GetComponent<Camera>();
        if (cam == null) cam = Camera.main;
        if (player == null) player = FindFirstObjectByType<PlayerController>();
        if (settings == null) settings = ScriptableObject.CreateInstance<GrappleSettings>();
        if (player != null)
        {
            foreach (GrappleHook h in player.GetComponentsInChildren<GrappleHook>())
            {
                if (h.side == GrappleHook.Side.Left) leftHook = h;
                else rightHook = h;
            }
        }
        ring = MakeRingTexture();
    }

    void LateUpdate()
    {
        if (player == null || cam == null) return;
        Vector3 from = player.transform.position + Vector3.up;
        leftValid = AimAssist.FindAnchor(cam, player.Body, from, settings, -settings.sideAimOffset, out leftResult);
        rightValid = AimAssist.FindAnchor(cam, player.Body, from, settings, settings.sideAimOffset, out rightResult);
    }

    void OnGUI()
    {
        if (labelStyle == null)
        {
            labelStyle = new GUIStyle(GUI.skin.label) { fontSize = 14, fontStyle = FontStyle.Bold };
        }

        // Centre dot
        Color old = GUI.color;
        GUI.color = crosshairColour;
        GUI.DrawTexture(new Rect(Screen.width * 0.5f - 3f, Screen.height * 0.5f - 3f, 6f, 6f), Texture2D.whiteTexture);

        // Only show a hook's marker while that hook is free to fire.
        if (leftValid && IsReady(leftHook)) DrawMarker(leftResult, leftColour, "L");
        if (rightValid && IsReady(rightHook)) DrawMarker(rightResult, rightColour, "R");

        GUI.color = old;
    }

    static bool IsReady(GrappleHook h)
    {
        return h == null || h.CurrentState == GrappleHook.State.Idle || h.CurrentState == GrappleHook.State.Retracting;
    }

    void DrawMarker(AimAssist.Result r, Color colour, string label)
    {
        Vector3 screen = cam.WorldToScreenPoint(r.point);
        if (screen.z <= 0f) return; // behind the camera
        float size = Mathf.Clamp(900f / Mathf.Max(1f, r.distance), 18f, 44f);
        float x = screen.x;
        float y = Screen.height - screen.y; // GUI y runs top to bottom
        GUI.color = colour;
        GUI.DrawTexture(new Rect(x - size * 0.5f, y - size * 0.5f, size, size), ring);
        labelStyle.normal.textColor = colour;
        GUI.Label(new Rect(x + size * 0.5f + 2f, y - 10f, 120f, 20f), $"{label} {r.distance:0}m", labelStyle);
    }

    static Texture2D MakeRingTexture()
    {
        const int size = 64;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size * 2f - 1f;
                float dy = (y + 0.5f) / size * 2f - 1f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(1f - Mathf.Abs(d - 0.8f) / 0.12f); // thin ring at 80% radius
                if (d < 0.15f) a = 1f;                                     // small dot in the middle
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        }
        tex.Apply();
        return tex;
    }
}
