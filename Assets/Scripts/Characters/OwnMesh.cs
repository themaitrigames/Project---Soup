using UnityEngine;

/// <summary>Frees a mesh that was made for one character when that character goes away.</summary>
public class OwnMesh : MonoBehaviour
{
    void OnDestroy() => Destroy(GetComponent<SkinnedMeshRenderer>().sharedMesh);
}
