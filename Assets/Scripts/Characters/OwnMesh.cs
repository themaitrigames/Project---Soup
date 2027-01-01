using UnityEngine;

/// <summary>Frees a mesh that was made for one object when that object goes away.</summary>
public class OwnMesh : MonoBehaviour
{
    void OnDestroy() => Destroy(TryGetComponent(out SkinnedMeshRenderer skin) ? skin.sharedMesh : GetComponent<MeshFilter>().sharedMesh);
}
