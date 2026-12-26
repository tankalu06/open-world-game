using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Life on the Salt Coast: a pod of dolphins travelling across the bay and leaping in arcs, a whale that
/// breaches far out with a huge splash, silver fish flicking out of the shallows, and gulls wheeling over the
/// village and the cliffs. All procedural meshes, animated here; splashes use the steam/spray bursts.
/// </summary>
public class SeaLife : MonoBehaviour
{
    class Dolphin { public Transform t; public float phase, period, lateral, speedMul; }
    class Gull { public Transform t, wl, wr; public Vector3 centre; public float radius, height, speed, angle, flap; }

    readonly List<Dolphin> pod = new List<Dolphin>();
    readonly List<Gull> gulls = new List<Gull>();
    Transform whale; float whaleTimer = 12f, whaleT = -1f; Vector3 whaleAt; float whaleYaw;
    Vector3 podCentre, podDir; float podSpeed = 7f;
    readonly List<(Transform t, float t0, Vector3 from, Vector3 vel)> fish = new List<(Transform, float, Vector3, Vector3)>();
    float fishTimer = 2f;
    Material dolphinMat, whaleMat, gullMat, wingTipMat, fishMat;

    public static int Leaps, Breaches;   // for the test suite

    void Start()
    {
        Material Lit(Color c, float sm) { var m = new Material(Shader.Find("Universal Render Pipeline/Lit")); m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", sm); return m; }
        dolphinMat = Lit(new Color(0.36f, 0.4f, 0.45f), 0.72f);
        whaleMat = Lit(new Color(0.16f, 0.18f, 0.2f), 0.6f);
        gullMat = Lit(new Color(0.93f, 0.93f, 0.92f), 0.2f);
        wingTipMat = Lit(new Color(0.15f, 0.15f, 0.16f), 0.2f);
        fishMat = Lit(new Color(0.78f, 0.82f, 0.85f), 0.9f);

        podCentre = SaltCoast.Origin + new Vector3(SaltCoast.ShoreX(-200f) + 160f, 0f, -200f);
        podDir = Vector3.forward;
        var dMesh = Body(2.4f, 0.32f, true);
        for (int i = 0; i < 6; i++)
        {
            var go = new GameObject("Dolphin"); go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = dMesh; go.AddComponent<MeshRenderer>().sharedMaterial = dolphinMat;
            pod.Add(new Dolphin { t = go.transform, phase = Random.value * 5f, period = Random.Range(3.2f, 5f), lateral = (i - 2.5f) * 4f + Random.Range(-1.5f, 1.5f), speedMul = Random.Range(0.95f, 1.05f) });
        }
        var wMesh = Body(16f, 1.9f, false);
        var wgo = new GameObject("Whale"); wgo.transform.SetParent(transform, false);
        wgo.AddComponent<MeshFilter>().sharedMesh = wMesh; wgo.AddComponent<MeshRenderer>().sharedMaterial = whaleMat;
        whale = wgo.transform; whale.gameObject.SetActive(false);

        var gb = GullBody(); var gw = GullWing();
        for (int i = 0; i < 10; i++)
        {
            var go = new GameObject("Gull"); go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = gb; go.AddComponent<MeshRenderer>().sharedMaterial = gullMat;
            Transform Wing(float side)
            {
                var w = new GameObject("Wing"); w.transform.SetParent(go.transform, false); w.transform.localPosition = new Vector3(side * 0.06f, 0.04f, 0.02f);
                w.transform.localScale = new Vector3(side, 1f, 1f);
                w.AddComponent<MeshFilter>().sharedMesh = gw; w.AddComponent<MeshRenderer>().sharedMaterials = new[] { gullMat, wingTipMat };
                return w.transform;
            }
            bool overCliff = i >= 6;
            Vector3 c = overCliff ? SaltCoast.Lighthouse + new Vector3(10f, 0f, 0f) : SaltCoast.Dock + new Vector3(20f, 0f, 0f);
            gulls.Add(new Gull { t = go.transform, wl = Wing(-1f), wr = Wing(1f), centre = c, radius = Random.Range(14f, 40f), height = (overCliff ? 45f : 14f) + Random.Range(0f, 12f), speed = Random.Range(0.25f, 0.45f) * (Random.value < 0.5f ? 1f : -1f), angle = Random.value * 6.28f, flap = Random.value * 6f });
        }
    }

    /// <summary>A streamlined body of revolution (dolphin or whale) along +z, with a dorsal fin, flippers and flukes.</summary>
    static Mesh Body(float length, float radius, bool beak)
    {
        var v = new List<Vector3>(); var t = new List<int>();
        int seg = 18, sides = 12;
        for (int i = 0; i <= seg; i++)
        {
            float u = i / (float)seg;   // 0 tail .. 1 nose
            float r = radius * Mathf.Pow(Mathf.Sin(Mathf.Clamp01(u * 1.05f) * Mathf.PI), 0.7f) * (u < 0.2f ? Mathf.Lerp(0.25f, 1f, u / 0.2f) : 1f);
            if (beak && u > 0.9f) r *= Mathf.Lerp(1f, 0.35f, (u - 0.9f) / 0.1f);
            if (!beak && u > 0.75f) r *= 1.08f;   // a whale's big blunt head
            float z = (u - 0.5f) * length;
            for (int s = 0; s <= sides; s++)
            {
                float a = s / (float)sides * Mathf.PI * 2f;
                v.Add(new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r * 0.85f, z));
            }
        }
        for (int i = 0; i < seg; i++) for (int s = 0; s < sides; s++) { int a = i * (sides + 1) + s, b = a + sides + 1; t.AddRange(new[] { a, b, b + 1, a, b + 1, a + 1 }); }
        void Tri(Vector3 a, Vector3 b, Vector3 c) { int k = v.Count; v.Add(a); v.Add(b); v.Add(c); t.AddRange(new[] { k, k + 1, k + 2, k, k + 2, k + 1 }); }
        // dorsal fin (dolphins tall and curved back, whales a small hump)
        float fh = beak ? radius * 1.5f : radius * 0.4f;
        Tri(new Vector3(0f, radius * 0.75f, length * 0.05f), new Vector3(0f, radius * 0.75f, -length * 0.12f), new Vector3(0f, radius * 0.75f + fh, -length * 0.14f));
        // flippers
        for (int s = -1; s <= 1; s += 2)
            Tri(new Vector3(s * radius * 0.8f, -radius * 0.3f, length * 0.22f), new Vector3(s * radius * 0.8f, -radius * 0.3f, length * 0.12f), new Vector3(s * radius * (beak ? 2f : 2.6f), -radius * 0.7f, length * 0.06f));
        // flukes
        float tz = -length * 0.5f;
        for (int s = -1; s <= 1; s += 2)
            Tri(new Vector3(0f, 0f, tz + length * 0.04f), new Vector3(0f, 0f, tz - length * 0.02f), new Vector3(s * radius * 2.2f, 0f, tz - length * 0.07f));
        var m = new Mesh { name = beak ? "Dolphin" : "Whale" }; m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds();
        return m;
    }

    static Mesh GullBody()
    {
        var v = new List<Vector3>(); var t = new List<int>();
        int seg = 8, sides = 8;
        for (int i = 0; i <= seg; i++)
        {
            float u = i / (float)seg, r = 0.09f * Mathf.Sin(Mathf.Clamp(u, 0.05f, 0.95f) * Mathf.PI);
            for (int s = 0; s <= sides; s++) { float a = s / (float)sides * Mathf.PI * 2f; v.Add(new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, (u - 0.5f) * 0.45f)); }
        }
        for (int i = 0; i < seg; i++) for (int s = 0; s < sides; s++) { int a = i * (sides + 1) + s, b = a + sides + 1; t.AddRange(new[] { a, b, b + 1, a, b + 1, a + 1 }); }
        var m = new Mesh { name = "Gull" }; m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds();
        return m;
    }

    /// <summary>One gull wing (to the right; mirrored for the left): white inner part, black tip as a second submesh.</summary>
    static Mesh GullWing()
    {
        var v = new List<Vector3> { new Vector3(0f, 0f, 0.1f), new Vector3(0f, 0f, -0.08f), new Vector3(0.38f, 0.02f, 0.06f), new Vector3(0.38f, 0.02f, -0.1f), new Vector3(0.62f, 0f, -0.14f) };
        var m = new Mesh { name = "GullWing" }; m.SetVertices(v);
        m.subMeshCount = 2;
        m.SetTriangles(new[] { 0, 2, 1, 1, 2, 3, 0, 1, 2, 1, 3, 2 }, 0);
        m.SetTriangles(new[] { 2, 4, 3, 2, 3, 4 }, 1);
        m.RecalculateNormals(); m.RecalculateBounds();
        return m;
    }

    static void Splash(Vector3 p, float size, int count) => SteamFX.Burst(new Vector3(p.x, SaltCoast.SeaLevel + 0.1f, p.z), size, count, new Color(0.93f, 0.96f, 0.97f, 0.9f));

    void Update()
    {
        float dt = Time.deltaTime, time = Time.time;

        // The pod travels up and down the bay, turning at the ends.
        podCentre += podDir * podSpeed * dt;
        float lz = podCentre.z - SaltCoast.Origin.z;
        if (lz > 520f && podDir.z > 0f || lz < -560f && podDir.z < 0f) podDir = -podDir;
        float shoreOff = SaltCoast.ShoreX(lz) + 150f + 30f * Mathf.Sin(time * 0.05f);
        podCentre.x = Mathf.Lerp(podCentre.x, SaltCoast.Origin.x + shoreOff, dt * 0.2f);
        Vector3 side = Vector3.Cross(Vector3.up, podDir);
        foreach (var d in pod)
        {
            float cyc = (time * d.speedMul + d.phase) % d.period, leapLen = 1.1f;
            Vector3 basePos = podCentre + side * d.lateral + podDir * (d.lateral * 0.6f) + podDir * 3f * Mathf.Sin(time * 0.3f + d.phase);
            float y; float pitch;
            if (cyc < leapLen)
            {
                float u = cyc / leapLen;   // a leap: out of the water in a smooth arc
                y = -0.6f + 3.2f * 4f * u * (1f - u);
                pitch = Mathf.Lerp(-38f, 42f, u);
                if (u < dt / leapLen * 1.5f) { Splash(basePos, 0.45f, 10); Leaps++; }
                if (u > 1f - dt / leapLen * 1.5f) Splash(basePos + podDir * 3f, 0.55f, 12);
            }
            else
            {
                float u = (cyc - leapLen) / (d.period - leapLen);   // swimming just under, the fin breaking the surface now and then
                y = -0.85f + 0.55f * Mathf.Sin(u * Mathf.PI * 2f + 1f) * 0.5f;
                pitch = Mathf.Sin(u * Mathf.PI * 2f) * 8f;
            }
            d.t.position = new Vector3(basePos.x, SaltCoast.SeaLevel + y, basePos.z);
            d.t.rotation = Quaternion.LookRotation(podDir) * Quaternion.Euler(-pitch, 0f, Mathf.Sin(time * 2f + d.phase) * 6f);
        }

        // The whale: every so often it surfaces far out, rises nose-first and crashes down on its side.
        if (whaleT < 0f)
        {
            whaleTimer -= dt;
            if (whaleTimer <= 0f)
            {
                float z = Random.Range(-400f, 400f);
                whaleAt = SaltCoast.Origin + new Vector3(SaltCoast.ShoreX(z) + Random.Range(380f, 560f), 0f, z);
                whaleYaw = Random.Range(0f, 360f); whaleT = 0f; whale.gameObject.SetActive(true); Breaches++;
            }
        }
        else
        {
            whaleT += dt;
            const float dur = 6.5f;
            float u = whaleT / dur;
            Quaternion yaw = Quaternion.Euler(0f, whaleYaw, 0f);
            float rise = u < 0.4f ? Mathf.SmoothStep(0f, 1f, u / 0.4f) : u < 0.62f ? 1f : Mathf.SmoothStep(1f, 0f, (u - 0.62f) / 0.25f);
            float tilt = u < 0.45f ? Mathf.Lerp(70f, 60f, u / 0.45f) : Mathf.Lerp(60f, -5f, Mathf.Clamp01((u - 0.45f) / 0.25f));
            float roll = u < 0.45f ? 0f : Mathf.Lerp(0f, 80f, Mathf.Clamp01((u - 0.45f) / 0.25f));
            whale.position = whaleAt + Vector3.up * (SaltCoast.SeaLevel - 9f + 13f * rise) + yaw * Vector3.forward * (u * 10f);
            whale.rotation = yaw * Quaternion.Euler(-tilt, 0f, roll);
            if (Mathf.Abs(whaleT - dt) < dt) Splash(whaleAt, 4f, 40);
            if (u > 0.68f && u - dt / dur <= 0.68f) { Splash(whaleAt + yaw * Vector3.forward * 8f, 9f, 120); CameraShake.Add(0.02f); }
            if (u >= 1f) { whaleT = -1f; whale.gameObject.SetActive(false); whaleTimer = Random.Range(25f, 45f); }
        }

        // Fish flicking out of the shallows.
        fishTimer -= dt;
        if (fishTimer <= 0f)
        {
            fishTimer = Random.Range(0.6f, 2.2f);
            var cam = Camera.main;
            if (cam != null)
            {
                float z = cam.transform.position.z - SaltCoast.Origin.z + Random.Range(-60f, 60f);
                Vector3 from = SaltCoast.Origin + new Vector3(SaltCoast.ShoreX(z) + Random.Range(15f, 80f), SaltCoast.SeaLevel, z);
                var go = GameObject.CreatePrimitive(PrimitiveType.Capsule); Destroy(go.GetComponent<Collider>());
                go.transform.localScale = new Vector3(0.08f, 0.16f, 0.05f); go.GetComponent<Renderer>().sharedMaterial = fishMat;
                Vector3 vel = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward * Random.Range(1.2f, 2.2f) + Vector3.up * Random.Range(3f, 4.5f);
                fish.Add((go.transform, time, from, vel));
                Splash(from, 0.3f, 6);
            }
        }
        for (int i = fish.Count - 1; i >= 0; i--)
        {
            var f = fish[i]; float tt = time - f.t0;
            Vector3 p = f.from + f.vel * tt + 0.5f * Physics.gravity * tt * tt;
            if (f.t == null) { fish.RemoveAt(i); continue; }
            f.t.position = p;
            Vector3 vNow = f.vel + Physics.gravity * tt;
            f.t.rotation = Quaternion.LookRotation(vNow) * Quaternion.Euler(90f, 0f, 0f);
            if (p.y < SaltCoast.SeaLevel && tt > 0.2f) { Splash(p, 0.3f, 6); Destroy(f.t.gameObject); fish.RemoveAt(i); }
        }

        // Gulls circling, flapping, then gliding.
        foreach (var g in gulls)
        {
            g.angle += g.speed * dt;
            Vector3 p = g.centre + new Vector3(Mathf.Cos(g.angle) * g.radius, g.height + Mathf.Sin(time * 0.4f + g.flap) * 3f, Mathf.Sin(g.angle) * g.radius);
            Vector3 tangent = new Vector3(-Mathf.Sin(g.angle), 0f, Mathf.Cos(g.angle)) * Mathf.Sign(g.speed);
            g.t.position = p;
            g.t.rotation = Quaternion.LookRotation(tangent) * Quaternion.Euler(0f, 0f, -Mathf.Sign(g.speed) * 18f);
            float glide = Mathf.Sin(time * 0.35f + g.flap) > 0.2f ? 1f : 0f;
            float flap = glide > 0f ? 8f : Mathf.Sin(time * 9f + g.flap) * 35f;
            g.wl.localRotation = Quaternion.Euler(0f, 0f, -flap);
            g.wr.localRotation = Quaternion.Euler(0f, 0f, flap);
        }
    }
}
