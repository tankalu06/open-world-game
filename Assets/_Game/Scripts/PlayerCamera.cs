using UnityEngine;

/// <summary>
/// Over-the-shoulder third-person camera.
///  - Collision avoidance: never goes through walls.
///  - Speed FOV kick: the view widens as you go faster.
///  - Pulls back a little at high speed so you can see where you're going.
///  - Swing roll: tilts slightly into turns while airborne.
///  - Hides the player's body when the camera is squashed right up against it.
/// Put it on the Main Camera and drag the Player into "Target".
/// </summary>
[DefaultExecutionOrder(100)] // after the player has moved this frame
public class PlayerCamera : MonoBehaviour
{
    [Header("Target")]
    public Transform target;
    public InputReader input;

    [Header("Framing")]
    [Tooltip("Point the camera orbits, relative to the player's feet")]
    public Vector3 pivotOffset = new Vector3(0f, 1.6f, 0f);
    [Tooltip("How far behind the character the camera sits (m). Close, so you see the character and the gear clearly.")]
    public float chaseDistance = 2.9f;
    [Tooltip("Sideways offset so the player sits left of centre (crosshair stays clear)")]
    public float followShoulder = 0.55f;
    public float minPitch = -70f;
    public float maxPitch = 80f;

    [Header("Speed feel")]
    public float baseFov = 70f;
    [Tooltip("Extra field of view at full speed")]
    public float maxFovKick = 18f;
    [Tooltip("Extra distance behind the player at full speed")]
    public float chaseExtraAtSpeed = 1.3f;
    [Tooltip("Speed (m/s) where the effects start")]
    public float speedEffectStart = 14f;
    [Tooltip("Speed (m/s) where the effects are at full strength")]
    public float speedEffectFull = 45f;
    public float speedEffectSmoothing = 5f;

    [Header("Swing roll")]
    [Tooltip("Maximum camera tilt in degrees")]
    public float maxRoll = 12f;
    [Tooltip("Sideways speed (m/s) that gives full tilt")]
    public float rollFullSpeed = 30f;
    public float rollSmoothing = 4f;

    [Header("Collision")]
    public float collisionRadius = 0.4f;
    public float minDistance = 0.1f;
    [Tooltip("How quickly the camera eases back out after being pushed in")]
    public float returnSpeed = 6f;
    public LayerMask collisionMask = ~0;
    [Tooltip("How far the camera rises over your head when a wall is right behind you")]
    public float blockedRaise = 0.5f;
    [Tooltip("How fast the camera slides between shoulders when one side is blocked (m/s)")]
    public float shoulderSwitchSpeed = 3f;
    [Tooltip("Hide the player's body only when the camera gets closer than this")]
    public float hideBodyBelow = 0.45f;

    float yaw;
    float pitch = 10f;
    float currentDistance;
    float speedBlend;
    float roll;
    float blockedBlend;
    GearTricks tricks;
    float dashKick;
    float currentShoulder;
    Camera cam;
    Rigidbody targetBody;
    PlayerController player;
    Renderer[] bodyRenderers = new Renderer[0];
    bool bodyHidden;
    readonly RaycastHit[] hits = new RaycastHit[8];
    readonly Collider[] overlaps = new Collider[8];

    void Start()
    {
        cam = GetComponent<Camera>();
        // A close near plane, so when the camera is squeezed against a wall its edges never cut into it.
        if (cam != null) cam.nearClipPlane = 0.12f;   // not too close: depth precision for the far city (lensClearance keeps it out of walls)
        // Small building trim (window frames, tiles, shutters) isn't drawn beyond 150 m: you can't
        // make it out at that range anyway, and it saves a lot of drawing.
        if (cam != null)
        {
            float[] cull = new float[32];
            cull[WardDetail.TrimLayer] = 150f;
            cam.layerCullDistances = cull;
        }
        if (input == null) input = FindFirstObjectByType<InputReader>();
        if (target != null)
        {
            yaw = target.eulerAngles.y;
            targetBody = target.GetComponent<Rigidbody>();
            player = target.GetComponent<PlayerController>();
        }
        currentDistance = chaseDistance;
        currentShoulder = followShoulder;
    }

    float nextPivotReport;

    /// <summary>Missions and cutscenes: point the camera this way (degrees, 0 = +z).</summary>
    public void SetYaw(float degrees, float pitchDegrees = 10f) { yaw = degrees; pitch = pitchDegrees; }

    void LateUpdate()
    {
        if (target == null) return;
        float dt = Time.deltaTime;

        // The placeholder body is created when the game starts, so look for it once it exists.
        if (bodyRenderers.Length == 0)
        {
            Transform visual = target.Find("Visual");
            if (visual != null) bodyRenderers = visual.GetComponentsInChildren<Renderer>();
        }

        // ---- Look input ----
        if (input != null)
        {
            yaw += input.LookDelta.x;
            pitch -= input.LookDelta.y;
            pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
        }

        // ---- Speed effects ----
        Vector3 velocity = targetBody != null ? targetBody.linearVelocity : Vector3.zero;
        float speed = velocity.magnitude;
        float targetBlend = Mathf.InverseLerp(speedEffectStart, speedEffectFull, speed);
        speedBlend = Mathf.Lerp(speedBlend, targetBlend, 1f - Mathf.Exp(-speedEffectSmoothing * dt));
        if (tricks == null && target != null) tricks = target.GetComponent<GearTricks>();
        dashKick = Mathf.Lerp(dashKick, tricks != null && tricks.IsDashing ? 1f : 0f, 1f - Mathf.Exp(-12f * dt));
        if (cam != null) cam.fieldOfView = baseFov + maxFovKick * speedBlend + 9f * dashKick;   // a punch of FOV on an air dash

        // ---- Roll: tilt with sideways speed relative to the view, only in the air ----
        bool airborne = player != null && !player.Grounded;
        Vector3 flatRight = Quaternion.Euler(0f, yaw, 0f) * Vector3.right;
        float sideways = Vector3.Dot(velocity, flatRight);
        float targetRoll = airborne ? -Mathf.Clamp(sideways / rollFullSpeed, -1f, 1f) * maxRoll : 0f;
        if (tricks != null && tricks.IsWallRunning) targetRoll = -tricks.WallSide * 11f;   // lean away from the wall you're running on
        roll = Mathf.Lerp(roll, targetRoll, 1f - Mathf.Exp(-rollSmoothing * dt));

        // ---- Position with collision ----
        // Normal framing (A): over the right shoulder.
        // Blocked framing (B): if a wall is right behind you, rise up over your head instead of pushing into it.
        Quaternion lookRotation = Quaternion.Euler(pitch, yaw, 0f);
        float wantedDistance = chaseDistance + chaseExtraAtSpeed * speedBlend;
        Vector3 pivotA = target.position + pivotOffset;
        // Never put the pivot inside something (a low ceiling, an overhang, a titan you're clinging to):
        // pull it down towards the player's chest if the way up is blocked.
        {
            Vector3 chest = target.position + Vector3.up * 0.6f;
            Vector3 up = pivotA - chest;
            float upLen = up.magnitude;
            if (upLen > 0.01f && Physics.SphereCast(chest, 0.2f, up / upLen, out RaycastHit ph, upLen, collisionMask, QueryTriggerInteraction.Ignore)
                && !Ignored(ph.collider))
                pivotA = chest + up / upLen * Mathf.Max(0f, ph.distance - 0.05f);
        }
        // Diagnostic: report (at most once a second) if the camera's pivot is ever inside solid geometry.
        if (Time.unscaledTime > nextPivotReport)
        {
            int n = Physics.OverlapSphereNonAlloc(pivotA, 0.05f, overlaps, collisionMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                if (Ignored(overlaps[i])) continue;
                Transform par = overlaps[i].transform.parent;
                Debug.Log($"[Camera] pivot inside {overlaps[i].name} ({(par != null ? par.name : "-")}) at {pivotA}");
                nextPivotReport = Time.unscaledTime + 1f;
                break;
            }
        }

        // Shoulder switching: try right shoulder, centre and left shoulder; slide towards whichever has room.
        // The right shoulder is preferred unless another option has clearly more space.
        float bestShoulder = followShoulder;
        float bestAllowed = Cast(pivotA, lookRotation * new Vector3(followShoulder, 0f, -wantedDistance));
        float[] options = { 0f, -followShoulder };
        foreach (float s in options)
        {
            float a = Cast(pivotA, lookRotation * new Vector3(s, 0f, -wantedDistance));
            if (a > bestAllowed + 0.4f)
            {
                bestAllowed = a;
                bestShoulder = s;
            }
        }
        currentShoulder = Mathf.MoveTowards(currentShoulder, bestShoulder, dt * shoulderSwitchSpeed);

        // If every shoulder is still badly blocked, rise up a little over your head.
        Vector3 pivotB = pivotA + Vector3.up * blockedRaise;
        Vector3 offsetB = lookRotation * new Vector3(0f, 0f, -wantedDistance * 0.8f);
        float allowedB = Cast(pivotB, offsetB);
        bool preferB = bestAllowed < wantedDistance * 0.4f && allowedB > bestAllowed + 0.5f;
        blockedBlend = Mathf.MoveTowards(blockedBlend, preferB ? 1f : 0f, dt * 4f);

        Vector3 offsetA = lookRotation * new Vector3(currentShoulder, 0f, -wantedDistance);
        Vector3 pivot = Vector3.Lerp(pivotA, pivotB, blockedBlend);
        Vector3 offset = Vector3.Lerp(offsetA, offsetB, blockedBlend);
        float wanted = offset.magnitude;
        Vector3 dir = offset / wanted;
        float allowed = Cast(pivot, offset);

        // Snap in instantly (never see through walls), ease back out smoothly.
        if (allowed < currentDistance) currentDistance = allowed;
        else currentDistance = Mathf.Lerp(currentDistance, allowed, 1f - Mathf.Exp(-returnSpeed * dt));

        Vector3 camPos = KeepLensClear(pivot + dir * currentDistance, pivot);
        transform.SetPositionAndRotation(camPos, Quaternion.Euler(pitch, yaw, roll));

        // ---- Hide the body only if the camera is truly jammed against it ----
        bool hide = currentDistance < hideBodyBelow;
        if (hide != bodyHidden)
        {
            bodyHidden = hide;
            foreach (Renderer r in bodyRenderers) if (r != null) r.enabled = !hide;
        }
    }

    /// <summary>After a cinematic showed the body regardless, put back whatever this camera last decided.</summary>
    public void ReapplyBodyHiding() { foreach (Renderer r in bodyRenderers) if (r != null) r.enabled = !bodyHidden; }

    [Tooltip("The lens never gets closer than this to a wall (more than the near plane's corners, so you never see inside)")]
    public float lensClearance = 0.27f;
    readonly Collider[] lensOverlaps = new Collider[16];

    /// <summary>
    /// Last line of defence against seeing inside a building: if the camera spot is inside a wall or within
    /// lensClearance of one, push it back out on the open side (or towards the player if it's buried).
    /// </summary>
    Vector3 KeepLensClear(Vector3 pos, Vector3 pivot)
    {
        for (int iter = 0; iter < 4; iter++)
        {
            int n = Physics.OverlapSphereNonAlloc(pos, lensClearance, lensOverlaps, collisionMask, QueryTriggerInteraction.Ignore);
            bool moved = false;
            for (int i = 0; i < n; i++)
            {
                Collider c = lensOverlaps[i];
                if (Ignored(c)) continue;
                Vector3 cp = c is MeshCollider mc && !mc.convex ? c.bounds.ClosestPoint(pos) : c.ClosestPoint(pos);
                Vector3 away = pos - cp;
                float d = away.magnitude;
                if (d < 0.0001f)
                {
                    // Buried inside it: come back towards the player until we're out.
                    Vector3 toPivot = pivot - pos;
                    float len = toPivot.magnitude;
                    pos = len > 0.25f ? pos + toPivot / len * 0.25f : pivot;
                }
                else if (d < lensClearance)
                {
                    pos += away / d * (lensClearance - d + 0.01f);
                }
                else continue;
                moved = true;
            }
            if (!moved) break;
        }
        return pos;
    }

    /// <summary>The player, and loose physics debris (severed limbs, rubble), never push the camera around.</summary>
    bool Ignored(Collider c)
    {
        Rigidbody rb = c.attachedRigidbody;
        if (rb == null) return false;
        return rb == targetBody || !rb.isKinematic;
    }

    /// <summary>True if a sphere at 'position' overlaps anything solid (other than the player).</summary>
    bool TouchesWorld(Vector3 position, float radius)
    {
        int count = Physics.OverlapSphereNonAlloc(position, radius, overlaps, collisionMask, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            if (Ignored(overlaps[i])) continue;
            return true;
        }
        return false;
    }

    /// <summary>How far the camera can go from 'from' along 'offset' without being blocked or clipping into a wall.</summary>
    float Cast(Vector3 from, Vector3 offset)
    {
        float wanted = offset.magnitude;
        if (wanted < 0.001f) return 0f;
        Vector3 dir = offset / wanted;
        float allowed = wanted;

        // 1) Thin line: is anything actually between the player and the camera spot?
        //    (A thick sweep would scrape corners you're brushing past and wrongly snap the camera in.)
        int count = Physics.RaycastNonAlloc(from, dir, hits, wanted, collisionMask, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            if (Ignored(hits[i].collider)) continue;
            allowed = Mathf.Min(allowed, Mathf.Max(minDistance, hits[i].distance - 0.15f));
        }

        // 2) Room check at the camera spot only: if the camera would be inside or touching a wall there,
        //    step it closer until it fits.
        for (float d = allowed; d > minDistance; d -= 0.2f)
        {
            if (!TouchesWorld(from + dir * d, collisionRadius)) return d;
        }
        return minDistance;
    }
}
