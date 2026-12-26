using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Reads all player input in one place. The actions are built in code,
/// so there is no Input Actions asset to set up in the editor.
/// Keyboard + trackpad/mouse now, controller bindings already included.
/// </summary>
[DefaultExecutionOrder(-100)] // run before everything that reads input
public class InputReader : MonoBehaviour
{
    [Header("Look sensitivity")]
    [Tooltip("Degrees of camera turn per pixel of mouse / trackpad movement")]
    public float mouseSensitivity = 0.1f;
    [Tooltip("Overall look sensitivity multiplier (applied on top of Mouse Sensitivity)")]
    [Range(0.1f, 2f)] public float sensitivityScale = 0.5f;
    [Tooltip("Degrees per second at full right-stick deflection")]
    public float stickSensitivity = 180f;
    public bool invertY = false;

    // ---- Values other scripts read ----
    public Vector2 Move { get; private set; }        // WASD / left stick, length 0..1
    public Vector2 LookDelta { get; private set; }   // degrees this frame (x = yaw, y = pitch)
    public bool JumpPressed { get; private set; }    // true only on the frame Space was pressed
    public bool JumpHeld => !Stunned && (Bot != null ? Bot.jumpHeld : jump.IsPressed() || TouchInput.GasHeld);
    public bool HookLeftHeld => !Stunned && (Bot != null ? Bot.hookLeft : hookLeft.IsPressed() || (MouseCaptured && hookBoth.IsPressed()) || TouchInput.HookLeftHeld);
    public bool HookRightHeld => !Stunned && (Bot != null ? Bot.hookRight : hookRight.IsPressed() || (MouseCaptured && hookBoth.IsPressed()) || TouchInput.HookRightHeld);
    public bool ReelHeld => !Stunned && (Bot != null ? Bot.reel : reel.IsPressed() || TouchInput.ReelHeld);        // Shift: sprint on ground, reel-in on a rope

    /// <summary>Blinded and stunned (the Lantern's flare): hooks, gas, blades and movement do nothing until then.</summary>
    public static float StunnedUntil;
    /// <summary>A menu is up: leave the cursor free so its buttons can be clicked.</summary>
    public static bool MenuOpen;
    public static bool Stunned => Time.time < StunnedUntil;

    /// <summary>
    /// Gameplay simulation (auto-test): while set, these replace the keyboard, mouse and pad, so a bot
    /// can play the game through exactly the same controls as you. One-shot presses are cleared after
    /// the frame they're read.
    /// </summary>
    public static BotControls Bot;
    public class BotControls
    {
        public Vector2 move;
        public bool jumpHeld, jumpPressed, hookLeft, hookRight, reel, slashPressed, strikePressed, swapPressed, flipPressed, backFlipPressed, twistPressed;
    }
    public bool SlashPressed { get; private set; }   // right-click (two-finger click) / F
    public bool FlipPressed { get; private set; }    // 1: front flip
    public bool BackFlipPressed { get; private set; } // 2: back flip
    public bool ReelPressed { get; private set; }    // Shift pressed this frame (a twist in the air when no rope is out)
    public bool DrawPressed { get; private set; }    // X: draw / sheathe the blades
    public bool SwapPressed { get; private set; }    // R: swap in fresh blades
    public bool StrikePressed { get; private set; }  // hold right-click (or C): lock-on strike
    [Tooltip("Hold left click this long to launch a lock-on strike")]
    public float strikeHoldTime = 0.3f;
    float slashHeld;
    bool strikeFiredThisHold;
    public bool MouseCaptured => Cursor.lockState == CursorLockMode.Locked;
    /// <summary>The on-screen pause button was tapped this frame (whoever shows the pause menu reads and clears it).</summary>
    public static bool PausePressedByTouch;

    InputAction move, look, lookStick, jump, hookLeft, hookRight, hookBoth, reel, pause, slash, swap, strike, draw, flip, backFlip;

    void Awake()
    {
        move = new InputAction("Move", InputActionType.Value);
        move.AddCompositeBinding("2DVector")
            .With("Up", "<Keyboard>/w")
            .With("Down", "<Keyboard>/s")
            .With("Left", "<Keyboard>/a")
            .With("Right", "<Keyboard>/d");
        move.AddBinding("<Gamepad>/leftStick");

        look = new InputAction("Look", InputActionType.Value, "<Mouse>/delta");
        lookStick = new InputAction("LookStick", InputActionType.Value, "<Gamepad>/rightStick");

        jump = new InputAction("Jump", InputActionType.Button);
        jump.AddBinding("<Keyboard>/space");
        jump.AddBinding("<Gamepad>/buttonSouth");

        hookLeft = new InputAction("HookLeft", InputActionType.Button);
        hookLeft.AddBinding("<Keyboard>/q");
        hookLeft.AddBinding("<Gamepad>/leftTrigger");

        hookRight = new InputAction("HookRight", InputActionType.Button);
        hookRight.AddBinding("<Keyboard>/e");
        hookRight.AddBinding("<Gamepad>/rightTrigger");

        hookBoth = new InputAction("HookBoth", InputActionType.Button, "<Mouse>/leftButton"); // click

        reel = new InputAction("Reel", InputActionType.Button);
        reel.AddBinding("<Keyboard>/leftShift");
        reel.AddBinding("<Keyboard>/rightShift");
        reel.AddBinding("<Gamepad>/rightShoulder");

        slash = new InputAction("Slash", InputActionType.Button);
        slash.AddBinding("<Mouse>/rightButton");   // right-click / two-finger click
        slash.AddBinding("<Keyboard>/f");
        slash.AddBinding("<Gamepad>/buttonWest");

        flip = new InputAction("FrontFlip", InputActionType.Button);   // 1: front flip in the air
        flip.AddBinding("<Keyboard>/1");
        flip.AddBinding("<Gamepad>/buttonEast");
        backFlip = new InputAction("BackFlip", InputActionType.Button); // 2: back flip in the air
        backFlip.AddBinding("<Keyboard>/2");
        backFlip.AddBinding("<Gamepad>/dpad/down");
        draw = new InputAction("Draw", InputActionType.Button);   // X: draw or sheathe the blades
        draw.AddBinding("<Keyboard>/x");
        draw.AddBinding("<Gamepad>/rightStickPress");
        swap = new InputAction("Swap", InputActionType.Button);
        swap.AddBinding("<Keyboard>/r");
        swap.AddBinding("<Gamepad>/buttonNorth");

        strike = new InputAction("Strike", InputActionType.Button);
        strike.AddBinding("<Keyboard>/c");
        strike.AddBinding("<Gamepad>/leftShoulder");

        pause = new InputAction("Pause", InputActionType.Button);
        pause.AddBinding("<Keyboard>/escape");
        pause.AddBinding("<Gamepad>/start");
    }

    void OnEnable()
    {
        move.Enable(); look.Enable(); lookStick.Enable(); jump.Enable();
        hookLeft.Enable(); hookRight.Enable(); hookBoth.Enable(); reel.Enable(); pause.Enable(); slash.Enable(); swap.Enable(); strike.Enable(); draw.Enable(); flip.Enable(); backFlip.Enable();
    }

    void OnDisable()
    {
        move.Disable(); look.Disable(); lookStick.Disable(); jump.Disable();
        hookLeft.Disable(); hookRight.Disable(); hookBoth.Disable(); reel.Disable(); pause.Disable(); slash.Disable(); swap.Disable(); strike.Disable();
    }

    void OnDestroy()
    {
        move.Dispose(); look.Dispose(); lookStick.Dispose(); jump.Dispose();
        hookLeft.Dispose(); hookRight.Dispose(); hookBoth.Dispose(); reel.Dispose(); pause.Dispose(); slash.Dispose(); swap.Dispose(); strike.Dispose();
    }

    const string SensKey = "TitanGame.LookSensitivity";
    public float SensitivityDisplayTimer { get; private set; }
    bool sensLoaded;

    void Update()
    {
        if (!sensLoaded) { sensitivityScale = PlayerPrefs.GetFloat(SensKey, sensitivityScale); sensLoaded = true; }
        // [ and ] adjust look sensitivity live (saved).
        var kb = Keyboard.current;
        if (kb != null && (kb.leftBracketKey.wasPressedThisFrame || kb.rightBracketKey.wasPressedThisFrame))
        {
            sensitivityScale = Mathf.Clamp(sensitivityScale * (kb.rightBracketKey.wasPressedThisFrame ? 1.15f : 1f / 1.15f), 0.1f, 2f);
            PlayerPrefs.SetFloat(SensKey, sensitivityScale);
            PlayerPrefs.Save();
            SensitivityDisplayTimer = 2f;
        }
        SensitivityDisplayTimer -= Time.unscaledDeltaTime;

        if (Stunned)
        {
            Move = Vector2.zero;
            LookDelta = Vector2.zero;
            JumpPressed = SlashPressed = StrikePressed = SwapPressed = DrawPressed = FlipPressed = BackFlipPressed = ReelPressed = false;
            if (Bot != null) Bot.jumpPressed = Bot.slashPressed = Bot.strikePressed = Bot.swapPressed = false;
            return;
        }

        if (Bot != null)
        {
            Move = Vector2.ClampMagnitude(Bot.move, 1f);
            LookDelta = Vector2.zero;       // the bot aims the camera directly
            JumpPressed = Bot.jumpPressed;
            SlashPressed = Bot.slashPressed;
            StrikePressed = Bot.strikePressed;
            SwapPressed = Bot.swapPressed;
            DrawPressed = false;
            FlipPressed = Bot.flipPressed; BackFlipPressed = Bot.backFlipPressed; ReelPressed = Bot.twistPressed;
            Bot.flipPressed = Bot.backFlipPressed = Bot.twistPressed = false;
            Bot.jumpPressed = Bot.slashPressed = Bot.strikePressed = Bot.swapPressed = false;
            return;
        }

        Move = Vector2.ClampMagnitude(move.ReadValue<Vector2>(), 1f);

        // Mouse/trackpad only turns the camera while the cursor is captured.
        Vector2 mouse = MouseCaptured ? look.ReadValue<Vector2>() * mouseSensitivity * sensitivityScale : Vector2.zero;
        Vector2 stick = lookStick.ReadValue<Vector2>() * stickSensitivity * Time.unscaledDeltaTime;
        Vector2 delta = mouse + stick;
        if (invertY) delta.y = -delta.y;
        LookDelta = delta;

        JumpPressed = jump.WasPressedThisFrame();
        SlashPressed = slash.WasPressedThisFrame();
        SwapPressed = swap.WasPressedThisFrame();
        DrawPressed = draw.WasPressedThisFrame();
        FlipPressed = !MenuOpen && flip.WasPressedThisFrame();
        BackFlipPressed = !MenuOpen && backFlip.WasPressedThisFrame();
        ReelPressed = reel.WasPressedThisFrame();

        // Lock-on strike: C, or keep holding the slash button.
        StrikePressed = strike.WasPressedThisFrame();
        if (slash.IsPressed() && MouseCaptured)
        {
            slashHeld += Time.unscaledDeltaTime;
            if (slashHeld >= strikeHoldTime && !strikeFiredThisHold) { StrikePressed = true; strikeFiredThisHold = true; }
        }
        else { slashHeld = 0f; strikeFiredThisHold = false; }

        // Phone controls on top of whatever else is plugged in.
        if (TouchInput.Active)
        {
            if (TouchInput.Move.sqrMagnitude > Move.sqrMagnitude) Move = TouchInput.Move;
            LookDelta += invertY ? new Vector2(TouchInput.LookDelta.x, -TouchInput.LookDelta.y) : TouchInput.LookDelta;
            JumpPressed |= TouchInput.GasPressed;
            SlashPressed |= TouchInput.SlashPressed;
            StrikePressed |= TouchInput.StrikePressed;
            SwapPressed |= TouchInput.SwapPressed;
            DrawPressed |= TouchInput.DrawPressed;
            FlipPressed |= TouchInput.FlipPressed && !MenuOpen;
            BackFlipPressed |= TouchInput.BackFlipPressed && !MenuOpen;
            ReelPressed |= TouchInput.ReelPressed;
            if (TouchInput.PausePressed) PausePressedByTouch = true;
        }

        // Click in the Game view to capture the cursor, Esc to release it.
        if (pause.WasPressedThisFrame())
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        else if (!MouseCaptured && !MenuOpen && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }
}
