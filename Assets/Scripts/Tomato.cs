using UnityEngine;

/// <summary>
/// A tomato on a TomatoPlant. While it hangs there this is only a collider, and the plant draws it.
/// Picking turns it into an object of its own.
/// </summary>
public class Tomato : MonoBehaviour
{
    TomatoPlant plant;
    int index;
    Mesh mesh;

    /// <summary>0 is green, 1 is fully red.</summary>
    public float Ripeness { get; private set; }

    public bool IsPicked { get; private set; }

    internal void Setup(TomatoPlant owner, int indexOnPlant, float ripeness)
    {
        plant = owner;
        index = indexOnPlant;
        Ripeness = ripeness;
    }

    /// <summary>Takes the tomato off its plant. It stays where it is until you move, drop or destroy it.</summary>
    public void Pick()
    {
        if (IsPicked) return;
        IsPicked = true;
        mesh = plant.TakeTomato(index, out Material[] materials);
        gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
        gameObject.AddComponent<MeshRenderer>().sharedMaterials = materials;
        transform.SetParent(null, true);
        plant = null;
    }

    void OnDestroy()
    {
        if (mesh != null) Destroy(mesh);
    }
}
