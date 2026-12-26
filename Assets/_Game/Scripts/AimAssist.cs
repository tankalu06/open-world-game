using UnityEngine;

/// <summary>
/// Picks the best anchor point near the crosshair, so you don't need pixel-perfect aim.
///  - Casts a small pattern of rays around the aim point (a circle of radius assistRadius).
///  - Ignores floors and the ground (nothing useful to swing from).
///  - Prefers points close to the crosshair and points higher up.
///  - Edge snap: if you aim at a wall a few metres below a roof edge, the anchor jumps up to just under the edge.
/// Used by GrappleHook (to fire) and AimReticle (to show where each hook will land).
/// </summary>
public static class AimAssist
{
    public struct Result
    {
        public Vector3 point;
        public Collider collider;
        public float distance;
    }

    static readonly RaycastHit[] hitBuffer = new RaycastHit[16];
    static readonly Vector2[] pattern = BuildPattern();

    // Centre point plus three rings of eight directions = 25 sample rays (unit circle).
    static Vector2[] BuildPattern()
    {
        var points = new Vector2[25];
        points[0] = Vector2.zero;
        int i = 1;
        float[] rings = { 0.33f, 0.66f, 1f };
        foreach (float r in rings)
        {
            for (int k = 0; k < 8; k++)
            {
                float a = k * Mathf.PI / 4f + r; // small twist per ring so rays don't line up
                points[i++] = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
            }
        }
        return points;
    }

    /// <param name="from">Where the rope starts (the player's hip)</param>
    /// <param name="biasX">Sideways nudge of the aim point in screen widths (left hook aims a bit left, right hook a bit right)</param>
    public static bool FindAnchor(Camera cam, Rigidbody ignore, Vector3 from, GrappleSettings s, float biasX, out Result result)
    {
        result = default;
        if (cam == null || s == null) return false;

        int samples = s.aimAssist ? pattern.Length : 1;
        float bestScore = float.MaxValue;
        bool found = false;

        for (int i = 0; i < samples; i++)
        {
            // Circle in screen space: divide x by aspect ratio so it isn't stretched sideways.
            Vector2 offset = pattern[i] * s.assistRadius;
            offset.x /= Mathf.Max(0.1f, cam.aspect);
            var viewport = new Vector3(0.5f + biasX + offset.x, 0.5f + offset.y, 0f);

            if (!RaycastFirst(cam, cam.ViewportPointToRay(viewport), ignore, from, s.maxRange, out RaycastHit hit)) continue;
            if (!Usable(hit, from)) continue;

            Vector3 point = s.edgeSnap ? SnapToEdge(hit, s.edgeSnapDistance) : hit.point;
            float distance = Vector3.Distance(from, point);
            if (distance > s.maxRange) continue;

            // Lower score is better.
            float offCentre = pattern[i].magnitude;                         // 0 at crosshair, 1 at edge of circle
            float heightGain = Mathf.Clamp((point.y - from.y) / 20f, -1f, 1f); // +1 = 20 m or more above you
            float score = offCentre * s.centreWeight - heightGain * s.heightWeight;

            if (score < bestScore)
            {
                bestScore = score;
                result.point = point;
                result.collider = hit.collider;
                result.distance = distance;
                found = true;
            }
        }
        return found;
    }

    static bool RaycastFirst(Camera cam, Ray ray, Rigidbody ignore, Vector3 from, float range, out RaycastHit best)
    {
        best = default;
        float extra = Vector3.Distance(cam.transform.position, from);
        int count = Physics.RaycastNonAlloc(ray, hitBuffer, range + extra, ~(1 << 2), QueryTriggerInteraction.Ignore);
        bool found = false;
        float bestDistance = float.MaxValue, blockedAt = float.MaxValue;
        for (int i = 0; i < count; i++)
        {
            RaycastHit h = hitBuffer[i];
            if (ignore != null && h.collider.attachedRigidbody == ignore) continue;
            // Things between the camera and you (behind your back) never block a hook, and nor does the
            // floor or ledge you're standing on when you aim down past its edge: look on past them.
            if (h.distance < extra * 0.9f) continue;
            if (!Usable(h, from))
            {
                // The ledge right under you doesn't block; any other floor or roof in the way does.
                if (Vector3.Distance(h.point, from) > 6f) blockedAt = Mathf.Min(blockedAt, h.distance);
                continue;
            }
            if (h.distance < bestDistance)
            {
                bestDistance = h.distance;
                best = h;
                found = true;
            }
        }
        return found && bestDistance < blockedAt;
    }

    /// <summary>An upward-facing surface that isn't above your head (floor, street, a lower roof) is no use to swing from.</summary>
    static bool Usable(RaycastHit h, Vector3 from)
    {
        // A titan is always fair game, even its shoulders seen from above (hook its back and dive in).
        if (h.collider.GetComponent<TitanPart>() != null) return true;
        if (h.normal.y > 0.7f && h.point.y < from.y + 2f) return false;
        return true;
    }

    /// <summary>On a wall, jump the anchor up to just below the top edge if that edge is close above.</summary>
    static Vector3 SnapToEdge(RaycastHit h, float maxSnap)
    {
        if (Mathf.Abs(h.normal.y) > 0.3f) return h.point;      // only walls, not roofs or ceilings
        if (h.collider.attachedRigidbody != null) return h.point; // don't snap on moving things
        float top = h.collider.bounds.max.y;
        float gap = top - h.point.y;
        if (gap > 0f && gap <= maxSnap) return new Vector3(h.point.x, top - 0.3f, h.point.z);
        return h.point;
    }
}
