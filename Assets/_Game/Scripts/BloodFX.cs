using System.Collections.Generic;
using UnityEngine;

/// <summary>Game-wide options. Blood &amp; Gore is on by default (Tanish's choice); saved between sessions.</summary>
public static class GameSettings
{
    const string GoreKey = "TitanGame.BloodAndGore";
    public static bool BloodAndGore
    {
        get => PlayerPrefs.GetInt(GoreKey, 1) == 1;
        set { PlayerPrefs.SetInt(GoreKey, value ? 1 : 0); PlayerPrefs.Save(); }
    }
}

/// <summary>
/// Realistic blood: a fast jet of streaking droplets, heavier drops that arc and fall, and a fine red mist that
/// hangs for a moment. Drops that hit the street, a roof or a wall leave glossy, crisp-edged splatter there
/// (streaked the way they were travelling). Titan blood steams away after a while. Nothing if Blood &amp; Gore is off.
/// Call BloodFX.Spray(position, direction, size).
/// </summary>
public static class BloodFX
{
    static Material dropMaterial, mistMaterial;
    static Material[] splatMaterials;
    static Mesh quad;
    static readonly Queue<GameObject> splats = new Queue<GameObject>();
    const int MaxSplats = 140;
    public static int SplatsMade { get; private set; }
    public static int WallSplats { get; private set; }

    /// <summary>A spray of blood. direction = main spray direction (can be zero for all around).</summary>
    public static void Spray(Vector3 position, Vector3 direction, float size, int count = 60, bool titanBlood = true)
    {
        if (!GameSettings.BloodAndGore) return;
        float drop = Mathf.Min(size, 1.1f);   // droplet size: blood breaks into small drops however big the wound
        Quaternion rot = direction.sqrMagnitude > 0.001f ? Quaternion.LookRotation(direction.normalized) : Quaternion.identity;
        bool cone = direction.sqrMagnitude > 0.001f;

        // 1) The jet: many fast, small droplets, stretched along their flight.
        var jet = Layer("BloodJet", position, rot, cone, 22f, size, GetDropMaterial());
        var m = jet.main;
        m.duration = 0.25f;
        m.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 1.2f);
        m.startSpeed = new ParticleSystem.MinMaxCurve(5f * size, 13f * size);
        m.startSize = new ParticleSystem.MinMaxCurve(0.02f * drop, 0.06f * drop);
        m.gravityModifier = 1.2f;
        var r = jet.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.07f; r.lengthScale = 2f;
        Burst(jet, Mathf.RoundToInt(count * 1.5f));
        // 2) Heavy drops: fewer, fatter, slower; these are the ones that splatter where they land.
        var drops = Layer("BloodDrops", position, rot, cone, 35f, size, GetDropMaterial());
        m = drops.main;
        m.duration = 0.3f;
        m.startLifetime = new ParticleSystem.MinMaxCurve(1.5f, 3f);
        m.startSpeed = new ParticleSystem.MinMaxCurve(2.5f * size, 8f * size);
        m.startSize = new ParticleSystem.MinMaxCurve(0.04f * drop, 0.11f * drop);
        m.gravityModifier = 1.4f;
        r = drops.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.05f; r.lengthScale = 1.6f;
        var col = drops.collision;
        col.enabled = true; col.type = ParticleSystemCollisionType.World; col.mode = ParticleSystemCollisionMode.Collision3D;
        col.dampen = 1f; col.bounce = 0f; col.lifetimeLoss = 1f; col.quality = ParticleSystemCollisionQuality.Medium;
        col.collidesWith = ~(1 << 2); col.sendCollisionMessages = true; col.radiusScale = 0.5f;
        var catcher = drops.gameObject.AddComponent<DropCatcher>();
        catcher.size = size; catcher.titanBlood = titanBlood; catcher.budget = Mathf.Clamp(Mathf.RoundToInt(4 + size * 4), 4, 14);
        Burst(drops, Mathf.Max(6, count / 3));
        // 3) Mist: a soft red haze that hangs and spreads.
        var mist = Layer("BloodMist", position, rot, cone, 40f, size, GetMistMaterial());
        m = mist.main;
        m.duration = 0.2f;
        m.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 1.1f);
        m.startSpeed = new ParticleSystem.MinMaxCurve(1f * size, 3.5f * size);
        m.startSize = new ParticleSystem.MinMaxCurve(0.4f * size, 1.1f * size);
        m.gravityModifier = 0.08f;
        m.startColor = new ParticleSystem.MinMaxGradient(new Color(0.6f, 0.05f, 0.05f, 0.5f), new Color(0.4f, 0.02f, 0.03f, 0.35f));
        var sol = mist.sizeOverLifetime; sol.enabled = true; sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.6f));
        var colt = mist.colorOverLifetime; colt.enabled = true;
        var gr = new Gradient(); gr.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                                            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(0f, 1f) });
        colt.color = gr;
        var dmp = mist.limitVelocityOverLifetime; dmp.enabled = true; dmp.drag = 3f;
        Burst(mist, Mathf.Clamp(count / 6, 4, 24));

        // A splat straight under the wound too (sprays upward still drip down).
        Vector3 off = (cone ? direction.normalized : Random.insideUnitSphere) * Random.Range(0.5f, 2f) * size;
        if (GroundBelow(position + new Vector3(off.x, 0f, off.z), out RaycastHit hit))
            Splat(hit.point, hit.normal, Random.Range(0.6f, 1.2f) * size, titanBlood, Vector3.zero);
    }

    static ParticleSystem Layer(string name, Vector3 at, Quaternion rot, bool cone, float angle, float size, Material mat)
    {
        var go = new GameObject(name);
        go.transform.SetPositionAndRotation(at, rot);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var m = ps.main;
        m.loop = false; m.simulationSpace = ParticleSystemSimulationSpace.World; m.maxParticles = 500;
        m.stopAction = ParticleSystemStopAction.Destroy;
        m.startColor = new ParticleSystem.MinMaxGradient(new Color(0.85f, 0.75f, 0.75f), Color.white);
        var sh = ps.shape;
        if (cone) { sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = angle; sh.radius = 0.05f * size; }
        else { sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.15f * size; }
        var em = ps.emission; em.rateOverTime = 0f;
        var rend = go.GetComponent<ParticleSystemRenderer>();
        rend.sharedMaterial = mat;
        rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return ps;
    }

    static void Burst(ParticleSystem ps, int n)
    {
        var em = ps.emission;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)Mathf.Clamp(n, 1, 500)) });
        ps.Play();
    }

    /// <summary>Turns heavy drops hitting buildings and the street into splatter.</summary>
    class DropCatcher : MonoBehaviour
    {
        public float size = 1f; public bool titanBlood = true; public int budget = 8;
        ParticleSystem ps; readonly List<ParticleCollisionEvent> evs = new List<ParticleCollisionEvent>();
        void Awake() => ps = GetComponent<ParticleSystem>();
        void OnParticleCollision(GameObject other)
        {
            if (budget <= 0 || ps == null) return;
            var c = other.GetComponent<Collider>();
            if (c == null || c.attachedRigidbody != null || other.GetComponentInParent<TitanPart>() != null) return;   // not on titans or the player
            int n = ps.GetCollisionEvents(other, evs);
            for (int i = 0; i < n && budget > 0; i++)
            {
                budget--;
                Vector3 nrm = evs[i].normal, v = evs[i].velocity;
                Vector3 streak = Vector3.ProjectOnPlane(v, nrm);
                float grazing = streak.magnitude / Mathf.Max(0.1f, v.magnitude);
                Splat(evs[i].intersection, nrm, Random.Range(0.25f, 0.6f) * size * (1f + grazing * 0.4f), titanBlood, grazing > 0.45f ? streak : Vector3.zero);
            }
        }
    }

    static readonly RaycastHit[] groundHits = new RaycastHit[32];

    /// <summary>The first solid, static surface below a point: ignores titans, the player, limbs and anything moving.</summary>
    static bool GroundBelow(Vector3 from, out RaycastHit best)
    {
        best = default;
        int n = Physics.RaycastNonAlloc(from + Vector3.up * 2f, Vector3.down, groundHits, 300f, ~0, QueryTriggerInteraction.Ignore);
        float bestDist = float.MaxValue;
        for (int i = 0; i < n; i++)
        {
            Collider c = groundHits[i].collider;
            if (c.attachedRigidbody != null) continue;              // titans, the player, severed limbs
            if (c.GetComponentInParent<TitanPart>() != null) continue;
            if (Vector3.Dot(groundHits[i].normal, Vector3.up) < 0.6f) continue;   // only floors and flat roofs
            if (groundHits[i].distance < bestDist) { bestDist = groundHits[i].distance; best = groundHits[i]; }
        }
        return bestDist < float.MaxValue;
    }

    static void Splat(Vector3 at, Vector3 normal, float radius, bool titanBlood, Vector3 streak)
    {
        if (quad == null) { var q = GameObject.CreatePrimitive(PrimitiveType.Quad); quad = q.GetComponent<MeshFilter>().sharedMesh; Object.Destroy(q); }
        var s = new GameObject("BloodSplat");
        s.AddComponent<MeshFilter>().sharedMesh = quad;
        var mr = s.AddComponent<MeshRenderer>();
        bool streaked = streak.sqrMagnitude > 0.01f;
        var mats = GetSplatMaterials();
        mr.sharedMaterial = mats[(streaked ? 2 : 0) + Random.Range(0, 2)];
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        // Facing out of the surface, lifted a hair (each splat a different hair, so overlaps never flicker).
        Vector3 right = streaked ? streak.normalized : Vector3.ProjectOnPlane(Random.onUnitSphere, normal).normalized;
        if (right.sqrMagnitude < 0.01f) right = Vector3.Cross(normal, Vector3.forward).normalized;
        Vector3 fwd = -normal;
        s.transform.SetPositionAndRotation(at + normal * (0.015f + (SplatsMade % 16) * 0.0012f), Quaternion.LookRotation(fwd, Vector3.Cross(fwd, right)));
        float stretch = streaked ? Random.Range(1.3f, 1.8f) : Random.Range(0.9f, 1.15f);
        s.transform.localScale = new Vector3(radius * 2f * stretch, radius * 2f, 1f);
        SplatsMade++; if (Mathf.Abs(normal.y) < 0.5f) WallSplats++;
        // Titan blood evaporates; human blood stays.
        if (titanBlood) s.AddComponent<Evaporate>().lifetime = Random.Range(14f, 22f);
        splats.Enqueue(s);
        while (splats.Count > MaxSplats)
        {
            GameObject old = splats.Dequeue();
            if (old != null) Object.Destroy(old);
        }
    }

    /// <summary>A big pool of blood spreading on the ground under a point (bodies, severed limbs).</summary>
    public static void Pool(Vector3 above, float radius, bool titanBlood = true)
    {
        if (!GameSettings.BloodAndGore) return;
        if (GroundBelow(above, out RaycastHit hit)) Splat(hit.point, hit.normal, radius, titanBlood, Vector3.zero);
    }

    /// <summary>Drops a copy of a severed limb that falls, bleeds into a pool, then steams away.</summary>
    public static void DropLimb(Transform joint, float titanHeight)
    {
        // Realistic titans: the falling limb is the real arm or leg, baked out of the lifelike body.
        var flesh = TitanFlesh.BakeLimb(joint.GetComponentInParent<TitanBody>(), joint);
        if (flesh != null)
        {
            var fb = new Bounds(flesh.transform.position, Vector3.zero); bool first = true;
            foreach (var r in flesh.GetComponentsInChildren<Renderer>()) { if (first) { fb = r.bounds; first = false; } else fb.Encapsulate(r.bounds); }
            var bc = flesh.AddComponent<BoxCollider>();
            bc.center = flesh.transform.InverseTransformPoint(fb.center);
            bc.size = flesh.transform.InverseTransformVector(fb.size);
            bc.size = new Vector3(Mathf.Abs(bc.size.x), Mathf.Abs(bc.size.y), Mathf.Abs(bc.size.z)) * 0.8f;
            var rbf = flesh.AddComponent<Rigidbody>();
            rbf.mass = titanHeight * 30f;
            rbf.linearVelocity = Vector3.down * 2f + Random.insideUnitSphere * 2f;
            rbf.angularVelocity = Random.insideUnitSphere * 1.5f;
            rbf.interpolation = RigidbodyInterpolation.Interpolate;
            flesh.layer = 2;
            var pc = Object.FindFirstObjectByType<PlayerController>();
            if (pc != null) foreach (var c in pc.GetComponentsInChildren<Collider>()) Physics.IgnoreCollision(bc, c);
            flesh.AddComponent<SeveredLimb>().size = titanHeight / 9f;
            return;
        }
        var copy = Object.Instantiate(joint.gameObject, joint.position, joint.rotation);
        copy.name = "SeveredLimb";
        copy.transform.localScale = joint.lossyScale;
        foreach (TitanPart tp in copy.GetComponentsInChildren<TitanPart>(true)) Object.Destroy(tp);
        foreach (Collider c in copy.GetComponentsInChildren<Collider>(true)) Object.Destroy(c);
        foreach (Renderer r in copy.GetComponentsInChildren<Renderer>(true)) r.enabled = true;
        Bounds b = new Bounds(copy.transform.position, Vector3.zero);
        foreach (Renderer r in copy.GetComponentsInChildren<Renderer>(true)) b.Encapsulate(r.bounds);
        var box = copy.AddComponent<BoxCollider>();
        box.center = copy.transform.InverseTransformPoint(b.center);
        Vector3 ls = copy.transform.lossyScale;
        box.size = new Vector3(b.size.x / Mathf.Max(0.001f, ls.x), b.size.y / Mathf.Max(0.001f, ls.y), b.size.z / Mathf.Max(0.001f, ls.z));
        var rb = copy.AddComponent<Rigidbody>();
        rb.mass = titanHeight * 30f;
        rb.linearVelocity = Vector3.down * 2f + Random.insideUnitSphere * 2f;
        rb.angularVelocity = Random.insideUnitSphere * 2f;
        copy.AddComponent<SeveredLimb>().size = titanHeight / 9f;
    }

    /// <summary>Bleeds for a while after landing, leaves a pool, then evaporates into steam.</summary>
    class SeveredLimb : MonoBehaviour
    {
        public float size = 1f;
        float t, nextDrip;
        bool pooled;
        void Update()
        {
            t += Time.deltaTime;
            if (t < 4f && t >= nextDrip)
            {
                nextDrip = t + 0.25f;
                Spray(transform.position, Vector3.up + Random.insideUnitSphere * 0.5f, 0.6f * size, 20);
            }
            if (!pooled && t > 1.2f) { pooled = true; Pool(transform.position, 2.2f * size); }
            if (t > 14f)
            {
                if (Random.value < 0.2f) SteamFX.Burst(transform.position, 0.6f * size, 6);
                transform.localScale *= 1f - Time.deltaTime * 0.35f;
            }
            if (t > 20f) Destroy(gameObject);
        }
    }

    static Material Particle(string tex, string name)
    {
        Shader sh = Shader.Find("Sprites/Default");
        if (sh == null) sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        return new Material(sh) { name = name, mainTexture = Resources.Load<Texture2D>("FX/Textures/" + tex) };
    }
    static Material GetDropMaterial() => dropMaterial != null ? dropMaterial : (dropMaterial = Particle("BloodDrop", "BloodDrop"));
    static Material GetMistMaterial() => mistMaterial != null ? mistMaterial : (mistMaterial = Particle("BloodMist", "BloodMist"));

    /// <summary>Wet, glossy splatter: crisp alpha-cut edges, a normal map for the raised, beading blood.</summary>
    static Material[] GetSplatMaterials()
    {
        if (splatMaterials != null && splatMaterials[0] != null) return splatMaterials;
        Shader lit = Shader.Find("Universal Render Pipeline/Lit");
        splatMaterials = new Material[4];
        for (int i = 0; i < 4; i++)
        {
            var m = new Material(lit) { name = "BloodSplat" + i };
            m.SetTexture("_BaseMap", Resources.Load<Texture2D>("FX/Textures/BloodSplat" + i));
            m.SetColor("_BaseColor", Color.white);
            var n = Resources.Load<Texture2D>("FX/Textures/BloodSplat" + i + "_normal");
            if (n != null) { m.SetTexture("_BumpMap", n); m.SetFloat("_BumpScale", 1f); m.EnableKeyword("_NORMALMAP"); }
            m.SetFloat("_Smoothness", 0.88f);
            m.SetFloat("_Metallic", 0f);
            m.SetFloat("_AlphaClip", 1f); m.SetFloat("_Cutoff", 0.5f); m.EnableKeyword("_ALPHATEST_ON");
            m.SetFloat("_Cull", 0f);
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest + 10;
            splatMaterials[i] = m;
        }
        return splatMaterials;
    }

    /// <summary>Shrinks, steams and removes a titan-blood splat.</summary>
    class Evaporate : MonoBehaviour
    {
        public float lifetime = 15f;
        float t;
        Vector3 startScale;
        void Start() => startScale = transform.localScale;
        void Update()
        {
            t += Time.deltaTime;
            float fadeStart = lifetime - 3f;
            if (t > fadeStart)
            {
                float k = Mathf.Clamp01((t - fadeStart) / 3f);
                transform.localScale = Vector3.Lerp(startScale, new Vector3(0f, 0f, startScale.z), k);
                if (Random.value < 0.03f) SteamFX.Burst(transform.position, 0.4f, 4);
            }
            if (t >= lifetime) Destroy(gameObject);
        }
    }
}
