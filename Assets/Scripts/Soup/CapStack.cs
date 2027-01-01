using UnityEngine;

/// <summary>A pile of caps. The left hand puts one on the bowl of soup in the right hand; the pile does not run out.</summary>
public class CapStack : MonoBehaviour, IUsable
{
    Vector3 Top => transform.GetChild(transform.childCount - 1).position;

    public string Hint(FirstPersonHands hands, out bool possible)
    {
        possible = hands.Bowl != null && hands.Bowl.Soup != null && !hands.Bowl.IsPacked;
        return possible ? "Put a cap on the bowl" : null;
    }

    public void Use(FirstPersonHands hands) => hands.ReachFor(Top, () =>
    {
        Wobble.Squash(transform, 0.12f);
        hands.Bowl.Pack(Top, () =>
        {
            hands.Kick(new Vector3(0f, -0.55f, 0f), 14f);
            GameSounds.Play(Sound.Place, 0.8f);
        });
    }, "L");
}
