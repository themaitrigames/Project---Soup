using UnityEngine;

/// <summary>Shows the player which item they need next: a golden line around it, and an arrow over it that is also seen through walls.</summary>
public class ItemMark : MonoBehaviour
{
    const float Above = 0.1f; // Metres between the item and the arrow.

    [SerializeField] CanvasGroup arrow;

    Transform item;
    Vector3 top; // From the pivot of the item, or the place itself without an item.
    Camera view;
    bool shown;

    void Awake()
    {
        view = Camera.main;
        arrow.alpha = 0f;
    }

    public void On(Transform thing)
    {
        shown = true;
        if (item == thing) return;
        item = thing;
        top = Vector3.up * 0.06f;
        Bounds whole = default;
        foreach (MeshRenderer part in thing.GetComponentsInChildren<MeshRenderer>())
        {
            if (!part.enabled) continue;
            if (whole.size == Vector3.zero) whole = part.bounds;
            else whole.Encapsulate(part.bounds);
        }
        if (whole.size != Vector3.zero) top = new Vector3(whole.center.x, whole.max.y, whole.center.z) - thing.position;
    }

    /// <summary>For a place without an item, like the water of the river.</summary>
    public void At(Vector3 place)
    {
        shown = true;
        item = null;
        top = place;
    }

    public void Hide() => shown = false;

    void LateUpdate()
    {
        OutlineFeature.Marked = shown ? item : null;
        Vector3 point = (item != null ? item.position : Vector3.zero) + top + Vector3.up * Above;
        Vector3 screen = view.WorldToScreenPoint(point);
        bool inFront = screen.z > 0.1f;
        arrow.alpha = inFront ? Mathf.MoveTowards(arrow.alpha, shown ? 1f : 0f, Time.deltaTime * 5f) : 0f;
        if (!inFront) return;
        float size = Mathf.Lerp(1f, 0.55f, Mathf.InverseLerp(2f, 20f, screen.z)); // Smaller further away.
        float bounce = Mathf.Abs(Mathf.Sin(Time.time * 3.5f)) * 22f * size;
        arrow.transform.localScale = Vector3.one * size;
        arrow.transform.position = new Vector3(screen.x, screen.y + bounce * Screen.height / 1080f, 0f);
    }

    void OnDisable() => OutlineFeature.Marked = null;
}
