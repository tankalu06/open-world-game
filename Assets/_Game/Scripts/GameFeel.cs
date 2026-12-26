using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Combat feel in one place: sounds for hooks, gas, slashes, cuts, titan footsteps, growls and impacts;
/// slow-motion on kills; screen shake from nearby footsteps. Listens to the other scripts, so none of
/// them need to know about it. Created automatically by GameBootstrap.
/// </summary>
public class GameFeel : MonoBehaviour
{
    [Header("Kill slow-motion")]
    [Range(0.05f, 1f)] public float killSlowScale = 0.25f;
    [Tooltip("Real-time seconds")]
    public float killSlowDuration = 0.55f;

    [Header("Volume")]
    [Range(0f, 1f)] public float masterVolume = 0.9f;
    [Range(0f, 1f)] public float gasHissVolume = 0.35f;

    [Header("Content")]
    [Tooltip("Blood sprays, splats and the chewing close-up. Off = steam only and a hard cut.")]
    public bool bloodAndGore = true;

    public static GameFeel Instance { get; private set; }

    PlayerController player;
    PlayerHealth health;
    InputReader input;
    Blades blades;
    GasThrusters thrusters;
    GrappleHook[] hooks;
    GrappleHook.State[] lastHookStates;
    AudioSource gasLoop, windLoop, droneLoop;
    float heartTimer, breathTimer = 2f;
    float bellTimer = 25f, voiceTimer = 3f;
    readonly HashSet<TitanBody> known = new HashSet<TitanBody>();
    readonly Dictionary<TitanAI, TitanAI.State> lastAI = new Dictionary<TitanAI, TitanAI.State>();
    float scanTimer;
    float slowTimer;

    void Awake() { Instance = this; SoundFX.TitanAt = TitanNear; }
    void OnDestroy() { if (SoundFX.TitanAt == (System.Func<Vector3, TitanBody>)TitanNear) SoundFX.TitanAt = null; }

    void OnValidate() { if (Application.isPlaying) GameSettings.BloodAndGore = bloodAndGore; }

    void Start()
    {
        bloodAndGore = GameSettings.BloodAndGore;
        player = FindFirstObjectByType<PlayerController>();
        input = FindFirstObjectByType<InputReader>();
        if (player != null)
        {
            health = player.GetComponent<PlayerHealth>();
            blades = player.GetComponent<Blades>();
            thrusters = player.GetComponent<GasThrusters>();
            hooks = player.GetComponentsInChildren<GrappleHook>();
            lastHookStates = new GrappleHook.State[hooks.Length];
            gasLoop = SoundFX.CreateLoop(SoundFX.Clip.Hiss, player.transform);
            windLoop = SoundFX.CreateLoop(SoundFX.Clip.Wind, player.transform);
            droneLoop = SoundFX.CreateLoop(SoundFX.Clip.Drone, player.transform);
            if (health != null)
            {
                health.Damaged += dmg => SoundFX.Play(SoundFX.Clip.Hurt, player.transform.position, Mathf.Clamp01(0.5f + dmg / 80f) * masterVolume, 1f, false);
                health.Died += () => SoundFX.Play(SoundFX.Clip.Death, player.transform.position, masterVolume, 1f, false);
            }
        }
        AudioListener.volume = 1f;
    }

    void Update()
    {
        float dt = Time.unscaledDeltaTime;

        // Pick up any new titans (the spawner creates them during play).
        scanTimer -= dt;
        if (scanTimer <= 0f)
        {
            scanTimer = 1f;
            foreach (TitanBody t in FindObjectsByType<TitanBody>(FindObjectsSortMode.None)) Register(t);
        }

        UpdatePlayerSounds();
        UpdateTitanBreathing(Time.deltaTime);
        UpdateTitanVoices();
        UpdateAmbience(dt);

        // Kill slow-motion (doesn't fight Blades' shorter hit-stop, which goes even slower).
        if (slowTimer > 0f)
        {
            slowTimer -= dt;
            if (Time.timeScale > killSlowScale) Time.timeScale = killSlowScale;
            if (slowTimer <= 0f && Mathf.Approximately(Time.timeScale, killSlowScale)) Time.timeScale = 1f;
        }
    }

    void OnDisable()
    {
        if (slowTimer > 0f) Time.timeScale = 1f;
    }

    /// <summary>Wind that rises with height and speed, a distant bell now and then, and humming or giggling titans.</summary>
    void UpdateAmbience(float dt)
    {
        if (player == null) return;
        if (windLoop != null)
        {
            float height = Mathf.Clamp01(player.transform.position.y / 50f);
            float speed = Mathf.Clamp01(player.Speed / 50f);
            windLoop.volume = Mathf.Lerp(windLoop.volume, (0.12f + 0.25f * height + 0.35f * speed) * masterVolume, dt * 2f);
            windLoop.pitch = 0.85f + 0.4f * speed;
        }

        // Dread: the drone and a heartbeat swell as a hunting titan closes in; chasers breathe heavily.
        float nearest = float.MaxValue; TitanBody closest = null;
        foreach (TitanBody t in known)
        {
            if (t == null || t.IsDead) continue;
            var ai = t.GetComponent<TitanAI>();
            if (ai == null || !ai.IsAware) continue;
            float d = Vector3.Distance(t.transform.position, player.transform.position);
            if (d < nearest) { nearest = d; closest = t; }
        }
        float dread = closest != null ? Mathf.Clamp01(1f - nearest / 60f) : 0f;
        if (droneLoop != null) droneLoop.volume = Mathf.Lerp(droneLoop.volume, (0.1f + 0.5f * dread) * masterVolume, dt);
        heartTimer -= dt;
        if (dread > 0.35f && heartTimer <= 0f)
        {
            heartTimer = Mathf.Lerp(1.1f, 0.45f, dread);
            SoundFX.Play(SoundFX.Clip.Heartbeat, player.transform.position, 0.5f * dread * masterVolume, 1f, false);
        }
        breathTimer -= dt;
        if (closest != null && nearest < 45f && breathTimer <= 0f)
        {
            breathTimer = Random.Range(2.2f, 4f);
            SoundFX.Play(SoundFX.Clip.Breath, closest.Head.position, 0.9f * masterVolume, 0.8f / Mathf.Sqrt(closest.height / 9f));
        }

        bellTimer -= dt;
        if (bellTimer <= 0f)
        {
            bellTimer = Random.Range(45f, 100f);
            SoundFX.Play(SoundFX.Clip.Bell, player.transform.position, 0.18f * masterVolume, Random.Range(0.95f, 1.02f), false);
        }

        voiceTimer -= dt;
        if (voiceTimer <= 0f)
        {
            voiceTimer = Random.Range(3f, 7f);
            foreach (TitanBody t in known)
            {
                if (t == null || t.IsDead || t.traits == null || t.traits.quirk != Quirk.HumsOrGiggles) continue;
                if (Vector3.Distance(t.transform.position, player.transform.position) > 70f || Random.value > 0.5f) continue;
                bool giggle = t.traits.archetype == Archetype.Grinner || t.traits.archetype == Archetype.ChildFace || Random.value < 0.3f;
                float size = t.height / 9f;
                SoundFX.Play(giggle ? SoundFX.Clip.Giggle : SoundFX.Clip.Hum, t.Head.position, 0.7f * masterVolume, 1f / Mathf.Sqrt(size));
            }
        }
    }

    TitanBody TitanNear(Vector3 p)
    {
        TitanBody best = null; float bd = float.MaxValue;
        foreach (TitanBody t in known)
        {
            if (t == null || t.isDummy) continue;
            Vector3 h = t.Head != null ? t.Head.position : t.transform.position;
            float d = Vector3.Distance(h, p);
            if (d < t.height * 0.6f + 6f && d < bd) { bd = d; best = t; }
        }
        return best;
    }

    readonly Dictionary<TitanBody, float> runBreath = new Dictionary<TitanBody, float>();
    readonly Dictionary<TitanBody, bool> breathIn = new Dictionary<TitanBody, bool>();
    float moanTimer = 6f;

    /// <summary>Running titans pant, rasping in and out; titans that can see you moan now and then.</summary>
    void UpdateTitanBreathing(float dt)
    {
        if (player == null) return;
        Vector3 p = player.transform.position;
        foreach (TitanBody t in known)
        {
            if (t == null || t.IsDead || t.isDummy) continue;
            float d = Vector3.Distance(t.transform.position, p);
            if (d > 90f || t.CurrentSpeed < t.walkSpeed * 1.4f) continue;
            runBreath.TryGetValue(t, out float timer);
            timer -= dt;
            if (timer <= 0f)
            {
                breathIn.TryGetValue(t, out bool inh); inh = !inh; breathIn[t] = inh;
                TitanVoices.Breath(t, inh, Mathf.Clamp01(1f - d / 90f) * 0.9f * masterVolume);
                timer = inh ? 0.75f : 0.95f;
            }
            runBreath[t] = timer;
        }
        moanTimer -= dt;
        if (moanTimer <= 0f)
        {
            moanTimer = Random.Range(5f, 11f);
            TitanBody pick = null; float pd = 140f;
            foreach (TitanBody t in known)
                if (t != null && !t.IsDead && !t.isDummy) { float d = Vector3.Distance(t.transform.position, p); if (d < pd && Random.value < 0.6f) { pd = d; pick = t; } }
            if (pick != null) TitanVoices.Say(pick, "moan", 0.8f * masterVolume);
        }
    }

    public void Register(TitanBody t)
    {
        if (t == null || !known.Add(t)) return;
        t.Died += OnTitanDied;
        t.Footstep += OnFootstep;
        t.PartCut += OnPartCut;
    }

    // ------------------------------------------------------------------ player

    void UpdatePlayerSounds()
    {
        if (player == null) return;
        Vector3 p = player.transform.position;

        for (int i = 0; i < hooks.Length; i++)
        {
            GrappleHook.State s = hooks[i].CurrentState;
            if (s != lastHookStates[i])
            {
                if (s == GrappleHook.State.Flying) SoundFX.Play(SoundFX.Clip.HookFire, p, 0.55f * masterVolume, 1f, false);
                if (s == GrappleHook.State.Attached) SoundFX.Play(SoundFX.Clip.Clank, hooks[i].AnchorPoint, 0.7f * masterVolume);
                lastHookStates[i] = s;
            }
        }

        if (gasLoop != null)
        {
            bool boosting = thrusters != null && thrusters.IsBoosting && thrusters.enabled;
            gasLoop.volume = Mathf.MoveTowards(gasLoop.volume, boosting ? gasHissVolume * masterVolume : 0f, Time.unscaledDeltaTime * 3f);
            gasLoop.pitch = 0.9f + Mathf.Clamp01(player.Speed / 60f) * 0.4f;
        }

        if (input != null && input.SlashPressed && blades != null && blades.enabled && !blades.Broken)
            SoundFX.Play(SoundFX.Clip.Whoosh, p, 0.6f * masterVolume, Random.Range(0.95f, 1.15f), false);
    }

    // ------------------------------------------------------------------ titans

    void UpdateTitanVoices()
    {
        foreach (TitanBody tb in known)
        {
            if (tb == null) continue;
            var ai = tb.GetComponent<TitanAI>();
            if (ai == null) continue;
            lastAI.TryGetValue(ai, out TitanAI.State prev);
            TitanAI.State now = ai.CurrentState;
            if (now == prev) continue;
            lastAI[ai] = now;
            var body = ai.GetComponent<TitanBody>();
            float size = body != null ? body.height / 9f : 1f;
            Vector3 head = body != null ? body.Head.position : ai.transform.position;
            if (now == TitanAI.State.Chase && prev != TitanAI.State.Attack && prev != TitanAI.State.Holding && prev != TitanAI.State.Slammed)
                SoundFX.Play(SoundFX.Clip.Roar, head, 0.8f * masterVolume, 1.1f / Mathf.Sqrt(size));
            else if (now == TitanAI.State.Investigate)
                SoundFX.Play(SoundFX.Clip.Growl, head, 0.6f * masterVolume, 1f / Mathf.Sqrt(size));
            else if (now == TitanAI.State.Slammed && body != null)
            {
                SoundFX.Play(SoundFX.Clip.BigImpact, body.transform.position + body.transform.forward * body.height * 0.5f, masterVolume, 0.9f / Mathf.Sqrt(size));
            }
            else if (now == TitanAI.State.Holding && player != null)
                SoundFX.Play(SoundFX.Clip.Grip, player.transform.position, 0.8f * masterVolume, 1f, false);
        }
    }

    void OnFootstep(TitanBody t, Vector3 at)
    {
        float size = t.height / 9f;
        float vol = Mathf.Clamp01(0.75f + 0.25f * size) * masterVolume;
        if (t.isDummy) SoundFX.Play(SoundFX.Clip.Thud, at, vol, 0.85f / Mathf.Sqrt(size));
        else TitanVoices.Step(t, at, vol);   // bare feet slamming stone: thump, slap, rumble and skittering grit
        StartCoroutine(Echo(at, vol * 0.25f, 0.85f / Mathf.Sqrt(size)));
        if (player != null)
        {
            float d = Vector3.Distance(player.transform.position, at);
            float shake = Mathf.Clamp01(1f - d / (t.height * 4f)) * Mathf.Min(0.12f * size, 0.38f);
            if (shake > 0.005f) CameraShake.Add(shake);
        }
    }

    System.Collections.IEnumerator Echo(Vector3 at, float vol, float pitch)
    {
        yield return new WaitForSeconds(0.18f);
        SoundFX.Play(SoundFX.Clip.Thud, at, vol, pitch * 0.9f);
    }

    void OnPartCut(TitanBody t, TitanPart.PartType type, Vector3 at)
    {
        SoundFX.Play(SoundFX.Clip.Slice, at, 0.9f * masterVolume);
        if (t.isDummy) { SoundFX.Play(SoundFX.Clip.Clank, at, 0.7f * masterVolume, 0.7f); SteamFX.Burst(at, 0.8f, 20); return; }
        SoundFX.Play(SoundFX.Clip.Steam, at, 0.4f * masterVolume, 1.2f);
        TitanVoices.Say(t, "pain", masterVolume);
        Vector3 outward = at - t.transform.position; outward.y = Mathf.Max(outward.y * 0.2f, 0.3f);
        BloodFX.Spray(at, outward, 1.2f * Mathf.Sqrt(t.height / 9f), 90);
        CameraShake.Add(0.15f);
        if (type == TitanPart.PartType.LegLeft || type == TitanPart.PartType.LegRight)
            if (t.BothLegsCut) SoundFX.Play(SoundFX.Clip.BigImpact, t.transform.position, 0.7f * masterVolume, 1.2f);
    }

    void OnTitanDied(TitanBody t)
    {
        Vector3 nape = t.NapeTransform != null ? t.NapeTransform.position : t.transform.position;
        SoundFX.Play(SoundFX.Clip.NapeKill, nape, masterVolume, 1f, false);
        if (t.isDummy) { SoundFX.Play(SoundFX.Clip.Chime, nape, 0.5f * masterVolume, 1.2f, false); CameraShake.Add(0.2f); return; }
        BloodFX.Spray(nape, -t.transform.forward + Vector3.up * 0.4f, 1.4f * Mathf.Sqrt(t.height / 9f), 130);
        TitanVoices.Say(t, "death", masterVolume);
        // The kill shot: your face, the nape, the fall (bosses always; ordinary titans unless you're mid-swarm).
        KillCam.Play(t, nape, !string.IsNullOrEmpty(t.modelName) && t.modelName.StartsWith("Primal"));
        SoundFX.Play(SoundFX.Clip.Steam, nape, 0.8f * masterVolume, 0.8f);
        SoundFX.Play(SoundFX.Clip.Chime, nape, 0.5f * masterVolume, 1f, false);
        CameraShake.Add(0.45f);
        if (KillCam.Phase < 0) slowTimer = killSlowDuration;
        StartCoroutine(FallImpact(t));
    }

    System.Collections.IEnumerator FallImpact(TitanBody t)
    {
        yield return new WaitForSeconds(t.fallDuration);
        if (t == null) yield break;
        SoundFX.Play(SoundFX.Clip.BigImpact, t.transform.position + t.transform.forward * t.height * 0.4f, masterVolume, 0.85f);
        Vector3 body = t.transform.position + t.transform.up * t.height * 0.45f;
        BloodFX.Pool(body, t.height * 0.35f);
        BloodFX.Spray(body, Vector3.up, 1.5f * Mathf.Sqrt(t.height / 9f), 120);
        if (player != null)
        {
            float d = Vector3.Distance(player.transform.position, t.transform.position);
            CameraShake.Add(Mathf.Clamp01(1f - d / (t.height * 4f)) * 0.7f);
        }
    }
}
