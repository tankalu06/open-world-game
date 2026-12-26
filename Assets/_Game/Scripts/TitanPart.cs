using UnityEngine;

/// <summary>
/// Tag on every collider of a titan, saying which body part it is.
/// Blades (M2 step 2) read this to decide what a cut does. Added automatically by TitanBody.
/// </summary>
public class TitanPart : MonoBehaviour
{
    public enum PartType { Body, Head, EyeLeft, EyeRight, Nape, ArmLeft, ArmRight, LegLeft, LegRight, ThroatSac }

    public PartType type;
    public TitanBody titan;
    [Tooltip("Small targets (a throat-sac) can only be locked onto from this close. 0 = the lock-on's full range")]
    public float maxLockRange = 0f;
}
