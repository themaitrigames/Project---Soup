using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>The shelf of the serving window. The player puts packed bowls on it, and the customers take them.</summary>
public class WindowShelf : MonoBehaviour, IUsable
{
    const float Space = 0.24f; // Between the middles of two bowls.
    const float Settle = 0.35f; // Seconds before a customer takes a bowl.

    [Tooltip("Where the bowls stand, from one end to the other.")]
    [SerializeField] Vector3 from, to;

    readonly List<SoupBowl> bowls = new List<SoupBowl>();
    FirstPersonHands seller;
    float ready;

    public string Hint(FirstPersonHands hands, out bool possible)
    {
        possible = hands.Bowl != null && hands.Bowl.IsPacked && FindRoom(hands, out _);
        return possible ? "Put the bowl down" : null;
    }

    public void Use(FirstPersonHands hands)
    {
        if (!FindRoom(hands, out Vector3 point)) return;
        hands.ReachFor(point + Vector3.up * 0.1f, () =>
        {
            seller = hands;
            SoupBowl bowl = hands.GiveBowl();
            bowls.Add(bowl);
            GameSounds.Play(Sound.Place);
            ready = Time.time + Settle;
            StartCoroutine(Lower(bowl, point));
        });
    }

    // The free place closest to where the player looks.
    bool FindRoom(FirstPersonHands hands, out Vector3 point)
    {
        point = default;
        Transform view = hands.transform;
        Vector3 start = transform.TransformPoint(from), way = transform.TransformPoint(to) - start;
        float length = way.magnitude, best = float.MaxValue;
        for (float at = 0f; at <= length; at += 0.01f)
        {
            Vector3 place = start + way * (at / length);
            float away = Vector3.Cross(view.forward, place - view.position).magnitude;
            if (away >= best || bowls.Exists(bowl => bowl != null && Vector3.Distance(bowl.transform.position, place) < Space)) continue;
            best = away;
            point = place;
        }
        return best < float.MaxValue;
    }

    IEnumerator Lower(SoupBowl bowl, Vector3 point)
    {
        Vector3 start = bowl.transform.position, size = bowl.transform.localScale;
        Quaternion turn = bowl.transform.rotation;
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.18f)
        {
            bowl.transform.SetPositionAndRotation(Vector3.Lerp(start, point, t * t), Quaternion.Slerp(turn, transform.rotation, t));
            bowl.transform.localScale = Vector3.Lerp(size, Vector3.one, t);
            yield return null;
        }
        bowl.transform.SetPositionAndRotation(point, transform.rotation);
        bowl.transform.localScale = Vector3.one;
        bowl.Loosen(); // From here on the player can take it back.
    }

    // Every bowl goes to the closest customer who waits for that soup.
    void Update()
    {
        if (bowls.Count == 0 || Time.time < ready) return;
        ready = Time.time + 0.2f;
        bowls.RemoveAll(bowl => bowl == null || bowl == seller.Bowl || bowl.GetComponent<Thrown>() != null);
        Customer[] customers = FindObjectsByType<Customer>();
        for (int i = bowls.Count - 1; i >= 0; i--)
        {
            Customer closest = null;
            float least = float.MaxValue;
            foreach (Customer customer in customers)
            {
                float away = Vector3.Distance(customer.transform.position, bowls[i].transform.position);
                if (!customer.IsWaiting || customer.Order != bowls[i].Soup || away >= least) continue;
                least = away;
                closest = customer;
            }
            if (closest == null) continue;
            closest.Take(bowls[i], seller);
            bowls.RemoveAt(i);
        }
    }
}
