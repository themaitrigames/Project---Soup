using System.Collections;
using UnityEngine;

/// <summary>A plant with vegetables to pick. It draws them until they are picked.</summary>
public abstract class Plant : MonoBehaviour
{
    Spring lean; // Degrees.
    Quaternion upright;
    bool shaking;

    /// <summary>Returns a separate mesh of one of its vegetables, around the vegetable's own middle. Part 0 is loose, like leaves. Part 1 is solid.</summary>
    internal abstract Mesh Copy(int index, out Material[] materials);

    /// <summary>From here on the plant is drawn without this vegetable.</summary>
    internal abstract void Remove(int index);

    /// <summary>Pulls the plant over a little, after which it swings back.</summary>
    public void Shake(Vector3 way)
    {
        way = transform.InverseTransformDirection(way);
        lean.velocity += Vector3.Cross(Vector3.up, new Vector3(way.x, 0f, way.z).normalized) * 130f;
        if (!shaking) StartCoroutine(Swing());
    }

    IEnumerator Swing()
    {
        shaking = true;
        upright = transform.localRotation;
        for (float still = 0f; still < 0.2f; still += Time.deltaTime)
        {
            lean.Follow(Vector3.zero, 210f, 5.5f, Time.deltaTime);
            if (lean.velocity.magnitude > 1.5f) still = 0f;
            transform.localRotation = upright * Quaternion.AngleAxis(lean.value.magnitude, lean.value);
            yield return null;
        }
        transform.localRotation = upright;
        lean = default;
        shaking = false;
    }
}
