using UnityEngine;

/// <summary>
/// Every grapple number in one asset. Changes made while playing are kept.
/// Create one with: Project window > right-click > Create > Titan Game > Grapple Settings.
/// </summary>
[CreateAssetMenu(fileName = "GrappleSettings", menuName = "Titan Game/Grapple Settings")]
public class GrappleSettings : ScriptableObject
{
    [Header("Firing")]
    [Tooltip("Furthest a hook can reach, in metres from the player")]
    public float maxRange = 90f;
    [Tooltip("How fast the hook flies out (m/s)")]
    public float hookTravelSpeed = 420f;
    [Tooltip("How fast the wire winds back in after letting go (m/s)")]
    public float retractSpeed = 220f;

    [Header("Aim assist")]
    [Tooltip("Off = the hook goes exactly where the crosshair points")]
    public bool aimAssist = true;
    [Tooltip("How far from the crosshair the assist looks for anchors (fraction of screen height)")]
    [Range(0f, 0.2f)] public float assistRadius = 0.06f;
    [Tooltip("Aiming at a wall just below a roof edge moves the anchor up to the edge")]
    public bool edgeSnap = true;
    public float edgeSnapDistance = 6f;
    [Tooltip("Left hook aims slightly left of the crosshair, right hook slightly right (fraction of screen width)")]
    [Range(0f, 0.1f)] public float sideAimOffset = 0.025f;
    [Tooltip("How strongly the assist prefers points close to the crosshair")]
    public float centreWeight = 1f;
    [Tooltip("How strongly the assist prefers points higher up")]
    public float heightWeight = 0.6f;

    [Header("Rope")]
    [Tooltip("While a hook is held, the gear winds you in at this speed (m/s). Set to 0 for a pure pendulum.")]
    public float autoReelSpeed = 6f;
    [Tooltip("Holding Shift while hooked winds you in this fast instead (m/s)")]
    public float boostReelSpeed = 35f;
    [Tooltip("Gas used per second while Shift-reeling")]
    public float boostReelGasPerSecond = 6f;
    [Tooltip("The rope never gets shorter than this")]
    public float minRopeLength = 2f;
    [Tooltip("How firmly the rope pulls you back when you drift past its length (0 = never, 1 = instantly)")]
    [Range(0f, 1f)] public float constraintStiffness = 0.5f;

    [Header("Swinging")]
    [Tooltip("How much WASD can steer you while hanging on a rope (m/s²)")]
    public float swingSteerAcceleration = 8f;

    [Header("Visuals")]
    public float ropeWidth = 0.035f;
    public Color ropeColor = new Color(0.12f, 0.10f, 0.09f);
    [Tooltip("Metres of sag per metre of slack rope")]
    public float slackSag = 0.6f;
    [Range(4, 64)] public int ropeSegments = 24;
}
