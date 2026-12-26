using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Places resupply stations on random flat rooftops after the city is built,
/// plus one on the ground near the start. Put it on the City object, next to GreyboxCity.
/// </summary>
[DefaultExecutionOrder(10)] // Start runs after GreyboxCity has built the city
public class ResupplySpawner : MonoBehaviour
{
    [Tooltip("How many stations in total (including the one at the start)")]
    public int count = 8;
    public int seed = 777;
    [Tooltip("Stations are placed within this distance of the city centre")]
    public float searchRadius = 150f;
    [Tooltip("Only roofs at least this high get a station")]
    public float minRoofHeight = 6f;
    [Tooltip("Ground station near the player's start point")]
    public Vector3 startStationPosition = new Vector3(0f, 0f, 30f);

    readonly List<GameObject> spawned = new List<GameObject>();

    void Start()
    {
        Spawn();
    }

    [ContextMenu("Respawn Stations")]
    public void Spawn()
    {
        foreach (GameObject g in spawned) if (g != null) Destroy(g);
        spawned.Clear();

        // The city was only just created this frame: make sure physics knows where everything is.
        Physics.SyncTransforms();

        PlaceAt(startStationPosition);

        var random = new System.Random(seed);
        int tries = 0;
        while (spawned.Count < count && tries < 500)
        {
            tries++;
            float angle = (float)random.NextDouble() * Mathf.PI * 2f;
            float radius = Mathf.Sqrt((float)random.NextDouble()) * searchRadius;
            var from = new Vector3(Mathf.Sin(angle) * radius, 300f, Mathf.Cos(angle) * radius);

            if (!Physics.Raycast(from, Vector3.down, out RaycastHit hit, 600f, Physics.AllLayers, QueryTriggerInteraction.Ignore)) continue;
            if (hit.point.y < minRoofHeight) continue;                    // must be a roof, not the street
            if (Vector3.Angle(hit.normal, Vector3.up) > 5f) continue;     // must be flat
            if (TooCloseToExisting(hit.point, 25f)) continue;             // spread them out
            PlaceAt(hit.point);
        }
    }

    bool TooCloseToExisting(Vector3 p, float minDistance)
    {
        foreach (GameObject g in spawned)
        {
            if (g != null && Vector3.Distance(g.transform.position, p) < minDistance) return true;
        }
        return false;
    }

    void PlaceAt(Vector3 position)
    {
        var go = new GameObject("ResupplyStation");
        go.transform.SetParent(transform, true);
        go.transform.position = position;
        go.AddComponent<ResupplyStation>();
        spawned.Add(go);
    }
}
