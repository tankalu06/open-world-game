using UnityEngine;

/// <summary>
/// The flashier half of the gear, as in the reference footage:
///  - AIR DASH: double-tap a direction (W/A/S/D) in the air for a hard gas burst that way.
///  - WALL-RUN: come in fast alongside a building and you run along its face, sinking slowly.
///    Space kicks you off the wall, out and up.
///  - GAS SPIN: slash while flying fast and you corkscrew through it inside a ring of gas;
///    the spinning blades reach further.
///  - GROUND DUST: skimming the street at speed kicks up a trail of dust.
///  - TRICKS in the air: 1 = front flip (tips you forward and down), 2 = back flip (pops you up and back),
///    Shift = twist (with no rope out). Body only, no gas. Hitting a wall fast puts you running along it; kicking
///    off (Space) or grappling away from it throws a cartwheel, played out in slow motion for a moment.
/// Put it on the Player (GameBootstrap adds it). PlayerAvatar and PlayerCamera read its state for poses and camera.
/// </summary>
[DefaultExecutionOrder(65)] // after GasThrusters
public class GearTricks : MonoBehaviour
{
    [Header("Air dash")]
    public float dashSpeed = 22f;
    public float dashGasCost = 12f;
    public float dashCooldown = 0.8f;
    [Tooltip("Second tap must come within this many seconds of the first")]
    public float doubleTapWindow = 0.28f;

    [Header("Wall-run")]
    public float wallCheckDistance = 1.1f;
    public float minWallRunSpeed = 9f;
    public float maxWallRunTime = 2f;
    [Tooltip("How fast you sink down the wall while running (m/s)")]
    public float wallSinkSpeed = 2.2f;
    public float wallKickOut = 9f, wallKickUp = 6f;

    [Header("Gas spin")]
    public float spinMinSpeed = 18f;
    public float spinDuration = 0.45f;
    public float spinReachBonus = 1.2f;

    [Header("Flips")]
    public float flipDuration = 0.55f;
    public float flipCooldown = 0.35f;
    [Tooltip("How much a flip nudges you (m/s): front flips forward/down, back flips up/back, cartwheels sideways")]
    public float flipNudge = 5f;

    public bool IsFlipping => flipTimer > 0f;
    /// <summary>0..1 through the current flip.</summary>
    public float FlipProgress => IsFlipping ? 1f - flipTimer / flipDuration : 0f;
    /// <summary>Axis the body turns about, in the body's own space (x = front/back flip, z = cartwheel, y = twist), with sign.</summary>
    public Vector3 FlipAxis { get; private set; }
    public int Flips { get; private set; }
    [Tooltip("Taps closer together than this count as one combo (s)")]
    public float tapWindow = 0.25f;
    [Tooltip("Ground speed needed for a running cartwheel (m/s)")]
    public float cartwheelRunSpeed = 9f;
    public enum Trick { None, Spin, FrontFlip, BackFlip, Cartwheel, RunningCartwheel, WallKick, Corkscrew }
    /// <summary>The moves Space can throw off a wall; each press picks a different one from the last.</summary>
    static readonly Trick[] KickMoves = { Trick.Cartwheel, Trick.WallKick, Trick.BackFlip, Trick.Corkscrew, Trick.Cartwheel };
    Trick lastKick = Trick.None;
    /// <summary>+1 if the wall was on the body's right when you kicked off it (for the kick-off poses).</summary>
    public float KickSide { get; private set; } = 1f;
    public bool IsKickOff(Trick t) => t == Trick.WallKick || t == Trick.Corkscrew || ((t == Trick.Cartwheel || t == Trick.BackFlip) && kickTrick);
    bool kickTrick;
    Trick NextKickMove() { Trick pick; do pick = KickMoves[Random.Range(0, KickMoves.Length)]; while (pick == lastKick); lastKick = pick; return pick; }
    /// <summary>Auto-test hook: which move the next kick-off would throw (advances the sequence).</summary>
    public Trick TestKickPick() => NextKickMove();
    public Trick CurrentTrick { get; private set; }
    float flipTimer, flipCool;
    Trick pendingTrick; float cartSide = 1f;
    float bounceCool; bool autoCartNoNudge;
    [Header("Wall bounce")]
    [Tooltip("Clipping a wall in the air faster than this bounces you off it in a cartwheel (m/s)")]
    public float bounceMinSpeed = 10f;
    public float bouncePush = 6f;
    public int Bounces { get; private set; }

    bool AnyHookAttached() { foreach (var h in hooks) if (h != null && h.IsAttached) return true; return false; }
    bool AnyHookGroundRunning() { foreach (var h in hooks) if (h != null && h.GroundRunning) return true; return false; }

    /// <summary>Hit a wall fast in the air and you plant your feet and run along it (no flipping).</summary>
    void OnCollisionEnter(Collision c)
    {
        if (player == null || player.Grounded || IsWallRunning || bounceCool > 0f || wallCool > 0f || IsFlipping || c.collider.attachedRigidbody != null) return;
        if (c.contactCount == 0) return;
        Vector3 n = c.GetContact(0).normal;
        if (Mathf.Abs(n.y) > 0.3f) return;   // floors and ceilings aren't walls
        Vector3 v = player.Body.linearVelocity;
        if (v.magnitude < bounceMinSpeed && c.relativeVelocity.magnitude < bounceMinSpeed) return;
        n.y = 0f; n.Normalize();
        bounceCool = 0.6f; Bounces++;
        // Turn the speed you hit with into a run along the wall, the way you were already drifting
        // (or the way the camera faces if you came in square on).
        Vector3 flat = new Vector3(v.x, 0f, v.z);
        Vector3 along = flat - n * Vector3.Dot(flat, n);
        if (along.sqrMagnitude < 4f)
        {
            Vector3 camR = cam != null ? cam.transform.right : transform.right; camR.y = 0f;
            along = Vector3.ProjectOnPlane(camR, n);
            if (Vector3.Dot(player.WishDirection, along) < 0f) along = -along;
        }
        along = along.normalized * Mathf.Max(minWallRunSpeed + 2f, flat.magnitude * 0.75f);
        player.Body.linearVelocity = along + Vector3.up * Mathf.Max(v.y * 0.3f, 1f) - n * 1f;
        IsWallRunning = true; wallTime = 0f; WallRuns++;
        WallNormal = n;
        WallSide = Vector3.Dot(Vector3.Cross(Vector3.up, along.normalized), -n) >= 0f ? 1f : -1f;
        SteamFX.Burst(c.GetContact(0).point, 0.4f, 8, new Color(0.8f, 0.75f, 0.7f, 0.8f));
    }

    // ---- Slow motion: kicking off a wall plays out at half speed for a moment ----
    float slowTimer;
    const float SlowDuration = 0.7f, SlowScale = 0.45f;
    public bool InSlowMo => slowTimer > 0f;
    void StartSlowMo() { slowTimer = SlowDuration; }
    void UpdateSlowMo()
    {
        if (slowTimer <= 0f) return;
        slowTimer -= Time.unscaledDeltaTime;
        if (Time.timeScale <= 0f || InputReader.MenuOpen) return;   // paused or in a menu: leave time alone
        float k = Mathf.Clamp01(slowTimer / SlowDuration);
        // In fast, hold, ease back out.
        float ease = k > 0.75f ? (1f - k) / 0.25f : k < 0.35f ? k / 0.35f : 1f;
        Time.timeScale = Mathf.Lerp(1f, SlowScale, ease);
        if (slowTimer <= 0f) Time.timeScale = 1f;
    }

    public bool IsWallRunning { get; private set; }
    public Vector3 WallNormal { get; private set; }
    /// <summary>+1 wall on the right, -1 on the left (relative to the way you're going).</summary>
    public float WallSide { get; private set; }
    public bool IsSpinning => spinTimer > 0f;
    /// <summary>0..1 through the current spin.</summary>
    public float SpinProgress => IsSpinning ? 1f - spinTimer / spinDuration : 0f;
    public bool IsDashing => dashFx > 0f;
    public Vector3 DashDirection { get; private set; }
    public float SpinReachBonus => IsSpinning ? spinReachBonus : 0f;
    public int Dashes { get; private set; }
    public int WallRuns { get; private set; }
    public int KickOffs { get; private set; }
    public int Spins { get; private set; }

    PlayerController player;
    InputReader input;
    GasTank gas;
    Camera cam;
    GrappleHook[] hooks;
    float dashCool, dashFx, wallTime, wallCool, spinTimer, dustTimer, vortexTimer;
    int lastTapDir = -1; float lastTapTime = -10f; bool wasHeld;
    bool jumpRequest, slashRequest;
    Vector3 pendingDash;

    void Awake()
    {
        player = GetComponent<PlayerController>();
        input = FindFirstObjectByType<InputReader>();
        gas = GetComponent<GasTank>();
        cam = Camera.main;
        hooks = GetComponentsInChildren<GrappleHook>();
    }

    void Update()
    {
        if (input == null || player == null) return;
        UpdateSlowMo();
        float dt = Time.deltaTime;
        dashCool -= dt; dashFx -= dt; wallCool -= dt; dustTimer -= dt; vortexTimer -= dt;
        if (spinTimer > 0f) spinTimer -= dt;
        if (flipTimer > 0f) flipTimer -= dt;
        flipCool -= dt; bounceCool -= dt;
        // Trick keys: 1 = front flip, 2 = back flip, Shift = twist (Shift only twists with no rope out; on a rope it reels).
        if (!player.Grounded && !IsFlipping && flipCool <= 0f && !IsWallRunning)
        {
            if (input.FlipPressed) pendingTrick = Trick.FrontFlip;
            else if (input.BackFlipPressed) pendingTrick = Trick.BackFlip;
            else if (input.ReelPressed && !AnyHookAttached()) pendingTrick = Trick.Spin;
        }
        // ---- Double-tap detection on the move keys (8 directions) ----
        Vector2 m = input.Move;
        bool held = m.magnitude > 0.7f;
        if (held && !wasHeld)
        {
            int d = Mathf.RoundToInt(Mathf.Atan2(m.x, m.y) / (Mathf.PI / 4f));
            d = ((d % 8) + 8) % 8;
            if (d == lastTapDir && Time.time - lastTapTime < doubleTapWindow && !player.Grounded) { RequestDash(m); lastTapDir = -1; }
            else { lastTapDir = d; lastTapTime = Time.time; }
        }
        wasHeld = held;

        if (input.JumpPressed && IsWallRunning) jumpRequest = true;
        if (input.SlashPressed && !player.Grounded && player.Body.linearVelocity.magnitude >= spinMinSpeed && !IsSpinning) slashRequest = true;

        // ---- Effects ----
        Vector3 v = player.Body.linearVelocity;
        if (IsSpinning && vortexTimer <= 0f)
        {
            // A ring of gas wrapped round the line you're flying along.
            vortexTimer = 0.04f;
            Vector3 axis = v.sqrMagnitude > 1f ? v.normalized : transform.forward;
            Vector3 side = Vector3.Cross(axis, Vector3.up); if (side.sqrMagnitude < 0.01f) side = Vector3.right;
            float a = SpinProgress * Mathf.PI * 4f;
            Vector3 off = Quaternion.AngleAxis(a * Mathf.Rad2Deg, axis) * side.normalized * 1.3f;
            SteamFX.Burst(transform.position + Vector3.up * 1f + off, 0.35f, 4, new Color(1f, 1f, 1f, 0.85f));
        }
        if (!player.Grounded && v.magnitude > 20f && dustTimer <= 0f &&
            Physics.Raycast(transform.position + Vector3.up * 0.5f, Vector3.down, out RaycastHit g, 3f, ~(1 << 2), QueryTriggerInteraction.Ignore) &&
            g.collider.attachedRigidbody == null && g.normal.y > 0.7f)
        {
            dustTimer = 0.05f;
            SteamFX.Burst(g.point + Vector3.up * 0.2f - v.normalized * 1f, 0.6f, 5, new Color(0.62f, 0.52f, 0.4f, 0.8f));
        }
        if (IsWallRunning && dustTimer <= 0f)
        {
            dustTimer = 0.06f;
            SteamFX.Burst(transform.position + Vector3.up * 0.3f - WallNormal * 0.3f, 0.3f, 3, new Color(0.8f, 0.75f, 0.7f, 0.7f));
        }
    }

    void RequestDash(Vector2 m)
    {
        Vector3 fwd = cam != null ? cam.transform.forward : transform.forward; fwd.y = 0f; fwd.Normalize();
        Vector3 right = new Vector3(fwd.z, 0f, -fwd.x);
        pendingDash = (fwd * m.y + right * m.x).normalized;
    }

    /// <summary>Auto-test hooks: dash this way / spin now.</summary>
    public void TestDash(Vector3 worldDir) { pendingDash = new Vector3(worldDir.x, 0f, worldDir.z).normalized; }
    public void TestSpin() { slashRequest = true; }
    public void TestFlip(Vector2 move) { pendingTrick = move.y > 0.5f ? Trick.FrontFlip : move.y < -0.5f ? Trick.BackFlip : Mathf.Abs(move.x) > 0.5f ? Trick.Cartwheel : Trick.Spin; cartSide = Mathf.Sign(move.x == 0f ? 1f : move.x); }
    /// <summary>Auto-test hook: as if this trick key were pressed (1 = front flip, 2 = back flip, 0 = Shift twist).</summary>
    public void TestTaps(int n) { pendingTrick = n == 1 ? Trick.FrontFlip : n == 2 ? Trick.BackFlip : Trick.Spin; }

    void FixedUpdate()
    {
        if (player == null || player.Body.isKinematic) return;
        Rigidbody rb = player.Body;
        Vector3 v = rb.linearVelocity;
        float dt = Time.fixedDeltaTime;

        // ---- Air dash ----
        if (pendingDash != Vector3.zero)
        {
            Vector3 d = pendingDash; pendingDash = Vector3.zero;
            if (!player.Grounded && dashCool <= 0f && (gas == null || gas.Has(dashGasCost)))
            {
                gas?.TryUse(dashGasCost);
                Vector3 flat = new Vector3(v.x, 0f, v.z);
                // Keep what you had along the dash, drop half of the rest, then the burst on top.
                float along = Mathf.Max(0f, Vector3.Dot(flat, d));
                v = d * (along + dashSpeed) + (flat - d * Vector3.Dot(flat, d)) * 0.5f + Vector3.up * Mathf.Max(v.y, 2f);
                dashCool = dashCooldown; dashFx = 0.3f; DashDirection = d; Dashes++;
                SteamFX.Burst(transform.position + Vector3.up * 1f - d * 0.6f, 0.9f, 30, Color.white);
                SoundFX.Play(SoundFX.Clip.Whoosh, transform.position, 0.9f, 1.3f);
            }
        }

        // ---- Flips ----
        if (pendingTrick != Trick.None)
        {
            Trick tr = pendingTrick; pendingTrick = Trick.None;
            bool ok = tr == Trick.RunningCartwheel ? player.Grounded : !player.Grounded && !IsWallRunning;
            if (ok) v = StartTrick(tr, v, nudge: !autoCartNoNudge);
            autoCartNoNudge = false;
        }

        // ---- Gas spin ----
        if (slashRequest)
        {
            slashRequest = false;
            if (gas == null || gas.Has(4f)) { gas?.TryUse(4f); spinTimer = spinDuration; Spins++; SoundFX.Play(SoundFX.Clip.Whoosh, transform.position, 1f, 1.6f); }
        }

        // ---- Wall-run ----
        Vector3 flatV = new Vector3(v.x, 0f, v.z);
        float speed = flatV.magnitude;
        if (!IsWallRunning)
        {
            if (!player.Grounded && wallCool <= 0f && speed >= minWallRunSpeed && FindWall(flatV, out RaycastHit hit))
            {
                // Only when travelling along the wall, not straight into it.
                float into = -Vector3.Dot(flatV.normalized, hit.normal);
                if (into < 0.6f)
                {
                    IsWallRunning = true; wallTime = 0f; WallRuns++;
                    WallNormal = new Vector3(hit.normal.x, 0f, hit.normal.z).normalized;
                    WallSide = Vector3.Dot(Vector3.Cross(Vector3.up, flatV.normalized), -WallNormal) >= 0f ? 1f : -1f;
                }
            }
        }
        if (IsWallRunning)
        {
            wallTime += dt;
            bool hasWall = FindWall(-WallNormal, out RaycastHit hit) && hit.normal.y < 0.3f;
            if (hasWall) WallNormal = new Vector3(hit.normal.x, 0f, hit.normal.z).normalized;
            if (jumpRequest)
            {
                v += WallNormal * wallKickOut + Vector3.up * wallKickUp;
                EndWallRun(0.4f, "kicked off");
                // Kicking off a wall: a different move each time (cartwheel, a two-footed kick away, a back flip
                // or a corkscrew), all played out in slow motion.
                Transform vis = transform.Find("Visual");
                cartSide = vis != null && Vector3.Dot(WallNormal, vis.right) < 0f ? -1f : 1f;
                KickSide = -cartSide;
                Trick pick = NextKickMove(); KickOffs++;
                if (pick == Trick.WallKick) v += WallNormal * 3f;   // both feet drive off the wall: a harder push
                v = StartTrick(pick, v, nudge: false);
                kickTrick = true;
                StartSlowMo();
                SteamFX.Burst(transform.position + Vector3.up * 0.5f, 0.6f, 18, Color.white);
            }
            else if (AnyHookPullingAway() && wallTime > 0.15f)
            {
                // Grappled away from the wall: push off it in a cartwheel, in slow motion.
                v += WallNormal * wallKickOut * 0.6f + Vector3.up * 2f;
                EndWallRun(0.4f, "a hook pulled away");
                Transform vis = transform.Find("Visual");
                cartSide = vis != null && Vector3.Dot(WallNormal, vis.right) < 0f ? -1f : 1f;
                KickSide = -cartSide;
                if (!IsFlipping) { v = StartTrick(Trick.Cartwheel, v, nudge: false); kickTrick = true; StartSlowMo(); }
                SteamFX.Burst(transform.position + Vector3.up * 0.5f, 0.6f, 18, Color.white);
            }
            else if (!hasWall || player.Grounded || wallTime > maxWallRunTime || speed < minWallRunSpeed * 0.6f || AnyHookPullingAway())
            {
                EndWallRun(0.3f, !hasWall ? "ran off the end of the wall" : player.Grounded ? "landed" : wallTime > maxWallRunTime ? "ran out of time" : speed < minWallRunSpeed * 0.6f ? $"too slow ({speed:0} m/s)" : "a hook pulled away");
            }
            else
            {
                // Run along the face: no speed into the wall, a gentle sink, a slight pull to stay on it.
                Vector3 along = flatV - WallNormal * Vector3.Dot(flatV, WallNormal);
                along *= 1f - 0.15f * dt;   // a little drag from your boots
                float sink = Mathf.MoveTowards(v.y, -wallSinkSpeed, 90f * dt);   // beats (falling) gravity, so you sink at a steady pace
                float gap = hit.distance - 0.45f;
                v = along + Vector3.up * sink - WallNormal * Mathf.Clamp(gap * 6f, -2f, 4f);
            }
        }
        jumpRequest = false;
        rb.linearVelocity = v;
    }

    Vector3 StartTrick(Trick tr, Vector3 v, bool nudge = true)
    {
        Vector3 fwd = cam != null ? cam.transform.forward : transform.forward; fwd.y = 0f; fwd.Normalize();
        Vector3 right = new Vector3(fwd.z, 0f, -fwd.x);
        float k = nudge ? flipNudge : 0f;
        switch (tr)
        {
            case Trick.Spin: FlipAxis = Vector3.up; break;
            case Trick.Corkscrew: FlipAxis = Vector3.up; break;
            case Trick.WallKick: FlipAxis = Vector3.forward; break;   // posed specially: no full turn
            case Trick.FrontFlip: FlipAxis = Vector3.right; v += fwd * k * 0.6f + Vector3.down * k * 0.4f; break;
            case Trick.BackFlip: FlipAxis = Vector3.left; v += -fwd * k * 0.4f + Vector3.up * k * 0.9f; break;
            case Trick.Cartwheel: FlipAxis = new Vector3(0f, 0f, -cartSide); v += right * cartSide * k; break;
            case Trick.RunningCartwheel:
                // Hands down and wheel over sideways off the landing, without losing the run.
                cartSide = -cartSide;
                FlipAxis = new Vector3(0f, 0f, -cartSide);
                v.y = Mathf.Max(v.y, 6.5f);
                player.Launch();
                break;
        }
        CurrentTrick = tr; kickTrick = false;
        flipTimer = flipDuration; flipCool = flipDuration + flipCooldown; Flips++;
        SoundFX.Play(SoundFX.Clip.Whoosh, transform.position, 0.6f, 1.8f);
        return v;
    }

    void EndWallRun(float cooldown, string why) { IsWallRunning = false; wallCool = cooldown; LastWallRunEnd = why; LastWallRunTime = wallTime; }
    public string LastWallRunEnd { get; private set; } = "";
    public float LastWallRunTime { get; private set; }

    bool AnyHookPullingAway()
    {
        foreach (var h in hooks)
            if (h != null && h.IsAttached && Vector3.Dot((h.AnchorPoint - transform.position).normalized, WallNormal) > 0.5f) return true;
        return false;
    }

    /// <summary>A building face beside you (left or right of the way you're going, or along 'dir' when given).</summary>
    bool FindWall(Vector3 dir, out RaycastHit best)
    {
        best = default;
        Vector3 origin = transform.position + Vector3.up * 1f;
        Vector3 f = dir.sqrMagnitude > 0.01f ? dir.normalized : transform.forward;
        Vector3[] probes = IsWallRunning ? new[] { f } : new[] { Vector3.Cross(Vector3.up, f), -Vector3.Cross(Vector3.up, f) };
        float bestD = float.MaxValue; bool found = false;
        foreach (var p in probes)
        {
            if (Physics.Raycast(origin, p, out RaycastHit h, wallCheckDistance, ~(1 << 2), QueryTriggerInteraction.Ignore)
                && h.collider.attachedRigidbody == null && Mathf.Abs(h.normal.y) < 0.3f && h.distance < bestD)
            { best = h; bestD = h.distance; found = true; }
        }
        return found;
    }
}
