using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>A bucket to carry around and put down. Vegetables go in and come out one by one.</summary>
public class Bucket : MonoBehaviour, IUsable, IThrowable
{
    /// <summary>Its shape: the radius of the bottom and of the rim, and how high the rim is.</summary>
    public const float Bottom = 0.13f, Top = 0.195f, Rim = 0.2f;

    const float Opening = 0.135f;

    [SerializeField] int size = 12;

    readonly List<Vegetable> items = new List<Vegetable>();
    Collider body;
    Vector3 home;
    Quaternion homeTurn;

    void Awake()
    {
        body = GetComponent<Collider>();
        home = transform.position;
        homeTurn = transform.rotation;
    }

    public virtual string Hint(FirstPersonHands hands, out bool possible)
    {
        possible = hands.IsEmpty;
        if (possible) return Aimed(hands) != null ? "Take one" : "Pick up the bucket";
        if (hands.Item == null) return "Your hands are full";
        possible = items.Count < size;
        return possible ? "Put it in the bucket" : "The bucket is full";
    }

    public virtual void Use(FirstPersonHands hands)
    {
        if (hands.Item != null) hands.ReachFor(transform.position + transform.up * 0.26f, () => Add(hands.GiveItem()));
        else if (Aimed(hands) is Vegetable vegetable) hands.ReachFor(vegetable.transform.position, () => Remove(hands, vegetable));
        else hands.ReachFor(transform.position + transform.up * 0.15f, () => hands.TakeBucket(this), "L");
    }

    void Add(Vegetable item)
    {
        items.Add(item);
        item.transform.SetParent(transform, true);
        Wobble.Squash(transform, 0.07f);
    }

    void Remove(FirstPersonHands hands, Vegetable item)
    {
        items.Remove(item);
        Wobble.Squash(transform, -0.05f);
        item.transform.SetParent(null, true);
        hands.TakeItem(item);
    }

    /// <summary>The vegetable closest to where the player looks through the opening, if any. Looking at the rim or the side is for the bucket itself.</summary>
    public Vegetable Aimed(FirstPersonHands hands)
    {
        var ray = new Ray(transform.InverseTransformPoint(hands.transform.position), transform.InverseTransformDirection(hands.transform.forward));
        if (!new Plane(Vector3.up, Vector3.up * Rim).Raycast(ray, out float distance)) return null;
        Vector3 entry = ray.GetPoint(distance);
        if (new Vector2(entry.x, entry.z).magnitude > Opening) return null;

        Vegetable best = null;
        float nearest = float.MaxValue;
        foreach (Vegetable item in items)
        {
            float away = Vector3.Cross(ray.direction, item.transform.localPosition - ray.origin).magnitude - item.transform.localPosition.y * 0.2f; // Rather one on top.
            if (away >= nearest) continue;
            nearest = away;
            best = item;
        }
        return best;
    }

    /// <summary>The player has it in hand now, so it is not in the way of anything.</summary>
    public void Lift()
    {
        StopAllCoroutines();
        body.enabled = false;
    }

    public void PutDown(Vector3 position, Quaternion rotation) => StartCoroutine(Lower(position, rotation));

    public virtual void Loosen()
    {
        StopAllCoroutines();
        body.enabled = true;
    }

    // Nothing falls out, so it does not stay on its side.
    public void Land() => StartCoroutine(Lower(transform.position - Vector3.up * (transform.position.y - body.bounds.min.y), Quaternion.Euler(0f, transform.eulerAngles.y, 0f)));

    public void Lost() => transform.SetPositionAndRotation(home, homeTurn);

    IEnumerator Lower(Vector3 position, Quaternion rotation)
    {
        Vector3 from = transform.position;
        Quaternion turn = transform.rotation;
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.18f)
        {
            transform.SetPositionAndRotation(Vector3.Lerp(from, position, t * t), Quaternion.Slerp(turn, rotation, t));
            yield return null;
        }
        transform.SetPositionAndRotation(position, rotation);
        Wobble.Squash(transform, 0.12f);
        body.enabled = true;
    }

    // Everything moves to its own place: rings of items, one layer on top of the other.
    void Update()
    {
        float follow = 1f - Mathf.Exp(-9f * Time.deltaTime);
        for (int i = 0; i < items.Count; i++)
        {
            int layer = i / 6, place = i % 6;
            float angle = (place * 72f + layer * 36f) * Mathf.Deg2Rad, radius = place == 5 ? 0f : 0.095f - 0.012f * layer;
            var home = new Vector3(Mathf.Cos(angle) * radius, 0.075f + 0.062f * layer + (place == 5 ? 0.012f : 0f), Mathf.Sin(angle) * radius);
            float scale = Mathf.Min(0.72f, 0.055f / items[i].Radius); // Smaller, so a full bucket stays tidy.
            home.y += Mathf.Max(0f, items[i].Length * scale - 0.04f); // Long ones stand up.
            Transform item = items[i].transform;
            item.localPosition = Vector3.Lerp(item.localPosition, home, follow);
            item.localScale = Vector3.Lerp(item.localScale, items[i].Size * scale, follow);
            if (items[i].Length > 0f) item.localRotation = Quaternion.Slerp(item.localRotation, Quaternion.LookRotation(new Vector3(home.x * 2f, 1f, home.z * 2f), Vector3.right), follow);
        }
    }
}
