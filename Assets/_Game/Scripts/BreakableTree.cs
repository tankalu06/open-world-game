using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A tree that breaks apart when a titan walks through it or falls on it, piece by piece like the houses:
/// the trunk snaps low and leaves a jagged stump, the rest topples away from the hit with real physics, the top
/// of the crown and a couple of branches tear off on their own, splinters fly and leaves/needles burst out.
/// Everything settles, then freezes as scenery (no colliders left to snag the gear). Crushable.Crush() calls Break().
/// </summary>
public class BreakableTree : MonoBehaviour
{
    public bool Broken { get; private set; }
    public static int BrokenCount { get; private set; }
    public Color leafColour = new Color(0.25f, 0.35f, 0.18f);
    static Collider[] playerColliders;

    public void Break(Vector3 from)
    {
        if (Broken) return;
        Broken = true; BrokenCount++;
        StartCoroutine(BreakRoutine(from));
    }

    System.Collections.IEnumerator BreakRoutine(Vector3 from)
    {
        var rends = GetComponentsInChildren<MeshRenderer>();
        if (rends.Length == 0) yield break;
        Bounds b = rends[0].bounds; foreach (var r in rends) b.Encapsulate(r.bounds);
        float h = b.size.y;
        Vector3 away = b.center - from; away.y = 0f;
        away = away.sqrMagnitude > 0.01f ? away.normalized : Random.insideUnitCircle.normalized.X0Y();
        Vector3 basePt = new Vector3(b.center.x, b.min.y, b.center.z);
        if (playerColliders == null || playerColliders.Length == 0 || playerColliders[0] == null)
        {
            var pc = FindFirstObjectByType<PlayerController>();
            playerColliders = pc != null ? pc.GetComponentsInChildren<Collider>() : new Collider[0];
        }

        Transform trunk = null; var crowns = new List<Transform>();
        foreach (Transform c in transform) { if (c.name == "Trunk") trunk = c; else if (c.GetComponent<MeshRenderer>() != null) crowns.Add(c); }
        Material bark = trunk != null ? trunk.GetComponent<MeshRenderer>().sharedMaterial : null;

        // The stump: the bottom of the trunk stays standing, broken off at an angle.
        float stumpH = Mathf.Clamp(h * 0.1f, 0.6f, 1.6f);
        if (trunk != null)
        {
            Vector3 ts = trunk.lossyScale;
            var stump = GameObject.CreatePrimitive(PrimitiveType.Cube);
            stump.name = "Stump";
            stump.transform.SetParent(transform, true);
            stump.transform.SetPositionAndRotation(basePt + Vector3.up * stumpH * 0.5f, trunk.rotation);
            stump.transform.localScale = new Vector3(ts.x, stumpH, ts.z);
            stump.GetComponent<MeshRenderer>().sharedMaterial = bark;
            for (int k = 0; k < 3; k++)   // jagged, splintered top
            {
                var sp = GameObject.CreatePrimitive(PrimitiveType.Cube);
                sp.name = "Splinter"; Destroy(sp.GetComponent<Collider>());
                sp.transform.SetParent(stump.transform, false);
                sp.transform.localPosition = new Vector3(Random.Range(-0.3f, 0.3f), 0.5f + Random.Range(0.05f, 0.35f), Random.Range(-0.3f, 0.3f));
                sp.transform.localRotation = Quaternion.Euler(Random.Range(-20f, 20f), Random.Range(0f, 90f), Random.Range(-20f, 20f));
                sp.transform.localScale = new Vector3(Random.Range(0.15f, 0.35f), Random.Range(0.3f, 0.8f), Random.Range(0.15f, 0.35f));
                sp.GetComponent<MeshRenderer>().sharedMaterial = bark;
            }
        }

        // The falling part: trunk above the break plus the crown, pivoting over at the stump.
        var fall = new GameObject("FallingTree");
        fall.layer = 2;
        fall.transform.position = basePt + Vector3.up * stumpH;
        var pieces = new List<Rigidbody>();
        Transform top = null;
        if (crowns.Count > 1) { top = crowns[crowns.Count - 1]; foreach (var c in crowns) if (c.position.y > top.position.y) top = c; }
        if (trunk != null)
        {
            Vector3 p = trunk.position; Vector3 s = trunk.lossyScale;
            float upper = s.y - stumpH;
            trunk.SetParent(fall.transform, true);
            trunk.position = new Vector3(p.x, basePt.y + stumpH + upper * 0.5f, p.z);
            trunk.localScale = new Vector3(trunk.localScale.x, upper / Mathf.Max(0.001f, fall.transform.lossyScale.y), trunk.localScale.z);
        }
        foreach (var c in crowns) if (c != top) c.SetParent(fall.transform, true);
        pieces.Add(Body(fall, h * 60f, Vector3.Cross(Vector3.up, away) * Random.Range(0.6f, 1.1f), away * Random.Range(0.5f, 2f)));
        // The top of the crown tears off on its own and tumbles further.
        if (top != null)
        {
            top.SetParent(null, true);
            top.gameObject.layer = 2;
            pieces.Add(Body(top.gameObject, h * 12f, Random.insideUnitSphere * 2f, away * Random.Range(3f, 6f) + Vector3.up * Random.Range(1f, 3f)));
        }
        // Branches and splinters flying off.
        int bits = Mathf.Clamp(Mathf.RoundToInt(h * 0.5f), 4, 9);
        for (int i = 0; i < bits; i++)
        {
            bool branch = i < bits / 2;
            var d = GameObject.CreatePrimitive(PrimitiveType.Cube);
            d.name = branch ? "Branch" : "Splinter"; d.layer = 2;
            d.transform.SetPositionAndRotation(new Vector3(b.center.x, Mathf.Lerp(b.min.y + stumpH, b.max.y, Random.value), b.center.z) + Random.insideUnitSphere * 0.6f, Random.rotation);
            d.transform.localScale = branch ? new Vector3(0.12f, 0.12f, Random.Range(1f, 2.4f)) : new Vector3(0.08f, 0.08f, Random.Range(0.3f, 0.7f));
            d.GetComponent<MeshRenderer>().sharedMaterial = bark;
            pieces.Add(Body(d, branch ? 20f : 4f, Random.insideUnitSphere * 6f, away * Random.Range(2f, 6f) + Random.insideUnitSphere * 3f + Vector3.up * 2f));
            if (i % 3 == 2) yield return null;
        }
        // Leaves / needles bursting out, and the crack.
        for (int k = 0; k < 4; k++)
            SteamFX.Burst(new Vector3(b.center.x, Mathf.Lerp(b.center.y, b.max.y, Random.value), b.center.z) + Random.insideUnitSphere * h * 0.15f, h * 0.18f, 10, new Color(leafColour.r, leafColour.g, leafColour.b, 0.85f));
        SteamFX.Burst(basePt + Vector3.up * stumpH, 0.8f, 12, new Color(0.55f, 0.42f, 0.28f, 0.8f));   // sawdust
        SoundFX.Play(SoundFX.Clip.Crunch, basePt + Vector3.up * 2f, 1f, Random.Range(0.55f, 0.7f));

        // Let it fall and settle, then freeze it as scenery; nothing freezes until it's lying on something.
        float t = 0f; bool thudded = false;
        while (t < 20f)
        {
            t += Time.deltaTime;
            if (!thudded && t > 1.2f) { thudded = true; SoundFX.Play(SoundFX.Clip.Thud, fall.transform.position + away * h * 0.5f, 0.9f, 0.7f); SteamFX.Burst(fall.transform.position + away * h * 0.5f, h * 0.2f, 10, new Color(0.6f, 0.55f, 0.45f, 0.7f)); }
            bool still = t > 2f;
            foreach (var rb in pieces)
            {
                if (rb == null) continue;
                if (rb.linearVelocity.sqrMagnitude > 196f) rb.linearVelocity = rb.linearVelocity.normalized * 14f;
                // once it has landed, bark and twigs drag on the ground: a log doesn't roll along the street for ever
                if (t > 2.5f) { rb.angularDamping = 3f; rb.linearDamping = 1.2f; }
                bool slow = rb.linearVelocity.sqrMagnitude < 0.05f;
                // a log that's barely moving after a few seconds is propped on something (a shack, a fence, another log)
                if (!slow || (!Crushable.Resting(rb) && !(t > 5f && rb.linearVelocity.sqrMagnitude < 0.25f && rb.position.y > -1f))) still = false;
            }
            if (still) break;
            yield return null;
        }
        foreach (var rb in pieces)
        {
            if (rb == null) continue;
            var go = rb.gameObject;
            bool lost = rb.position.y < b.min.y - 3f || (!Crushable.Resting(rb) && rb.linearVelocity.sqrMagnitude > 0.25f);
            Destroy(rb);
            foreach (var c in go.GetComponentsInChildren<Collider>()) Destroy(c);
            if (lost) Destroy(go);
        }
    }

    static Rigidbody Body(GameObject go, float mass, Vector3 spin, Vector3 vel)
    {
        foreach (var mc in go.GetComponentsInChildren<MeshCollider>()) mc.convex = true;
        foreach (var c in go.GetComponentsInChildren<Collider>())
            foreach (var pc in playerColliders) if (pc != null) Physics.IgnoreCollision(c, pc);
        var rb = go.AddComponent<Rigidbody>();
        rb.mass = mass;
        rb.angularVelocity = spin;
        rb.linearVelocity = vel;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        return rb;
    }
}

static class VecExt { public static Vector3 X0Y(this Vector2 v) => new Vector3(v.x, 0f, v.y); }
