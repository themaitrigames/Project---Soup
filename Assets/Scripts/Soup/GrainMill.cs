using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The mill next to the shop. Whole rice or corn goes into the hopper, several at once but never both kinds together.
/// They are ground one after the other, and come down the chute as small sacks of powder that are ready for the pot.
/// </summary>
public class GrainMill : MonoBehaviour, IUsable
{
    [Tooltip("For one of them.")]
    [SerializeField] float seconds = 3f;
    [Tooltip("How many fit in at once.")]
    [SerializeField] int size = 6;
    [Tooltip("Turns around y.")]
    [SerializeField] Transform stone;
    [Tooltip("Turns around z.")]
    [SerializeField] Transform wheel;
    [Tooltip("The top of the hopper, and the top and the bottom of the chute.")]
    [SerializeField] Vector3 hopper, chute, chuteEnd;
    [Tooltip("Where the finished sacks stand. It waits when they are all taken.")]
    [SerializeField] Vector3[] places;

    [Header("The small sack. Its first material is the powder.")]
    [SerializeField] Mesh sack;
    [SerializeField] Material cloth, ricePowder, cornPowder;

    readonly List<Vegetable> waiting = new List<Vegetable>(); // In the hopper.
    Vegetable current; // Between the stones.
    Vegetable[] sacks; // For every place, also while it is still on its way.
    bool[] arrived;
    float speed; // From 0 to 1.

    int Count => waiting.Count + (current != null ? 1 : 0);

    void Awake()
    {
        sacks = new Vegetable[places.Length];
        arrived = new bool[places.Length];
    }

    // Only the kind that is in there already.
    bool Takes(Vegetable item) => item != null && item.CanGrind && Count < size && (Count == 0 || item.Kind == (current != null ? current : waiting[0]).Kind);

    public string Hint(FirstPersonHands hands, out bool possible)
    {
        possible = Takes(hands.Item);
        if (possible) return "Grind it";
        return Count == 0 ? "Needs whole rice or corn" : Count == size ? "The mill is full" : $"Grinding {(current != null ? current : waiting[0]).Kind.ToString().ToLowerInvariant()}";
    }

    public void Use(FirstPersonHands hands) => hands.ReachFor(transform.TransformPoint(hopper), () =>
    {
        if (Takes(hands.Item)) waiting.Add(hands.GiveItem());
    });

    void Update()
    {
        speed = Mathf.MoveTowards(speed, current != null ? 1f : 0f, Time.deltaTime * 1.5f);
        GameSounds.Mill(transform.position, speed);
        stone.Rotate(0f, 200f * speed * Time.deltaTime, 0f);
        wheel.Rotate(0f, 0f, 420f * speed * Time.deltaTime);

        // Everything in the hopper moves to its own place, in a ring.
        float follow = 1f - Mathf.Exp(-11f * Time.deltaTime);
        for (int i = 0; i < waiting.Count; i++)
        {
            Transform item = waiting[i].transform;
            Quaternion around = transform.rotation * Quaternion.Euler(0f, i * 60f, 0f);
            Vector3 home = transform.TransformPoint(hopper) + around * Vector3.right * 0.13f;
            item.SetPositionAndRotation(Vector3.Lerp(item.position, home, follow), Quaternion.Slerp(item.rotation, around, follow));
            item.localScale = Vector3.Lerp(item.localScale, waiting[i].Size * 0.7f, follow);
        }
        if (current != null || waiting.Count == 0 || Vector3.Distance(waiting[0].transform.position, transform.TransformPoint(hopper)) > 0.16f) return;
        int place = FreePlace();
        if (place >= 0) StartCoroutine(Grind(place));
    }

    // A place is free again when its sack has been taken away.
    int FreePlace()
    {
        for (int i = 0; i < places.Length; i++)
            if (sacks[i] == null || arrived[i] && Vector3.Distance(sacks[i].transform.position, transform.TransformPoint(places[i])) > 0.2f) return i;
        return -1;
    }

    IEnumerator Grind(int place)
    {
        Vegetable item = current = sacks[place] = waiting[0];
        waiting.RemoveAt(0);
        arrived[place] = false;
        Vector3 from = item.transform.position, scale = item.transform.localScale;
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.3f)
        {
            item.transform.position = Vector3.Lerp(from, transform.TransformPoint(hopper + Vector3.down * 0.25f), t * t);
            item.transform.localScale = scale * (1f - 0.6f * t);
            yield return null;
        }
        item.GetComponent<Renderer>().enabled = false;
        yield return new WaitForSeconds(seconds);
        current = null; // The next one can go in while this one comes out.

        item.Grind(sack, item.Kind == Ingredient.Rice ? ricePowder : cornPowder, cloth);
        item.GetComponent<Renderer>().enabled = true;
        item.transform.rotation = transform.rotation;
        Vector3 top = transform.TransformPoint(chute), end = transform.TransformPoint(chuteEnd), home = transform.TransformPoint(places[place]);
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.4f)
        {
            item.transform.position = Vector3.Lerp(top, end, t * t);
            yield return null;
        }
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.35f) // Hops to its place.
        {
            item.transform.position = Vector3.Lerp(end, home + Vector3.up * 0.1f, t) + Vector3.up * (0.25f * Mathf.Sin(t * Mathf.PI));
            yield return null;
        }
        item.transform.position = home + Vector3.up * 0.1f;
        item.PutDown(home, transform.forward);
        arrived[place] = true;
    }
}
