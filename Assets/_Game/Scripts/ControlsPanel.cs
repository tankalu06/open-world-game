using UnityEngine;

/// <summary>
/// Keeps the screen clean: press H to show or hide the controls list, F1 for the debug numbers
/// (FPS, speed, gas, hooks). A small "H: controls" reminder sits in the corner. Added by GameBootstrap.
/// </summary>
public class ControlsPanel : MonoBehaviour
{
    public static bool ShowControls { get; private set; }
    public static bool ShowDebug { get; private set; }
    InputReader input;

    static readonly string[,] Rows =
    {
        { "W A S D", "Move" },
        { "Space", "Jump  /  gas boost in the air" },
        { "Shift", "Reel in on a rope  /  sprint" },
        { "Q  /  E", "Left / right hook" },
        { "Click", "Both hooks" },
        { "Right-click / two-finger click  (or F)", "Slash (draws the blades; aim for the nape)" },
        { "Hold right-click", "Lock-on strike when the gold ring shows" },
        { "R", "Fresh blades" },
        { "X", "Draw / sheathe blades (attacking draws them too)" },
        { "1  /  2", "Front flip / back flip (in the air)" },
        { "Shift (in the air, no rope out)", "Twist" },
        { "Mash right-click", "Cut free when grabbed" },
        { "V", "Switch art style" },
        { "N", "Skip time (+3 hours)" },
        { "[  /  ]", "Mouse sensitivity down / up" },
        { "Esc  /  click", "Release / capture the mouse" },
        { "H  /  F1", "This panel  /  debug numbers" },
    };

    void Update()
    {
        var kb = UnityEngine.InputSystem.Keyboard.current;
        if (kb == null) return;
        if (kb.hKey.wasPressedThisFrame) ShowControls = !ShowControls;
        if (kb.f1Key.wasPressedThisFrame) ShowDebug = !ShowDebug;
    }

    void OnGUI()
    {
        var small = new GUIStyle(GUI.skin.label) { fontSize = 13 };
        GUI.color = new Color(1f, 1f, 1f, 0.6f);
        GUI.Label(new Rect(12f, 8f, 200f, 20f), "H: controls", small);
        if (Cursor.lockState != CursorLockMode.Locked)
            GUI.Label(new Rect(0, Screen.height * 0.55f, Screen.width, 22f), "Click to play", new GUIStyle(small) { alignment = TextAnchor.MiddleCenter, fontSize = 16 });
        var reader = input != null ? input : (input = FindFirstObjectByType<InputReader>());
        if (reader != null && reader.SensitivityDisplayTimer > 0f)
            GUI.Label(new Rect(0, Screen.height * 0.2f, Screen.width, 24f), $"Mouse sensitivity: {reader.sensitivityScale:0.00}", new GUIStyle(small) { alignment = TextAnchor.MiddleCenter, fontSize = 18 });
        GUI.color = Color.white;
        if (!ShowControls) return;

        float w = 520f, rowH = 24f, h = Rows.GetLength(0) * rowH + 50f;
        float x = (Screen.width - w) * 0.5f, y = (Screen.height - h) * 0.5f;
        GUI.color = new Color(0f, 0f, 0f, 0.8f);
        GUI.DrawTexture(new Rect(x, y, w, h), Texture2D.whiteTexture);
        GUI.color = Color.white;
        var title = new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        GUI.Label(new Rect(x, y + 8f, w, 26f), "CONTROLS  (trackpad or mouse)", title);
        var key = new GUIStyle(GUI.skin.label) { fontSize = 15, fontStyle = FontStyle.Bold };
        var act = new GUIStyle(GUI.skin.label) { fontSize = 15 };
        for (int i = 0; i < Rows.GetLength(0); i++)
        {
            float ry = y + 40f + i * rowH;
            GUI.color = new Color(1f, 0.85f, 0.35f);
            GUI.Label(new Rect(x + 20f, ry, 230f, rowH), Rows[i, 0], key);
            GUI.color = Color.white;
            GUI.Label(new Rect(x + 250f, ry, w - 260f, rowH), Rows[i, 1], act);
        }
    }
}
