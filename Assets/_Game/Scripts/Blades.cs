using System.Collections;
using UnityEngine;

/// <summary>
/// Twin blades. Put it on the Player.
///  - Right click / two-finger click / F: slash. Anything titan within reach gets cut.
///  - The NAPE is the only kill. Cut quality = speed (60%) + angle (40%):
///      coming from behind or sweeping across the neck is best, going in through the face is worst.
///      CLEAN / GOOD / WEAK kill, or "Too shallow" if you're far too slow.
///  - Every cut wears the blades down. At 0 they snap: press R to swap in a fresh pair.
///    Spare blades restock at resupply flags.
/// Limb cuts (slowing, disarming, blinding) arrive in the next step; for now they only wear the blades.
/// </summary>
[DefaultExecutionOrder(70)]
public class Blades : MonoBehaviour
{
    /// <summary>A nape kill landed: grade (0 weak, 1 good, 2 clean) and speed in m/s. Used for mission ratings.</summary>
    public static event System.Action<int, float> NapeKilled;

    /// <summary>Fresh blades and a full set of spares (used when upgrades change the maximums).</summary>
    public void ResetBlades()
    {
        Durability = maxDurability;
        SpareBlades = maxSpareBlades;
    }

    [Header("Slash")]
    public float slashDuration = 0.22f;
    public float slashCooldown = 0.35f;
    [Tooltip("Base cutting reach in metres")]
    public float reach = 1.8f;
    [Tooltip("Extra reach per m/s of speed (fast passes are more forgiving)")]
    public float reachPerSpeed = 0.03f;

    [Header("Cut quality")]
    [Tooltip("Speed (m/s) that scores nothing for speed")]
    public float speedForZero = 4f;
    [Tooltip("Speed (m/s) that scores full marks for speed")]
    public float speedForFull = 35f;
    [Range(0f, 1f)] public float speedWeight = 0.6f;
    [Range(0f, 1f)] public float shallowBelow = 0.2f;
    [Range(0f, 1f)] public float goodFrom = 0.45f;
    [Range(0f, 1f)] public float cleanFrom = 0.75f;

    [Header("Durability")]
    public float maxDurability = 100f;
    public float wearClean = 6f;
    public float wearGood = 10f;
    public float wearWeak = 18f;
    public float wearOther = 15f;
    public int maxSpareBlades = 8;

    [Header("Feel")]
    public float hitStopSeconds = 0.08f;
    [Range(0.01f, 1f)] public float hitStopTimeScale = 0.05f;

    [Header("References (auto-filled if left empty)")]
    public PlayerController player;
    public InputReader input;
    public GasTank gas;
    public Camera viewCamera;

    [Header("Draw / sheathe")]
    [Tooltip("Seconds after the last attack before the blades go back into the hilts on their own.")]
    public float autoSheatheAfter = 6f;

    /// <summary>Blades out of their hilts. Attacking draws them; X draws or puts them away.</summary>
    public static bool Drawn => Time.time < drawnUntil || drawnHeld;
    static float drawnUntil;
    static bool drawnHeld;
    void OnEnable() { drawnUntil = 0f; drawnHeld = false; }   // start each game sheathed
    public static void DrawNow(float forSeconds) { drawnUntil = Mathf.Max(drawnUntil, Time.time + forSeconds); }

    public float Durability { get; private set; }
    public int SpareBlades { get; private set; }
    public bool Broken => Durability <= 0f;

    float slashTimer;
    float cooldownTimer;
    bool hitThisSlash;
    bool hitStopRunning;
    string popup = "";
    float popupTimer;
    Color popupColour = Color.white;
    GUIStyle popupStyle, hudStyle;
    LineRenderer arc;
    GearTricks tricks;
    readonly Collider[] buffer = new Collider[128];   // dense streets: room for every collider in reach, so a nape is never crowded out

    static readonly Color Gold = new Color(1f, 0.85f, 0.3f);
    static readonly Color Green = new Color(0.5f, 1f, 0.5f);
    static readonly Color Orange = new Color(1f, 0.6f, 0.25f);
    static readonly Color Grey = new Color(0.8f, 0.8f, 0.8f);

    void Awake()
    {
        if (player == null) player = GetComponent<PlayerController>();
        if (input == null) input = FindFirstObjectByType<InputReader>();
        if (gas == null) gas = GetComponent<GasTank>();
        if (viewCamera == null) viewCamera = Camera.main;
        Durability = maxDurability;
        SpareBlades = maxSpareBlades;
        BuildArc();
    }

    void Update()
    {
        if (input == null) return;
        float dt = Time.deltaTime;
        slashTimer -= dt;
        cooldownTimer -= dt;
        popupTimer -= Time.unscaledDeltaTime;

        if (input.DrawPressed)
        {
            bool wasDrawn = Drawn;
            drawnHeld = !wasDrawn;
            drawnUntil = 0f;
            SoundFX.Play(SoundFX.Clip.Clank, transform.position, 0.35f, wasDrawn ? 0.8f : 1.5f);
        }
        if (input.SlashPressed || input.StrikePressed)
        {
            if (!Drawn) SoundFX.Play(SoundFX.Clip.Clank, transform.position, 0.35f, 1.5f);
            DrawNow(autoSheatheAfter);
        }

        if (input.SlashPressed && cooldownTimer <= 0f)
        {
            if (Broken)
            {
                Show("Blades broken: press R to swap", Orange, 1.5f);
            }
            else
            {
                slashTimer = slashDuration;
                cooldownTimer = slashCooldown;
                hitThisSlash = false;
            }
        }

        if (input.SwapPressed) Swap();

        if (gas != null && gas.AtResupply && SpareBlades < maxSpareBlades)
        {
            SpareBlades = maxSpareBlades;
            Show("Blades restocked", Grey, 1f);
        }

        if (slashTimer > 0f && !hitThisSlash) TryHit();
        DrawArc();
    }

    // ------------------------------------------------------------------ cutting

    void TryHit()
    {
        Vector3 velocity = player.Body.linearVelocity;
        float speed = velocity.magnitude;
        Vector3 aim = viewCamera != null ? viewCamera.transform.forward : transform.forward;
        Vector3 centre = player.transform.position + Vector3.up * 1.1f + aim * (reach * 0.6f);
        if (tricks == null) tricks = GetComponent<GearTricks>();
        float radius = reach + speed * reachPerSpeed + (tricks != null ? tricks.SpinReachBonus : 0f);   // spinning blades reach further

        int count = Physics.OverlapSphereNonAlloc(centre, radius, buffer, Physics.AllLayers, QueryTriggerInteraction.Ignore);
        // A Primal Titan's sinew cord in reach: cutting it is the point (it grounds the Weaver).
        for (int i = 0; i < count; i++)
        {
            var cord = buffer[i].GetComponent<SinewCord>();
            if (cord == null) continue;
            hitThisSlash = true;
            Wear(wearOther);
            cord.Sever();
            Show("CORD SEVERED!", Gold, 1.6f);
            StartCoroutine(HitStop(hitStopSeconds));
            return;
        }
        TitanPart best = null;
        int bestPriority = -1;
        for (int i = 0; i < count; i++)
        {
            TitanPart part = buffer[i].GetComponent<TitanPart>();
            if (part == null || part.titan == null || part.titan.IsDead) continue;
            int priority = Priority(part.type);
            if (priority > bestPriority)
            {
                best = part;
                bestPriority = priority;
            }
        }
        if (best == null) return;

        hitThisSlash = true;
        Vector3 direction = speed > 0.1f ? velocity / speed : aim;
        if (best.type == TitanPart.PartType.Nape) CutNape(best, direction, speed);
        else CutOther(best);
    }

    /// <summary>Auto-test: swing the blades right now, exactly as a right-click would.</summary>
    public void TestSlashNow()
    {
        slashTimer = slashDuration;
        hitThisSlash = false;
        TryHit();
    }

    /// <summary>
    /// Used by NapeStrike: cut this nape now with the given direction and speed.
    /// Returns false if the blades are broken.
    /// </summary>
    public bool ForceNapeCut(TitanPart nape, Vector3 direction, float speed)
    {
        if (Broken)
        {
            Show("Blades broken: press R to swap", Orange, 1.5f);
            return false;
        }
        slashTimer = slashDuration;   // show the slash arc
        hitThisSlash = true;
        CutNape(nape, direction.normalized, speed);
        return true;
    }

    static int Priority(TitanPart.PartType type)
    {
        switch (type)
        {
            case TitanPart.PartType.Nape: return 3;
            case TitanPart.PartType.EyeLeft:
            case TitanPart.PartType.EyeRight: return 2;
            case TitanPart.PartType.ArmLeft:
            case TitanPart.PartType.ArmRight:
            case TitanPart.PartType.LegLeft:
            case TitanPart.PartType.LegRight: return 1;
            default: return 0;
        }
    }

    void CutNape(TitanPart nape, Vector3 direction, float speed)
    {
        Vector3 titanForward = nape.titan.transform.forward;
        Vector3 flat = new Vector3(direction.x, 0f, direction.z);
        flat = flat.sqrMagnitude > 0.0001f ? flat.normalized : Vector3.zero;

        // Moving the way the titan faces = you came from behind it (best).
        float fromBehind = Mathf.Clamp01(Vector3.Dot(flat, titanForward));
        // Moving sideways across its neck is nearly as good.
        float across = 1f - Mathf.Abs(Vector3.Dot(direction, titanForward));
        float angleScore = Mathf.Max(fromBehind, across * 0.85f);
        float speedScore = Mathf.InverseLerp(speedForZero, speedForFull, speed);
        float quality = speedScore * speedWeight + angleScore * (1f - speedWeight);

        SteamFX.Burst(nape.transform.position, 1.2f, 50);

        if (quality < shallowBelow)
        {
            Wear(wearWeak);
            Show("Too shallow!", Grey, 1f);
            StartCoroutine(HitStop(hitStopSeconds));
            return;
        }

        int grade = quality >= cleanFrom ? 2 : quality >= goodFrom ? 1 : 0;
        if (nape.titan.NapeHitHandler != null)
        {
            string blocked = nape.titan.NapeHitHandler(grade, direction);
            if (blocked != null)
            {
                Wear(wearGood);
                Show(blocked, Orange, 2f);
                StartCoroutine(HitStop(hitStopSeconds));
                return;
            }
        }

        string rating;
        Color colour;
        float wear;
        if (quality >= cleanFrom) { rating = "CLEAN KILL"; colour = Gold; wear = wearClean; }
        else if (quality >= goodFrom) { rating = "GOOD KILL"; colour = Green; wear = wearGood; }
        else { rating = "WEAK KILL"; colour = Orange; wear = wearWeak; }

        Wear(wear);
        NapeKilled?.Invoke(quality >= cleanFrom ? 2 : quality >= goodFrom ? 1 : 0, speed);
        nape.titan.Kill(direction);
        Show($"{rating}   {speed:0} m/s", colour, 2.2f);
        StartCoroutine(HitStop(hitStopSeconds * 1.6f));
    }

    void CutOther(TitanPart part)
    {
        Wear(wearOther);
        SteamFX.Burst(part.transform.position, 0.6f, 20);
        string result = part.titan != null ? part.titan.CutPart(part.type) : null;
        Show(result ?? $"Cut {Nice(part.type)}", result != null ? Green : Grey, result != null ? 1.4f : 0.8f);
        StartCoroutine(HitStop(hitStopSeconds * (result != null ? 1f : 0.6f)));
    }

    /// <summary>Used by the lock-on strike for any part: nape cuts are graded, other parts are severed.</summary>
    public bool ForcePartCut(TitanPart part, Vector3 direction, float speed)
    {
        if (part.type == TitanPart.PartType.Nape) return ForceNapeCut(part, direction, speed);
        if (Broken)
        {
            Show("Blades broken: press R to swap", Orange, 1.5f);
            return false;
        }
        slashTimer = slashDuration;
        hitThisSlash = true;
        CutOther(part);
        return true;
    }

    static string Nice(TitanPart.PartType type)
    {
        switch (type)
        {
            case TitanPart.PartType.EyeLeft: return "left eye";
            case TitanPart.PartType.EyeRight: return "right eye";
            case TitanPart.PartType.ArmLeft: return "left arm";
            case TitanPart.PartType.ArmRight: return "right arm";
            case TitanPart.PartType.LegLeft: return "left leg";
            case TitanPart.PartType.LegRight: return "right leg";
            case TitanPart.PartType.Head: return "head";
            default: return "body";
        }
    }

    void Wear(float amount)
    {
        bool wasOk = !Broken;
        Durability = Mathf.Max(0f, Durability - amount);
        if (wasOk && Broken) Show("Blades snapped! Press R", Orange, 1.8f);
    }

    void Swap()
    {
        if (Durability >= maxDurability) return;
        if (SpareBlades <= 0)
        {
            Show("No spare blades: find a resupply flag", Orange, 1.5f);
            return;
        }
        SpareBlades--;
        Durability = maxDurability;
        Show("Fresh blades", Grey, 0.8f);
    }

    IEnumerator HitStop(float seconds)
    {
        if (hitStopRunning) yield break;
        hitStopRunning = true;
        Time.timeScale = hitStopTimeScale;
        yield return new WaitForSecondsRealtime(seconds);
        Time.timeScale = 1f;
        hitStopRunning = false;
    }

    void OnDisable()
    {
        Time.timeScale = 1f; // never leave the game stuck in slow motion
    }

    /// <summary>A short orange message over the crosshair (a dodge, a block).</summary>
    public void ShowMessage(string text) => Show(text, Orange, 1.4f);
    /// <summary>The last message shown (auto-test diagnostics).</summary>
    public string LastMessage { get; private set; } = "";

    void Show(string text, Color colour, float seconds)
    {
        LastMessage = text;
        popup = text;
        popupColour = colour;
        popupTimer = seconds;
    }

    // ------------------------------------------------------------------ visuals

    void BuildArc()
    {
        var go = new GameObject("SlashArc");
        go.transform.SetParent(transform, false);
        arc = go.AddComponent<LineRenderer>();
        arc.useWorldSpace = true;
        arc.positionCount = 14;
        arc.widthMultiplier = 0.06f;
        arc.numCapVertices = 2;
        arc.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        arc.receiveShadows = false;
        Shader shader = Shader.Find("Sprites/Default");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
        arc.sharedMaterial = new Material(shader) { name = "SlashArc", color = Color.white };
        arc.enabled = false;
    }

    void DrawArc()
    {
        bool show = slashTimer > 0f;
        arc.enabled = show;
        if (!show) return;

        // A white sweep in front of the player, right to left, that fades as the slash ends.
        Vector3 aim = viewCamera != null ? viewCamera.transform.forward : transform.forward;
        Vector3 right = viewCamera != null ? viewCamera.transform.right : transform.right;
        Vector3 centre = player.transform.position + Vector3.up * 1.1f;
        float progress = 1f - Mathf.Clamp01(slashTimer / slashDuration);
        float r = reach;
        int n = arc.positionCount;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)(n - 1);
            float angle = Mathf.Lerp(70f, -70f, t * Mathf.Clamp01(progress * 1.5f + 0.3f)) * Mathf.Deg2Rad;
            Vector3 p = centre + (aim * Mathf.Cos(angle) + right * Mathf.Sin(angle)) * r;
            arc.SetPosition(i, p);
        }
        Color c = new Color(1f, 1f, 1f, 1f - progress);
        arc.startColor = c;
        arc.endColor = c;
    }

    void OnGUI()
    {
        if (popupStyle == null)
        {
            popupStyle = new GUIStyle(GUI.skin.label) { fontSize = 40, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            hudStyle = new GUIStyle(GUI.skin.label) { fontSize = 18 };
            hudStyle.normal.textColor = Color.white;
        }

        // Blade status, bottom right
        float w = 260f, h = 60f;
        var box = TouchInput.Active ? new Rect((Screen.width - w) * 0.5f, 10f, w, h)   // phones: top centre, clear of the thumb buttons
                                    : new Rect(Screen.width - w - 10f, Screen.height - h - 10f, w, h);
        GUI.Box(box, GUIContent.none);
        GUI.Label(new Rect(box.x + 10f, box.y + 4f, w - 20f, 24f), Broken ? "Blades: BROKEN (R)" : $"Blades: {Durability:0}%   Spares: {SpareBlades}", hudStyle);
        Color old = GUI.color;
        var bar = new Rect(box.x + 10f, box.y + 34f, w - 20f, 12f);
        GUI.color = new Color(0f, 0f, 0f, 0.6f);
        GUI.DrawTexture(bar, Texture2D.whiteTexture);
        GUI.color = Durability > 30f ? new Color(0.85f, 0.9f, 0.95f) : Orange;
        GUI.DrawTexture(new Rect(bar.x, bar.y, bar.width * Durability / maxDurability, bar.height), Texture2D.whiteTexture);
        GUI.color = old;

        // Popup message (kill rating etc.)
        if (popupTimer > 0f && popup.Length > 0)
        {
            Color shadow = new Color(0f, 0f, 0f, Mathf.Clamp01(popupTimer * 2f));
            Color text = new Color(popupColour.r, popupColour.g, popupColour.b, Mathf.Clamp01(popupTimer * 2f));
            var rect = new Rect(0f, Screen.height * 0.22f, Screen.width, 60f);
            popupStyle.normal.textColor = shadow;
            GUI.Label(new Rect(rect.x + 2f, rect.y + 2f, rect.width, rect.height), popup, popupStyle);
            popupStyle.normal.textColor = text;
            GUI.Label(rect, popup, popupStyle);
        }
    }
}
