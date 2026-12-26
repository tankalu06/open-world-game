using UnityEngine;

/// <summary>
/// Stops walls from killing your momentum. Put it on the Player.
///  - Glancing hit: you keep your speed and slide along the wall.
///  - Head-on crash: you're deflected up the wall with part of your speed, instead of stopping dead.
///  - Pinned against a wall while hooked (e.g. reeling into the wall you hooked): after a moment you're pushed off.
/// Landings on floors and roofs are left alone.
/// </summary>
[DefaultExecutionOrder(80)] // runs last, so it sees the velocity that actually goes into the physics step
public class AntiSnag : MonoBehaviour
{
    [Header("Wall hits")]
    [Tooltip("Ignore hits slower than this (m/s)")]
    public float minSpeed = 6f;
    [Tooltip("Impacts steeper than this (degrees from the wall surface) count as head-on")]
    public float headOnAngle = 65f;
    [Tooltip("Fraction of the along-the-wall speed kept on a glancing hit")]
    [Range(0f, 1f)] public float glancingKeep = 0.95f;
    [Tooltip("Fraction of total speed kept on a head-on hit (turned into sliding up the wall)")]
    [Range(0f, 1f)] public float headOnKeep = 0.4f;
    [Tooltip("Small push away from the wall on a head-on hit (m/s)")]
    public float headOnPushOff = 2f;

    [Header("Unsticking")]
    [Tooltip("Seconds pinned against a wall while hooked before you're pushed off")]
    public float stuckTime = 0.35f;
    public float unstickPush = 5f;
    public float unstickLift = 6f;

    PlayerController player;
    GrappleHook[] hooks;
    Vector3 lastVelocity;
    float stuckTimer;

    void Awake()
    {
        player = GetComponent<PlayerController>();
        hooks = GetComponentsInChildren<GrappleHook>();
    }

    readonly Collider[] embedHits = new Collider[16];
    CapsuleCollider capsule;

    void FixedUpdate()
    {
        // The velocity we're about to move with, before any collision changes it.
        lastVelocity = player.Body.linearVelocity;
        Unembed();
    }

    /// <summary>
    /// Safety net: if the player ever ends up inside a building or rock (squeezed by a titan, a bad
    /// spawn, anything), push them straight back out by the shortest way and stop the motion into it.
    /// </summary>
    void Unembed()
    {
        if (capsule == null) capsule = GetComponent<CapsuleCollider>();
        if (capsule == null || player.Body.isKinematic) return;
        Transform t = transform;
        Vector3 centre = t.TransformPoint(capsule.center);
        float half = Mathf.Max(0f, capsule.height * 0.5f - capsule.radius);
        Vector3 a = centre + t.up * half, b = centre - t.up * half;
        int n = Physics.OverlapCapsuleNonAlloc(a, b, capsule.radius + 0.05f, embedHits, ~0, QueryTriggerInteraction.Ignore);
        if (n == 0) return;
        // Resolve against everything at once from the body's real position (wedged between a chimney
        // and a roof, say), a few passes so one push can't shove you into the next thing.
        Vector3 pos = player.Body.position;
        Quaternion rot = player.Body.rotation;
        bool moved = false, unresolved = false;
        for (int pass = 0; pass < 4; pass++)
        {
            bool any = false;
            for (int i = 0; i < n; i++)
            {
                Collider c = embedHits[i];
                if (c == null || c == capsule || c.attachedRigidbody != null) continue;   // only static world geometry
                if (!Physics.ComputePenetration(capsule, pos, rot, c, c.transform.position, c.transform.rotation, out Vector3 dir, out float dist)) continue;
                if (dist < 0.08f) continue;                                    // normal contact: let physics handle it
                pos += dir * (dist + 0.02f);
                float into = Vector3.Dot(player.Body.linearVelocity, dir);
                if (into < 0f) player.Body.linearVelocity -= dir * into;
                any = moved = true;
                if (Time.time > nextEmbedLog) { Debug.Log($"[Player] pushed out of {c.name} ({(c.transform.parent != null ? c.transform.parent.name : "-")}) by {dist:0.00} m"); nextEmbedLog = Time.time + 1f; }
            }
            unresolved = any;
            if (!any) break;
        }
        // Still wedged after every pass (a tight wedge where pushing out of one surface pushes into the
        // other, like a sloped buttress meeting the ground): lift straight up to the first clear spot.
        if (unresolved)
        {
            Vector3 offA = a - player.Body.position, offB = b - player.Body.position;
            for (float up = 0.25f; up <= 4f; up += 0.25f)
            {
                Vector3 p = player.Body.position + Vector3.up * up;
                if (Physics.CheckCapsule(p + offA, p + offB, capsule.radius * 0.98f, ~(1 << 2), QueryTriggerInteraction.Ignore))
                {
                    // CheckCapsule also sees the player's own collider; make sure only static geometry blocks.
                    int m = Physics.OverlapCapsuleNonAlloc(p + offA, p + offB, capsule.radius * 0.98f, embedHits, ~(1 << 2), QueryTriggerInteraction.Ignore);
                    bool blocked = false;
                    for (int i = 0; i < m; i++) if (embedHits[i] != capsule && embedHits[i].attachedRigidbody == null) { blocked = true; break; }
                    if (blocked) continue;
                }
                pos = p;
                if (player.Body.linearVelocity.y < 0f) player.Body.linearVelocity = new Vector3(player.Body.linearVelocity.x, 0f, player.Body.linearVelocity.z);
                moved = true;
                Debug.Log($"[Player] lifted {up:0.00} m out of a wedge");
                break;
            }
        }
        if (moved) player.Body.position = pos;
    }

    float nextEmbedLog;

    void OnCollisionEnter(Collision collision)
    {
        Vector3 n = AverageNormal(collision);
        if (n == Vector3.zero || n.y > 0.5f) return; // floor or roof (up to ~60 degrees): a normal landing

        Vector3 vIn = lastVelocity;
        float speed = vIn.magnitude;
        if (speed < minSpeed) return;

        float into = Vector3.Dot(vIn, -n);
        if (into <= 0f) return; // moving away from the wall already

        Vector3 along = Vector3.ProjectOnPlane(vIn, n);
        float angle = Mathf.Asin(Mathf.Clamp01(into / speed)) * Mathf.Rad2Deg; // 0 = parallel, 90 = straight in

        Vector3 result;
        if (angle < headOnAngle)
        {
            // Glancing: keep the sliding part of your velocity.
            result = along * glancingKeep;
        }
        else
        {
            // Head-on: turn part of your speed into a slide up the wall, with a little push off it.
            Vector3 upWall = Vector3.ProjectOnPlane(Vector3.up, n);
            if (upWall.sqrMagnitude < 0.0001f) upWall = Vector3.up;
            upWall.Normalize();
            Vector3 dir = (along + upWall * speed * 0.6f).normalized;
            result = dir * (speed * headOnKeep) + n * headOnPushOff;
        }
        player.Body.linearVelocity = result;
    }

    void OnCollisionStay(Collision collision)
    {
        Vector3 n = AverageNormal(collision);
        bool wall = n != Vector3.zero && n.y < 0.5f;
        bool hooked = AnyHookAttached();

        if (wall && hooked && player.Body.linearVelocity.magnitude < 2f)
        {
            stuckTimer += Time.fixedDeltaTime;
            if (stuckTimer > stuckTime)
            {
                player.Body.linearVelocity += n * unstickPush + Vector3.up * unstickLift;
                stuckTimer = 0f;
            }
        }
        else
        {
            stuckTimer = 0f;
        }
    }

    void OnCollisionExit(Collision collision)
    {
        stuckTimer = 0f;
    }

    bool AnyHookAttached()
    {
        foreach (GrappleHook h in hooks) if (h != null && h.IsAttached) return true;
        return false;
    }

    static Vector3 AverageNormal(Collision collision)
    {
        Vector3 sum = Vector3.zero;
        int count = collision.contactCount;
        for (int i = 0; i < count; i++) sum += collision.GetContact(i).normal;
        return count > 0 ? sum.normalized : Vector3.zero;
    }
}
