using UnityEngine;

/// <summary>
/// The gear's gas supply. Put it on the Player.
/// Gas is used by boosting (GasThrusters) and fast reeling (GrappleHook with Shift).
/// It refills slowly while standing on something, and quickly at a resupply station.
/// </summary>
[DefaultExecutionOrder(40)]
public class GasTank : MonoBehaviour
{
    [Header("Gas")]
    public float capacity = 100f;
    [Tooltip("Refill per second while standing on the ground or a roof")]
    public float groundRegenPerSecond = 8f;
    [Tooltip("Refill per second while inside a resupply station")]
    public float resupplyRatePerSecond = 80f;

    public float Current { get; private set; }
    public float Fraction => capacity > 0f ? Current / capacity : 0f;
    public bool IsEmpty => Current <= 0.01f;
    public bool AtResupply => resupplyContacts > 0;

    PlayerController player;
    int resupplyContacts;

    void Awake()
    {
        Current = capacity;
        player = GetComponent<PlayerController>();
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (AtResupply) Refill(resupplyRatePerSecond * dt);
        else if (player != null && player.Grounded) Refill(groundRegenPerSecond * dt);
    }

    /// <summary>Uses up to 'amount'. Returns false only if the tank was already empty.</summary>
    public bool TryUse(float amount)
    {
        if (Current <= 0f) return false;
        Current = Mathf.Max(0f, Current - amount * Profile.GasUse);
        return true;
    }

    public bool Has(float amount) => Current >= amount;

    /// <summary>Fill the tank (resupply flags, mission start, auto-test).</summary>
    public void Refill() => Current = capacity;

    public void Refill(float amount) => Current = Mathf.Min(capacity, Current + amount);

    public void EnterResupply() => resupplyContacts++;

    public void ExitResupply() => resupplyContacts = Mathf.Max(0, resupplyContacts - 1);
}
