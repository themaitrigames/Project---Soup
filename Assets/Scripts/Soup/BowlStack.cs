using UnityEngine;

/// <summary>A pile of empty bowls. The player takes one from the top; the pile does not run out.</summary>
public class BowlStack : MonoBehaviour, IUsable
{
    [SerializeField] SoupBowl bowlPrefab;

    Transform Top => transform.GetChild(transform.childCount - 1);

    public string Hint(FirstPersonHands hands, out bool possible)
    {
        bool empty = hands.Bowl != null && hands.Bowl.Soup == null;
        possible = hands.IsEmpty || empty;
        return empty ? "Put the bowl back" : possible ? "Take a bowl" : "Your hands are full";
    }

    public void Use(FirstPersonHands hands) => hands.ReachFor(Top.position + Vector3.up * 0.06f, () =>
    {
        Wobble.Squash(transform, 0.07f);
        GameSounds.Play(Sound.Place, 0.7f);
        if (hands.Bowl != null) Destroy(hands.GiveBowl().gameObject);
        else hands.TakeBowl(Instantiate(bowlPrefab, Top.position, Top.rotation), 1.27f); // The bowls on the table are bigger.
    });
}
