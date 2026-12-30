using UnityEngine;

/// <summary>Blows the clouds across the valley. One that has left the sky comes back on the other side.</summary>
public class Clouds : MonoBehaviour
{
    [Tooltip("Metres per second, east and north.")]
    [SerializeField] Vector2 wind = new(3.2f, 1.1f);
    [Tooltip("Clouds live within this distance east, west, north and south. They must be faded out by then.")]
    [SerializeField] float limit = 1500f;

    void Update()
    {
        foreach (Transform cloud in transform)
        {
            Vector3 p = cloud.localPosition;
            p.x = Mathf.Repeat(p.x + wind.x * Time.deltaTime + limit, limit * 2f) - limit;
            p.z = Mathf.Repeat(p.z + wind.y * Time.deltaTime + limit, limit * 2f) - limit;
            cloud.localPosition = p;
        }
    }
}
