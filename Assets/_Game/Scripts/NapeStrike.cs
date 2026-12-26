using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Lock-on strike. Put it on the Player.
///  - Look at a titan within range: a ring locks onto whichever grapple point is nearest the centre of the
///    screen: the NAPE (gold, slightly preferred), or an ARM, LEG or EYE (white) that isn't already cut.
///  - Hold right-click (or C): your gear yanks you to it and Blades cuts it. For the nape you're swung round behind first.
///    Leg cuts slow the titan (both: it kneels), arm cuts stop grabs, eye cuts blind it.
///  - Costs gas and has a cooldown. Nape cuts are graded exactly like a manual slash.
/// </summary>
[DefaultExecutionOrder(75)] // after GasThrusters (60), before AntiSnag (80)
public class NapeStrike : MonoBehaviour
{
    [Header("Targeting")]
    public float range = 80f;
    [Tooltip("How far from the centre of the screen a target can be and still lock on (degrees)")]
    public float lockAngle = 25f;
    [Tooltip("How strongly the lock prefers the nape over limbs (degrees of screen distance it's allowed to win by)")]
    public float napePreference = 4f;

    [Header("Strike")]
    [Tooltip("Speed you're pulled towards the nape (m/s). Your own speed is used if it's higher.")]
    public float strikeSpeed = 30f;
    public float gasCost = 12f;
    public float cooldown = 3f;
    [Tooltip("Give up if the strike hasn't connected after this long")]
    public float maxDuration = 3f;
    [Tooltip("How close to the nape counts as reaching it (metres)")]
    public float hitDistance = 1.6f;
    [Tooltip("How quickly your velocity turns to follow the path (higher = tighter)")]
    public float steering = 8f;

    [Header("References (auto-filled if left empty)")]
    public PlayerController player;
    public InputReader input;
    public Blades blades;
    public GasTank gas;
    public Camera viewCamera;

    public bool IsStriking => target != null;
    public TitanBody LockedTitan { get; private set; }
    public TitanPart LockedPart { get; private set; }

    TitanBody target;
    TitanPart targetPart;
    readonly List<TitanPart> candidates = new List<TitanPart>();
    bool goingRoundFirst;
    Vector3 sideOffset;
    float strikeTimer;
    float cooldownTimer;
    GrappleHook[] hooks;
    Collider playerCollider;
    readonly List<Collider> ignoredColliders = new List<Collider>();
    LineRenderer[] ropes;
    Texture2D ring;
    GUIStyle labelStyle;

    void Awake()
    {
        if (player == null) player = GetComponent<PlayerController>();
        if (input == null) input = FindFirstObjectByType<InputReader>();
        if (blades == null) blades = GetComponent<Blades>();
        if (gas == null) gas = GetComponent<GasTank>();
        if (viewCamera == null) viewCamera = Camera.main;
        hooks = GetComponentsInChildren<GrappleHook>();
        playerCollider = GetComponent<Collider>();
        BuildRopes();
        ring = MakeRing();
    }

    void Update()
    {
        if (input == null) return;
        cooldownTimer -= Time.deltaTime;

        if (!IsStriking) FindTarget();

        bool ready = LockedPart != null && cooldownTimer <= 0f && (gas == null || gas.Has(gasCost));
        if (input.StrikePressed && !IsStriking && ready) StartStrike(LockedTitan, LockedPart);

        DrawRopes();
    }

    // ------------------------------------------------------------------ targeting

    void FindTarget()
    {
        LockedTitan = null;
        LockedPart = null;
        if (viewCamera == null) return;
        Vector3 camPos = viewCamera.transform.position;
        Vector3 camForward = viewCamera.transform.forward;

        float bestScore = float.MaxValue;
        foreach (TitanBody t in FindObjectsByType<TitanBody>(FindObjectsSortMode.None))
        {
            t.GetLockTargets(candidates);
            foreach (TitanPart part in candidates)
            {
                if (part == null) continue;
                Vector3 p = part.transform.position;
                float distance = Vector3.Distance(player.transform.position, p);
                if (distance > range || (part.maxLockRange > 0f && distance > part.maxLockRange)) continue;
                float angle = Vector3.Angle(camForward, p - camPos);
                if (angle > lockAngle) continue;

                float score = angle * 2f + distance * 0.2f;
                if (part.type == TitanPart.PartType.Nape) score -= napePreference * 2f;
                if (score < bestScore)
                {
                    bestScore = score;
                    LockedTitan = t;
                    LockedPart = part;
                }
            }
        }
    }

    // ------------------------------------------------------------------ the strike

    void StartStrike(TitanBody titan, TitanPart part)
    {
        target = titan;
        targetPart = part;
        strikeTimer = 0f;
        lastAimDistance = float.MaxValue;
        // Time enough to cover the distance with a detour round the back and over the rooftops.
        strikeBudget = Mathf.Max(maxDuration, Vector3.Distance(player.transform.position, part.transform.position) / strikeSpeed * 1.8f + 1f);
        if (gas != null) gas.TryUse(gasCost);
        foreach (GrappleHook h in hooks) if (h != null) h.Release();

        // If we're in front of it (or level with it), swing round one side first so we hit the nape from behind.
        Vector3 rel = player.transform.position - titan.transform.position;
        Vector3 forward = titan.transform.forward;
        goingRoundFirst = part.type == TitanPart.PartType.Nape && Vector3.Dot(rel, forward) > -titan.height * 0.2f;
        float side = Vector3.Dot(rel, titan.transform.right) >= 0f ? 1f : -1f;
        sideOffset = titan.transform.right * side;

        // Don't get snagged on the titan's own body on the way in.
        ignoredColliders.Clear();
        if (playerCollider != null)
        {
            foreach (Collider c in titan.GetComponentsInChildren<Collider>())
            {
                Physics.IgnoreCollision(playerCollider, c, true);
                ignoredColliders.Add(c);
            }
        }
    }

    void FixedUpdate()
    {
        if (!IsStriking) return;
        float dt = Time.fixedDeltaTime;
        strikeTimer += dt;

        bool partGone = targetPart == null || !targetPart.GetComponent<Collider>().enabled;
        if (target == null || target.IsDead || partGone || strikeTimer > strikeBudget)
        {
            LastEnd = target == null ? "no target" : target.IsDead ? "target died" : partGone ? "part gone" : $"timed out {Vector3.Distance(player.Body.position + Vector3.up * 1.1f, targetPart.GetComponent<Collider>().ClosestPoint(player.Body.position + Vector3.up * 1.1f)):0.0} m short of its surface";
            EndStrike(false);
            return;
        }

        Rigidbody rb = player.Body;
        Vector3 me = rb.position + Vector3.up * 1.1f;
        Vector3 nape = target.NapeTransform.position;
        Vector3 aimPoint = targetPart.transform.position;
        Vector3 forward = target.transform.forward;

        // Waypoint: out to the side and behind the head, a little above the nape.
        Vector3 goal;
        if (goingRoundFirst)
        {
            goal = nape - forward * (target.height * 0.45f) + sideOffset * (target.height * 0.35f) + Vector3.up * (target.height * 0.1f);
            if (Vector3.Distance(me, goal) < 3f) goingRoundFirst = false;
        }
        else
        {
            goal = aimPoint;
        }

        float speed = Mathf.Max(strikeSpeed, rb.linearVelocity.magnitude);
        Vector3 desired = (goal - me).normalized * speed;
        // A roof or wall in the way: climb over it rather than flying into it.
        float toGoal = Vector3.Distance(me, goal);
        int block = toGoal > 6f ? PathBlocked(me, goal, Mathf.Min(toGoal - 3f, speed * 0.45f)) : 0;
        if (block == 1)
        {
            // A wall in the way: climb over it.
            desired = (desired.normalized + Vector3.up * 1.3f).normalized * speed;
            climbs++;
        }
        else if (block == 2)
        {
            // Diving onto a roof: carry on level until we're out past its edge, then drop.
            Vector3 flat = new Vector3(desired.x, 0f, desired.z);
            if (flat.sqrMagnitude > 0.01f) desired = (flat.normalized + Vector3.up * 0.1f).normalized * speed;
            climbs++;
        }
        rb.linearVelocity = Vector3.Lerp(rb.linearVelocity, desired, 1f - Mathf.Exp(-steering * dt));

        // A hit when close enough, or when a fast pass has just gone by it (closest approach within reach).
        // Measured to the part's surface, not its centre: on a big titan the nape is a big target.
        Collider partCol = targetPart.GetComponent<Collider>();
        float dAim = partCol != null ? Vector3.Distance(me, partCol.ClosestPoint(me)) : Vector3.Distance(me, aimPoint);
        // Blades reach further into a bigger titan's flesh: the cut counts from a little further out on a giant.
        float reachHit = Mathf.Max(hitDistance, target != null ? target.height * 0.06f : hitDistance);
        bool passing = !goingRoundFirst && dAim < Mathf.Max(reachHit * 2.5f, speed * dt * 2f) && dAim > lastAimDistance;
        lastAimDistance = goingRoundFirst ? float.MaxValue : dAim;
        if (!goingRoundFirst && (dAim < Mathf.Max(reachHit, speed * dt * 1.2f) || passing))
        {
            // The cut's direction: where we're flying, bent towards the part itself (so an early touch on its surface still reads as the approach we made).
            Vector3 dir = (rb.linearVelocity.normalized + (aimPoint - me).normalized).normalized;
            float hitSpeed = rb.linearVelocity.magnitude;
            if (blades != null) blades.ForcePartCut(targetPart, dir, hitSpeed);
            LastEnd = $"hit at {hitSpeed:0} m/s";
            EndStrike(true);
        }
    }

    /// <summary>Times this strike has had to climb over something (for tests).</summary>
    [System.NonSerialized] public int climbs;
    float lastAimDistance = float.MaxValue, strikeBudget = 3f;
    /// <summary>How the last strike ended (for tests).</summary>
    [System.NonSerialized] public string LastEnd = "";

    /// <summary>0 = clear, 1 = a wall ahead (climb), 2 = a roof or street ahead below us (level out).</summary>
    int PathBlocked(Vector3 from, Vector3 to, float look)
    {
        if (look < 0.5f) return 0;
        Vector3 dir = (to - from).normalized;
        foreach (var h in Physics.SphereCastAll(from, 0.5f, dir, look, ~(1 << 2), QueryTriggerInteraction.Ignore))
        {
            if (h.collider == null || h.collider.attachedRigidbody != null) continue;   // titans and the player themselves
            if (ignoredColliders.Contains(h.collider)) continue;
            Vector3 n = h.normal;
            if (h.distance <= 0.01f)
            {
                // Already touching it: which side of it are we on? Standing on it is fine.
                Vector3 cp = h.collider is MeshCollider mc && !mc.convex ? h.collider.bounds.ClosestPoint(from) : h.collider.ClosestPoint(from);
                n = (from - cp).sqrMagnitude > 0.0001f ? (from - cp).normalized : Vector3.up;
                if (n.y > 0.6f) continue;
                return 1;
            }
            return n.y > 0.6f ? (dir.y < -0.2f ? 2 : 0) : 1;
        }
        return 0;
    }

    /// <summary>A Primal Titan dodged or blocked the strike: it ends here, with a message.</summary>
    public void Deflect(string message)
    {
        if (!IsStriking) return;
        LastEnd = "deflected";
        EndStrike(false);
        cooldownTimer = Mathf.Min(cooldownTimer, 1.2f);   // cut short: the gear's ready again almost at once
        if (blades != null) blades.ShowMessage(message);
    }

    void EndStrike(bool hit)
    {
        if (hit && target != null)
        {
            // Fly on past and up, out of reach.
            Vector3 v = player.Body.linearVelocity;
            player.Body.linearVelocity = v * 0.5f + Vector3.up * 8f;
        }
        foreach (Collider c in ignoredColliders)
        {
            if (c != null && playerCollider != null) Physics.IgnoreCollision(playerCollider, c, false);
        }
        ignoredColliders.Clear();
        target = null;
        targetPart = null;
        cooldownTimer = cooldown;
    }

    // ------------------------------------------------------------------ visuals

    void BuildRopes()
    {
        ropes = new LineRenderer[2];
        Shader shader = Shader.Find("Sprites/Default");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
        var mat = new Material(shader) { name = "StrikeRope", color = new Color(0.12f, 0.1f, 0.09f) };
        for (int i = 0; i < 2; i++)
        {
            var go = new GameObject("StrikeRope" + i);
            go.transform.SetParent(transform, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.positionCount = 2;
            lr.widthMultiplier = 0.035f;
            lr.sharedMaterial = mat;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.enabled = false;
            ropes[i] = lr;
        }
    }

    void DrawRopes()
    {
        bool show = IsStriking && target != null;
        foreach (LineRenderer lr in ropes) lr.enabled = show;
        if (!show) return;

        // Two wires from the hips to the titan's shoulders, so it looks like the gear is pulling you.
        Vector3 right = viewCamera != null ? viewCamera.transform.right : Vector3.right;
        right.y = 0f;
        right.Normalize();
        Vector3 hip = player.transform.position + Vector3.up;
        Transform[] anchors = { target.ShoulderLeft, target.ShoulderRight };
        for (int i = 0; i < 2; i++)
        {
            Vector3 from = hip + right * (i == 0 ? -0.25f : 0.25f);
            Vector3 to = anchors[i] != null ? anchors[i].position : target.NapeTransform.position;
            ropes[i].SetPosition(0, from);
            ropes[i].SetPosition(1, to);
        }
    }

    void OnGUI()
    {
        TitanPart part = IsStriking ? targetPart : LockedPart;
        if (part == null || viewCamera == null) return;
        bool isNape = part.type == TitanPart.PartType.Nape;

        Vector3 screen = viewCamera.WorldToScreenPoint(part.transform.position);
        if (screen.z <= 0f) return;
        float x = screen.x, y = Screen.height - screen.y;

        bool ready = cooldownTimer <= 0f && (gas == null || gas.Has(gasCost)) && (blades == null || !blades.Broken);
        Color readyColour = isNape ? new Color(1f, 0.82f, 0.3f) : new Color(0.92f, 0.95f, 1f);
        Color colour = IsStriking ? new Color(1f, 0.5f, 0.2f) : ready ? readyColour : new Color(0.7f, 0.7f, 0.7f, 0.7f);
        float size = (isNape ? 56f : 40f) + Mathf.Sin(Time.unscaledTime * 6f) * 4f;

        Color old = GUI.color;
        GUI.color = colour;
        GUI.DrawTexture(new Rect(x - size * 0.5f, y - size * 0.5f, size, size), ring);
        GUI.color = old;

        if (labelStyle == null) labelStyle = new GUIStyle(GUI.skin.label) { fontSize = 15, fontStyle = FontStyle.Bold, alignment = TextAnchor.UpperCenter, wordWrap = false, clipping = TextClipping.Overflow };
        string label = IsStriking ? "STRIKE!"
            : cooldownTimer > 0f ? $"Strike recharging {cooldownTimer:0.0}s"
            : (gas != null && !gas.Has(gasCost)) ? "Strike: need gas"
            : (blades != null && blades.Broken) ? "Blades broken (R)"
            : isNape ? "HOLD RIGHT-CLICK: NAPE STRIKE"
            : part.type == TitanPart.PartType.LegLeft || part.type == TitanPart.PartType.LegRight ? "HOLD RIGHT-CLICK: CUT LEG"
            : part.type == TitanPart.PartType.ArmLeft || part.type == TitanPart.PartType.ArmRight ? "HOLD RIGHT-CLICK: CUT ARM"
            : part.type == TitanPart.PartType.ThroatSac ? "HOLD RIGHT-CLICK: CUT THROAT-SAC"
            : "HOLD RIGHT-CLICK: BLIND";
        labelStyle.normal.textColor = colour;
        GUI.Label(new Rect(x - 180f, y + size * 0.5f + 2f, 360f, 22f), label, labelStyle);
    }

    void OnDisable()
    {
        if (IsStriking) EndStrike(false);
    }

    static Texture2D MakeRing()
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
                float a = Mathf.Clamp01(1f - Mathf.Abs(d - 0.85f) / 0.08f);
                // Four little gaps so it reads as a lock-on bracket
                float angle = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg;
                float gap = Mathf.Abs(Mathf.DeltaAngle(angle, Mathf.Round(angle / 90f) * 90f));
                if (gap < 12f) a = 0f;
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        }
        tex.Apply();
        return tex;
    }
}
