using UnityEngine;

/// <summary>
/// A gas refill point: stand inside it and your gas refills fast.
/// It's an invisible trigger box with a crate and a tall orange flag so you can spot it from far away.
/// You don't place these by hand: ResupplySpawner puts them on rooftops.
/// </summary>
[RequireComponent(typeof(BoxCollider))]
public class ResupplyStation : MonoBehaviour
{
    public Color colour = new Color(1f, 0.55f, 0.1f);

    void Awake()
    {
        var box = GetComponent<BoxCollider>();
        box.isTrigger = true;
        box.size = new Vector3(4f, 3f, 4f);
        box.center = new Vector3(0f, 1.5f, 0f);
        BuildVisual();
    }

    void BuildVisual()
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        var mat = new Material(shader) { name = "Resupply" };
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", colour);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", colour);

        MakePart(PrimitiveType.Cube, new Vector3(0f, 0.6f, 0f), new Vector3(1.6f, 1.2f, 1.2f), mat);   // crate
        MakePart(PrimitiveType.Cube, new Vector3(1.2f, 3f, 0f), new Vector3(0.12f, 6f, 0.12f), mat);   // pole
        MakePart(PrimitiveType.Cube, new Vector3(1.8f, 5.4f, 0f), new Vector3(1.2f, 0.8f, 0.05f), mat); // flag
    }

    void MakePart(PrimitiveType type, Vector3 localPos, Vector3 scale, Material mat)
    {
        GameObject part = GameObject.CreatePrimitive(type);
        Destroy(part.GetComponent<Collider>()); // decoration only; the trigger box does the work
        part.transform.SetParent(transform, false);
        part.transform.localPosition = localPos;
        part.transform.localScale = scale;
        part.GetComponent<MeshRenderer>().sharedMaterial = mat;
    }

    void OnTriggerEnter(Collider other)
    {
        GasTank gas = other.attachedRigidbody != null ? other.attachedRigidbody.GetComponent<GasTank>() : null;
        if (gas != null) gas.EnterResupply();
    }

    void OnTriggerExit(Collider other)
    {
        GasTank gas = other.attachedRigidbody != null ? other.attachedRigidbody.GetComponent<GasTank>() : null;
        if (gas != null) gas.ExitResupply();
    }
}
