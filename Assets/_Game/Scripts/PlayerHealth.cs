using UnityEngine;

/// <summary>
/// Player health, damage, knockback, being grabbed by a titan (with a mash-to-escape), dying and respawning.
/// Also draws the health bar, the red damage flash, the grab prompt and the death screen.
///
/// Put it on the Player (next to PlayerController). Everything else is found automatically.
/// </summary>
[DefaultExecutionOrder(90)]
public class PlayerHealth : MonoBehaviour
{
    [Header("Health")]
    public float maxHealth = 100f;
    [Tooltip("Seconds without being hit before health starts coming back")]
    public float regenDelay = 5f;
    public float regenPerSecond = 15f;
    [Tooltip("Brief safety window after a hit so one attack can't hit twice")]
    public float invulnerableAfterHit = 0.6f;

    [Header("Grabbed")]
    [Tooltip("Slashes needed to cut yourself free from a titan's hand")]
    public int escapeSlashes = 6;
    [Tooltip("Escape progress slowly drains if you stop slashing")]
    public float escapeDrainPerSecond = 0.15f;
    [Tooltip("Speed you're flung away at when you cut free")]
    public float escapeLaunchSpeed = 14f;

    [Header("Death")]
    public float respawnDelay = 3f;
    [Tooltip("Respawn automatically after dying (the mission turns this off when it's over)")]
    public bool autoRespawn = true;

    // ---- For other scripts ----
    public float Health { get; private set; }
    public float Fraction => maxHealth > 0f ? Health / maxHealth : 0f;
    public bool IsDead { get; private set; }
    public bool IsHeld => holder != null;
    public float EscapeProgress { get; private set; }
    public bool Invulnerable => Time.time < invulnerableUntil || IsDead;
    public event System.Action<float> Damaged;   // amount
    public event System.Action Died;
    public event System.Action Respawned;
    /// <summary>Raised when a titan eats the player (mission over, per the brief).</summary>
    public event System.Action WasDevoured;
    /// <summary>The titan currently holding the player, or null.</summary>
    public TitanAI Holder => holder;
    /// <summary>True once the titan has bitten down (no escape any more).</summary>
    public bool IsConsumed { get; private set; }

    PlayerController player;
    InputReader input;
    GasTank gas;
    Blades blades;
    GrappleHook[] hooks;
    Behaviour[] disableWhileHeld;
    Collider[] colliders;
    TitanAI holder;
    Transform holdPoint;
    float lastHitTime = -100f;
    float invulnerableUntil;
    float flash;          // red screen flash 0..1
    float deathTimer;
    string deathMessage = "";
    Texture2D white;

    // Blood on the "lens" (Blood & Gore only).
    struct Blot { public Vector2 pos; public float size, life, maxLife; public float rot; }
    readonly System.Collections.Generic.List<Blot> blots = new System.Collections.Generic.List<Blot>();
    static Texture2D blotTex;

    /// <summary>Splatters blood across the screen.</summary>
    public void SplatterScreen(int count, float size = 1f)
    {
        if (!GameSettings.BloodAndGore) return;
        for (int i = 0; i < count; i++)
            blots.Add(new Blot
            {
                pos = new Vector2(Random.value, Random.value),
                size = Random.Range(0.08f, 0.3f) * size,
                life = Random.Range(3f, 6f), maxLife = 6f,
                rot = Random.Range(0f, 360f)
            });
    }

    static Texture2D BlotTexture()
    {
        if (blotTex != null) return blotTex;
        const int n = 64;
        blotTex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var r = new System.Random(5);
        float[] lobes = new float[9];
        for (int i = 0; i < lobes.Length; i++) lobes[i] = 0.55f + (float)r.NextDouble() * 0.45f;
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                float a = Mathf.Atan2(dy, dx) / (Mathf.PI * 2f) * lobes.Length;
                int i0 = ((int)Mathf.Floor(a) % lobes.Length + lobes.Length) % lobes.Length;
                float edge = Mathf.Lerp(lobes[i0], lobes[(i0 + 1) % lobes.Length], a - Mathf.Floor(a));
                float d = Mathf.Sqrt(dx * dx + dy * dy) / edge;
                float alpha = Mathf.Clamp01((1f - d) * 6f);
                blotTex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        blotTex.Apply();
        return blotTex;
    }

    void Awake()
    {
        player = GetComponent<PlayerController>();
        input = FindFirstObjectByType<InputReader>();
        gas = GetComponent<GasTank>();
        blades = GetComponent<Blades>();
        hooks = GetComponentsInChildren<GrappleHook>();
        colliders = GetComponents<Collider>();
        disableWhileHeld = new Behaviour[]
        {
            player,
            GetComponent<GasThrusters>(),
            GetComponent<NapeStrike>(),
            GetComponent<AntiSnag>(),
            blades,
        };
        Health = maxHealth;
        white = Texture2D.whiteTexture;
    }

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        flash = Mathf.MoveTowards(flash, 0f, dt * 1.5f);

        if (IsDead)
        {
            deathTimer += dt;
            if (autoRespawn && deathTimer >= respawnDelay) Respawn();
            return;
        }

        // Fell out of the world.
        if (transform.position.y < -50f) Kill("You fell.");

        if (IsHeld)
        {
            UpdateHeld(Time.deltaTime);
            return;
        }

        if (Time.time - lastHitTime > regenDelay && Health < maxHealth)
            Health = Mathf.Min(maxHealth, Health + regenPerSecond * Time.deltaTime);
    }

    // ------------------------------------------------------------------ damage

    /// <summary>Hit the player. Knockback is a velocity added to the player.</summary>
    /// <summary>While shifted, blows land on the titan body instead (returns true if it took the hit).</summary>
    public static System.Func<float, bool> Redirect;

    public bool TakeHit(float damage, Vector3 knockback, string deathCause)
    {
        if (Redirect != null) return Redirect(damage);
        if (Invulnerable || IsHeld) return false;
        damage *= Profile.DamageTaken;   // difficulty
        Health -= damage;
        lastHitTime = Time.time;
        invulnerableUntil = Time.time + invulnerableAfterHit;
        flash = Mathf.Clamp01(0.35f + damage / maxHealth);
        Damaged?.Invoke(damage);
        BloodFX.Spray(transform.position + Vector3.up * 1f, knockback, 0.5f + damage / 80f, 25, false);
        if (damage >= 30f) SplatterScreen(Mathf.RoundToInt(damage / 15f), 0.7f);
        CameraShake.Add(Mathf.Clamp01(damage / 60f));

        if (knockback.sqrMagnitude > 0.01f && player != null)
        {
            // A big hit knocks your hooks loose.
            if (knockback.magnitude > 12f) foreach (GrappleHook h in hooks) h.Release();
            player.Body.linearVelocity += knockback;
        }

        if (Health <= 0f) { Kill(deathCause); }
        return true;
    }

    /// <summary>Auto-test: back to full health, not dead, not held.</summary>
    public void ResetForTest()
    {
        if (IsDead) return;
        Health = maxHealth;
    }

    public void Kill(string message)
    {
        if (IsDead) return;
        if (Redirect != null) { Redirect(40f); return; }
        if (IsHeld) ReleaseHold(Vector3.zero);
        IsDead = true;
        Health = 0f;
        deathTimer = 0f;
        deathMessage = message;
        flash = 1f;
        foreach (GrappleHook h in hooks) { h.Locked = true; h.Release(); }
        foreach (Behaviour b in disableWhileHeld) if (b != null) b.enabled = false;
        if (player != null) player.Body.linearVelocity = Vector3.zero;
        Died?.Invoke();
    }

    void Respawn()
    {
        IsDead = false;
        Health = maxHealth;
        foreach (Renderer r in GetComponentsInChildren<Renderer>()) r.enabled = true;
        invulnerableUntil = Time.time + 2f;
        foreach (GrappleHook h in hooks) h.Locked = false;
        foreach (Behaviour b in disableWhileHeld) if (b != null) b.enabled = true;
        if (player != null) player.Respawn();
        if (gas != null) gas.Refill(gas.capacity);
        Respawned?.Invoke();
    }

    // ------------------------------------------------------------------ grabbed

    /// <summary>A titan's hand closes around the player. Returns false if the player can't be grabbed right now.</summary>
    public bool TryGrab(TitanAI by, Transform hand)
    {
        if (Redirect != null) { Redirect(5f); return false; }   // it grabs at the shifter's neck: hurts the titan, can't take you
        if (IsDead || IsHeld || Time.time < invulnerableUntil) return false;
        holder = by;
        holdPoint = hand;
        EscapeProgress = 0f;
        flash = 0.5f;
        CameraShake.Add(0.5f);

        foreach (GrappleHook h in hooks) { h.Locked = true; h.Release(); }
        foreach (Behaviour b in disableWhileHeld) if (b != null) b.enabled = false;
        foreach (Collider c in colliders) c.enabled = false;
        if (player != null)
        {
            player.Body.linearVelocity = Vector3.zero;
            player.Body.isKinematic = true;
        }
        return true;
    }

    void UpdateHeld(float dt)
    {
        if (holdPoint == null || holder == null) { ReleaseHold(Vector3.up * 5f); return; }

        // Dangle in the fist.
        Vector3 p = holdPoint.position - Vector3.up * 0.9f;
        transform.position = p;
        if (player != null) player.Body.position = p;

        if (IsConsumed) return;   // too late
        EscapeProgress = Mathf.Max(0f, EscapeProgress - escapeDrainPerSecond * dt);
        if (input != null && input.SlashPressed)
        {
            EscapeProgress += 1f / Mathf.Max(1, escapeSlashes);
            SteamFX.Burst(holdPoint.position, 0.8f, 10);
            CameraShake.Add(0.15f);
            if (EscapeProgress >= 1f)
            {
                TitanAI from = holder;
                Vector3 away = (transform.position - from.transform.position);
                away.y = 0f;
                away = away.sqrMagnitude > 0.01f ? away.normalized : -from.transform.forward;
                ReleaseHold((away + Vector3.up * 0.8f).normalized * escapeLaunchSpeed);
                from.OnPlayerEscaped();
            }
        }
    }

    /// <summary>Let go of the player (they cut free, or the titan was killed or lost its arm).</summary>
    public void ReleaseHold(Vector3 launchVelocity)
    {
        if (!IsHeld) return;
        holder = null;
        holdPoint = null;
        EscapeProgress = 0f;
        IsConsumed = false;
        invulnerableUntil = Time.time + 1.2f;

        foreach (Collider c in colliders) c.enabled = true;
        if (player != null)
        {
            player.Body.isKinematic = false;
            player.Body.linearVelocity = launchVelocity;
        }
        if (!IsDead)
        {
            foreach (GrappleHook h in hooks) h.Locked = false;
            foreach (Behaviour b in disableWhileHeld) if (b != null) b.enabled = true;
        }
    }

    /// <summary>The titan bites down (Blood &amp; Gore on): the body disappears into its mouth; escape is no longer possible.</summary>
    public void Consume()
    {
        if (!IsHeld || IsConsumed) return;
        IsConsumed = true;
        SplatterScreen(14, 1.4f);
        foreach (Renderer r in GetComponentsInChildren<Renderer>()) r.enabled = false;
        flash = 1f;
        CameraShake.Add(0.8f);
    }

    /// <summary>Called by the titan when it gets the player to its mouth.</summary>
    public void Devoured()
    {
        if (!IsHeld) return;
        ReleaseHold(Vector3.zero);
        WasDevoured?.Invoke();  // first, so the mission reports the right reason
        Kill("DEVOURED");
        deathTimer = 1.2f;      // hard cut to black: the moment itself is never shown
    }

    // ------------------------------------------------------------------ HUD

    void OnGUI()
    {
        float w = Screen.width, h = Screen.height;

        // Blood on the lens: drips slowly down and fades.
        if (blots.Count > 0)
        {
            Texture2D tex = BlotTexture();
            for (int i = blots.Count - 1; i >= 0; i--)
            {
                Blot b = blots[i];
                if (Event.current.type == EventType.Repaint)
                {
                    b.life -= Time.unscaledDeltaTime;
                    b.pos.y += Time.unscaledDeltaTime * 0.01f;
                    blots[i] = b;
                }
                if (b.life <= 0f) { blots.RemoveAt(i); continue; }
                float px = b.size * h;
                GUI.color = new Color(0.45f, 0.01f, 0.02f, Mathf.Clamp01(b.life / 2f) * 0.85f);
                Matrix4x4 m = GUI.matrix;
                Vector2 c = new Vector2(b.pos.x * w, b.pos.y * h);
                GUIUtility.RotateAroundPivot(b.rot, c);
                GUI.DrawTexture(new Rect(c.x - px * 0.5f, c.y - px * 0.5f, px, px), tex);
                GUI.matrix = m;
            }
            GUI.color = Color.white;
        }

        // Red damage flash around the screen edges.
        if (flash > 0.01f)
        {
            GUI.color = new Color(0.6f, 0f, 0f, flash * 0.55f);
            float edge = h * 0.12f;
            GUI.DrawTexture(new Rect(0, 0, w, edge), white);
            GUI.DrawTexture(new Rect(0, h - edge, w, edge), white);
            GUI.DrawTexture(new Rect(0, 0, edge, h), white);
            GUI.DrawTexture(new Rect(w - edge, 0, edge, h), white);
            GUI.color = Color.white;
        }

        // Health bar (bottom left, above the gas bar area).
        float bw = 220f, bh = 12f, x = 20f, y = h - 70f;
        GUI.color = new Color(0f, 0f, 0f, 0.6f);
        GUI.DrawTexture(new Rect(x - 2, y - 2, bw + 4, bh + 4), white);
        Color hc = Color.Lerp(new Color(0.85f, 0.1f, 0.1f), new Color(0.3f, 0.85f, 0.35f), Fraction);
        GUI.color = hc;
        GUI.DrawTexture(new Rect(x, y, bw * Fraction, bh), white);
        GUI.color = Color.white;
        GUI.Label(new Rect(x, y - 18f, 200f, 18f), "HEALTH");

        var big = new GUIStyle(GUI.skin.label) { fontSize = 30, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };

        if (IsHeld && !IsConsumed)
        {
            float pulse = 0.6f + 0.4f * Mathf.Sin(Time.unscaledTime * 12f);
            GUI.color = new Color(1f, 0.85f, 0.2f, pulse);
            GUI.Label(new Rect(0, h * 0.62f, w, 40f), "GRABBED!  MASH RIGHT-CLICK TO CUT FREE", big);
            GUI.color = new Color(0f, 0f, 0f, 0.7f);
            GUI.DrawTexture(new Rect(w * 0.35f - 2, h * 0.62f + 44f, w * 0.3f + 4, 16f), white);
            GUI.color = new Color(1f, 0.85f, 0.2f);
            GUI.DrawTexture(new Rect(w * 0.35f, h * 0.62f + 46f, w * 0.3f * EscapeProgress, 12f), white);
            GUI.color = Color.white;
        }

        if (IsDead)
        {
            float a = Mathf.Clamp01(deathTimer / 1.2f);
            GUI.color = new Color(0f, 0f, 0f, a * 0.85f);
            GUI.DrawTexture(new Rect(0, 0, w, h), white);
            GUI.color = new Color(0.85f, 0.15f, 0.1f, a);
            GUI.Label(new Rect(0, h * 0.42f, w, 50f), deathMessage, big);
            GUI.color = new Color(1f, 1f, 1f, a * 0.7f);
            GUI.Label(new Rect(0, h * 0.42f + 50f, w, 30f), "Respawning...", new GUIStyle(big) { fontSize = 16, fontStyle = FontStyle.Normal });
            GUI.color = Color.white;
        }
    }
}
