using UnityEngine;

/// <summary>A table or board to put vegetables on, wherever the player looks. The knife goes back to its own place.</summary>
public class Worktop : MonoBehaviour, IUsable
{
    Collider body;

    void Awake() => body = GetComponent<Collider>();

    public string Hint(FirstPersonHands hands, out bool possible)
    {
        possible = (hands.Item != null || hands.Knife != null) && FindRoom(hands, out _);
        return possible ? "Put it down" : null;
    }

    public void Use(FirstPersonHands hands)
    {
        if (!FindRoom(hands, out Vector3 point)) return;
        if (hands.Knife != null) hands.ReachFor(hands.Knife.Home, hands.PutKnife);
        else hands.ReachFor(point + Vector3.up * 0.1f, () => hands.GiveItem().PutDown(point, hands.transform.right));
    }

    // Only on top, and a vegetable not where something else is.
    bool FindRoom(FirstPersonHands hands, out Vector3 point)
    {
        Transform view = hands.transform;
        point = default;
        if (!body.Raycast(new Ray(view.position, view.forward), out RaycastHit hit, FirstPersonHands.Reach)) return false;
        point = hit.point;
        if (hit.normal.y < 0.9f || point.y < body.bounds.max.y - 0.02f) return false;
        return hands.Knife != null || !Physics.CheckSphere(point + Vector3.up * (hands.Item.Room + 0.01f), hands.Item.Room);
    }
}
