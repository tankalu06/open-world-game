using UnityEngine;

/// <summary>
/// Physics-based player: walking, sprinting, jumping, air steering and custom gravity.
/// Put it on an EMPTY GameObject; it adds its own Rigidbody, collider and placeholder body.
/// The object's position is the player's FEET.
/// The grapple system (Step 2) will plug into this through Body, Grounded and ExternalControl.
/// </summary>
[RequireComponent(typeof(Rigidbody), typeof(CapsuleCollider))]
public class PlayerController : MonoBehaviour
{
    [Header("References (auto-filled if left empty)")]
    public MovementTuning tuning;
    public InputReader input;
    public Transform cameraTransform;

    // ---- Read by other scripts ----
    public Rigidbody Body { get; private set; }
    public bool Grounded { get; private set; }
    public Vector3 GroundNormal { get; private set; } = Vector3.up;
    /// <summary>Camera-relative move direction on the ground plane, length 0..1.</summary>
    public Vector3 WishDirection { get; private set; }
    public float Speed => Body.linearVelocity.magnitude;
    /// <summary>When true (e.g. hanging on a rope), ground movement stops fighting other forces.</summary>
    public bool ExternalControl { get; set; }
    /// <summary>Set while riding a horse: the body is carried by the saddle and faces the way the horse faces.</summary>
    public Transform RideSeat { get; set; }
    /// <summary>Time.time of the last landing and how hard it was (m/s straight down).</summary>
    public float LastLandingTime { get; private set; } = -10f;
    public float LastLandingSpeed { get; private set; }
    /// <summary>Skidding along the ground on your boots, faster than you can run.</summary>
    public bool IsSliding { get; private set; }
    /// <summary>Time.time you last came down steeply at speed (lands in a hand cartwheel).</summary>
    public float LastAngledLandingTime { get; private set; } = -10f;
    /// <summary>Just hopped off the ground (a jump or a running trick): ropes shouldn't pin you back down.</summary>
    public bool Launching => jumpCooldown > 0f;
    /// <summary>Leave the ground now (velocity is set by the caller).</summary>
    public void Launch() { jumpCooldown = 0.25f; lastGroundedTime = -10f; Grounded = false; }
    bool wasGrounded = true;
    float lastAirVy;

    CapsuleCollider capsule;
    Transform visual;
    Vector3 spawnPosition;
    float lastGroundedTime = -10f;
    float jumpBufferTimer;
    float jumpCooldown;
    readonly RaycastHit[] hits = new RaycastHit[8];

    void Awake()
    {
        Body = GetComponent<Rigidbody>();
        capsule = GetComponent<CapsuleCollider>();
        if (tuning == null) tuning = ScriptableObject.CreateInstance<MovementTuning>();
        if (input == null) input = FindFirstObjectByType<InputReader>();
        if (cameraTransform == null && Camera.main != null) cameraTransform = Camera.main.transform;

        // Rigidbody set-up: we handle gravity ourselves, and rotation is frozen.
        Body.useGravity = false;
        Body.mass = 70f;
        Body.linearDamping = 0f;
        Body.angularDamping = 0f;
        Body.interpolation = RigidbodyInterpolation.Interpolate;               // smooth on screen
        Body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic; // no tunnelling at speed
        Body.constraints = RigidbodyConstraints.FreezeRotation;

        // Frictionless capsule: slides along walls instead of sticking (anti-snag, part 1).
        capsule.height = 1.8f;
        capsule.radius = 0.35f;
        capsule.center = new Vector3(0f, 0.9f, 0f);
        capsule.sharedMaterial = new PhysicsMaterial("PlayerFrictionless")
        {
            dynamicFriction = 0f,
            staticFriction = 0f,
            bounciness = 0f,
            frictionCombine = PhysicsMaterialCombine.Minimum,
            bounceCombine = PhysicsMaterialCombine.Minimum
        };

        BuildPlaceholderBody();
        spawnPosition = transform.position;
    }

    void BuildPlaceholderBody()
    {
        // A capsule with a "nose" so you can see which way the player faces.
        visual = new GameObject("Visual").transform;
        visual.SetParent(transform, false);

        var bodyMesh = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        DestroyImmediate(bodyMesh.GetComponent<Collider>());
        bodyMesh.name = "BodyMesh";
        bodyMesh.transform.SetParent(visual, false);
        bodyMesh.transform.localPosition = new Vector3(0f, 0.9f, 0f);
        bodyMesh.transform.localScale = new Vector3(0.7f, 0.9f, 0.7f);

        var nose = GameObject.CreatePrimitive(PrimitiveType.Cube);
        DestroyImmediate(nose.GetComponent<Collider>());
        nose.name = "Nose";
        nose.transform.SetParent(visual, false);
        nose.transform.localPosition = new Vector3(0f, 1.45f, 0.35f);
        nose.transform.localScale = new Vector3(0.25f, 0.12f, 0.2f);
    }

    GearTricks wallTricks;

    void Update()
    {
        if (input == null) return;

        if (input.JumpPressed) jumpBufferTimer = tuning.jumpBuffer;

        // Turn WASD into a direction relative to where the camera is looking.
        Vector3 forward = cameraTransform != null ? cameraTransform.forward : transform.forward;
        forward.y = 0f;
        if (forward.sqrMagnitude < 0.0001f) forward = transform.forward;
        forward.Normalize();
        Vector3 right = new Vector3(forward.z, 0f, -forward.x);
        Vector2 m = input.Move;
        WishDirection = Vector3.ClampMagnitude(forward * m.y + right * m.x, 1f);

        if (RideSeat != null)
        {
            Vector3 f = RideSeat.forward; f.y = 0f;
            if (f.sqrMagnitude > 0.001f) visual.rotation = Quaternion.LookRotation(f.normalized, Vector3.up);
            return;
        }
        // Turn the placeholder body to face where we're going.
        Vector3 v = Body.linearVelocity;
        Vector3 flat = new Vector3(v.x, 0f, v.z);
        Vector3 face = WishDirection.sqrMagnitude > 0.01f ? WishDirection : (flat.sqrMagnitude > 1f ? flat : Vector3.zero);
        if (wallTricks == null) wallTricks = GetComponent<GearTricks>();
        if (wallTricks != null && wallTricks.IsWallRunning)
        {
            // On a wall you always face the way you're running along it, never into it or backwards.
            Vector3 along = flat - wallTricks.WallNormal * Vector3.Dot(flat, wallTricks.WallNormal);
            if (along.sqrMagnitude > 0.5f) face = along;
        }
        if (face != Vector3.zero)
        {
            Quaternion targetRot = Quaternion.LookRotation(face.normalized, Vector3.up);
            visual.rotation = Quaternion.Slerp(visual.rotation, targetRot, 1f - Mathf.Exp(-12f * Time.deltaTime));
        }

        if (transform.position.y < tuning.killHeight) Respawn();
    }

    void FixedUpdate()
    {
        if (RideSeat != null) { Grounded = true; return; }
        if (Body.isKinematic) return;   // held still (cutscene, auto-test): nothing to move
        float dt = Time.fixedDeltaTime;
        jumpBufferTimer -= dt;
        jumpCooldown -= dt;

        CheckGround();
        Vector3 v = Body.linearVelocity;

        // Touching down. With pace and coming in low, you slide on your backside. With pace and coming
        // down steeply, you go over your hands in a cartwheel (GearTricks does the move). With no pace,
        // a hard drop buckles the knees and costs you speed. A plain hop is just a landing.
        float flatSpeed = new Vector3(v.x, 0f, v.z).magnitude;
        if (Grounded && !wasGrounded)
        {
            float drop = -lastAirVy;
            if (false && flatSpeed >= 9f && drop >= tuning.angledLandingDrop)   // (hand cartwheels on landing: removed, they looked odd)
            {
                LastAngledLandingTime = Time.time;
                LastLandingTime = Time.time; LastLandingSpeed = 0f;   // no crouch: the cartwheel takes it
                SteamFX.Burst(transform.position + Vector3.up * 0.15f, 0.7f, 12, new Color(0.62f, 0.52f, 0.4f, 0.8f));
            }
            else if (flatSpeed >= tuning.slideEntrySpeed)
            {
                IsSliding = true;
                LastLandingTime = Time.time; LastLandingSpeed = 0f;
                SteamFX.Burst(transform.position + Vector3.up * 0.15f, 0.6f, 10, new Color(0.62f, 0.52f, 0.4f, 0.8f));
            }
        }
        if (Grounded && !wasGrounded && -lastAirVy > 4f && LastLandingTime != Time.time)
        {
            LastLandingTime = Time.time; LastLandingSpeed = -lastAirVy;
            if (-lastAirVy > tuning.heavyLandingSpeed)
            {
                float hard = Mathf.Clamp01((-lastAirVy - tuning.heavyLandingSpeed) / 20f);
                if (!ExternalControl) { v.x *= Mathf.Lerp(0.75f, 0.45f, hard); v.z *= Mathf.Lerp(0.75f, 0.45f, hard); }
                CameraShake.Add(0.15f + 0.35f * hard);
                SteamFX.Burst(transform.position + Vector3.up * 0.15f, 0.6f + hard, 10 + (int)(20 * hard), new Color(0.62f, 0.52f, 0.4f, 0.8f));
                SoundFX.Play(SoundFX.Clip.Thud, transform.position, 0.5f + 0.5f * hard, 1.2f - 0.3f * hard);
            }
        }
        wasGrounded = Grounded;
        // A slide lasts until you slow down or leave the ground; it never starts from just running.
        if (!Grounded || flatSpeed < tuning.slideSpeed) IsSliding = false;
        if (!Grounded) lastAirVy = v.y;

        if (!ExternalControl)
        {
            if (Grounded)
            {
                // Accelerate towards the target velocity along the ground.
                float targetSpeed = (input != null && input.ReelHeld) ? tuning.sprintSpeed : tuning.walkSpeed;
                Vector3 desired = Vector3.ProjectOnPlane(WishDirection * targetSpeed, GroundNormal);
                Vector3 along = Vector3.ProjectOnPlane(v, GroundNormal);
                float rate = WishDirection.sqrMagnitude > 0.01f ? tuning.groundAcceleration : tuning.groundDeceleration;
                // Coming in faster than you can run: skid it off on your boots rather than stopping dead.
                if (along.magnitude > targetSpeed + 0.5f) rate = tuning.skidDeceleration;
                along = Vector3.MoveTowards(along, desired, rate * dt);

                // Keep feet on the ground (no little hops over bumps) unless we just jumped.
                float normalSpeed = Vector3.Dot(v, GroundNormal);
                if (normalSpeed > 0f && jumpCooldown <= 0f) normalSpeed = 0f;
                v = along + GroundNormal * normalSpeed;
            }
            else if (wallTricks != null && wallTricks.IsWallRunning)
            {
                // On a wall your feet carry you: keys pressed into the wall (or back) don't bleed the run's speed away.
            }
            else
            {
                // Air steering: can change direction freely, but can't add speed past maxAirControlSpeed.
                Vector3 flat = new Vector3(v.x, 0f, v.z);
                Vector3 next = flat + WishDirection * tuning.airAcceleration * dt;
                float limit = Mathf.Max(flat.magnitude, tuning.maxAirControlSpeed);
                if (next.magnitude > limit) next = next.normalized * limit;
                v.x = next.x;
                v.z = next.z;
            }
        }

        // Jump (with coyote time and input buffering so it never feels like it ignored you).
        bool canJump = Time.time - lastGroundedTime <= tuning.coyoteTime && jumpCooldown <= 0f;
        if (jumpBufferTimer > 0f && canJump)
        {
            v.y = Mathf.Sqrt(2f * tuning.gravity * tuning.jumpHeight);
            jumpBufferTimer = 0f;
            jumpCooldown = 0.2f;
            lastGroundedTime = -10f;
            Grounded = false;
        }

        // Gravity and air drag.
        if (!Grounded)
        {
            // Heavier on the way down than on the way up (unless a rope is holding you): a person's arc.
            float g = tuning.gravity * (v.y < 0f && !ExternalControl ? tuning.fallGravityMultiplier : 1f);
            v.y -= g * dt;
            v *= 1f - tuning.airDrag * dt;
        }
        if (v.y < -tuning.maxFallSpeed) v.y = -tuning.maxFallSpeed;

        Body.linearVelocity = v;
    }

    void CheckGround()
    {
        // Cast a sphere a little way down from just above the feet, ignoring our own collider.
        float r = capsule.radius * 0.95f;
        Vector3 origin = transform.position + Vector3.up * (r + 0.05f);
        int count = Physics.SphereCastNonAlloc(origin, r, Vector3.down, hits,
            0.05f + tuning.groundCheckDistance, Physics.AllLayers, QueryTriggerInteraction.Ignore);

        bool found = false;
        float best = float.MaxValue;
        Vector3 normal = Vector3.up;
        for (int i = 0; i < count; i++)
        {
            RaycastHit h = hits[i];
            if (h.collider.attachedRigidbody == Body) continue;
            Vector3 n = h.normal;
            if (h.distance <= 0f)
            {
                // Already touching it: only ground if it's under our feet. A wall we're pressed against
                // isn't floor (counting it as floor would let you hang on walls with gravity switched off).
                Vector3 cp = h.collider is MeshCollider mc && !mc.convex ? h.collider.bounds.ClosestPoint(origin) : h.collider.ClosestPoint(origin);
                Vector3 away = origin - cp;
                n = away.sqrMagnitude > 0.000001f ? away.normalized : Vector3.up;
            }
            if (Vector3.Angle(n, Vector3.up) > tuning.maxSlopeAngle) continue;
            if (h.distance < best)
            {
                best = h.distance;
                normal = n;
                found = true;
            }
        }

        Grounded = found && jumpCooldown <= 0f;
        GroundNormal = Grounded ? normal : Vector3.up;
        if (Grounded) lastGroundedTime = Time.time;
    }

    /// <summary>Missions: move the player and make this the respawn point.</summary>
    public void SetSpawn(Vector3 position)
    {
        spawnPosition = position;
        Respawn();
        Physics.SyncTransforms();
    }

    public void Respawn()
    {
        Body.position = spawnPosition;
        transform.position = spawnPosition;
        Body.linearVelocity = Vector3.zero;
    }
}
