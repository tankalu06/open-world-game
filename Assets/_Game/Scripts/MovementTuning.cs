using UnityEngine;

/// <summary>
/// Every movement number in one asset. Because this is a ScriptableObject,
/// changes you make in the Inspector WHILE PLAYING are kept when you stop.
/// Create one with: Project window > right-click > Create > Titan Game > Movement Tuning.
/// </summary>
[CreateAssetMenu(fileName = "MovementTuning", menuName = "Titan Game/Movement Tuning")]
public class MovementTuning : ScriptableObject
{
    [Header("Ground (m/s, m/s²)")]
    public float walkSpeed = 7f;
    public float sprintSpeed = 12f;
    [Tooltip("How fast you reach walking speed")]
    public float groundAcceleration = 60f;
    [Tooltip("How fast you stop when you let go of the keys")]
    public float groundDeceleration = 45f;
    [Tooltip("Above sprint speed on the ground (landing from a swing, or let go of a rope) you skid on your boots and slow at this rate instead")]
    public float skidDeceleration = 11f;
    [Tooltip("Touching down at least this fast along the ground starts a slide on your backside (m/s)")]
    public float slideEntrySpeed = 14f;
    [Tooltip("A slide ends (you're back on your feet) once you've slowed below this (m/s)")]
    public float slideSpeed = 9f;
    [Tooltip("Coming down at least this steeply (m/s down) while moving fast: you land in a cartwheel over your hands instead")]
    public float angledLandingDrop = 10f;

    [Header("Jump and gravity")]
    [Tooltip("Jump apex height in metres")]
    public float jumpHeight = 1.6f;
    [Tooltip("Gravity in m/s². Real life is 9.81; games feel better heavier.")]
    public float gravity = 25f;
    public float maxFallSpeed = 60f;
    [Tooltip("Extra gravity while falling (not on a rope): you drop like a person, not a balloon.")]
    public float fallGravityMultiplier = 1.3f;
    [Tooltip("Landing faster than this (m/s down) is a heavy landing: knees buckle, you lose speed, the camera thumps.")]
    public float heavyLandingSpeed = 14f;
    [Tooltip("Seconds after walking off a ledge where a jump still works")]
    public float coyoteTime = 0.12f;
    [Tooltip("Seconds a jump press is remembered before landing")]
    public float jumpBuffer = 0.15f;

    [Header("Air")]
    [Tooltip("Steering acceleration in the air")]
    public float airAcceleration = 14f;
    [Tooltip("Air steering can't push you faster than this (ropes and gas can)")]
    public float maxAirControlSpeed = 10f;
    [Tooltip("Fraction of speed lost per second in the air")]
    public float airDrag = 0.05f;

    [Header("Ground detection")]
    public float groundCheckDistance = 0.15f;
    public float maxSlopeAngle = 58f;   // steep enough for the pitched roofs; walls are about 90

    [Header("Safety")]
    [Tooltip("Fall below this height and you respawn")]
    public float killHeight = -30f;
}
