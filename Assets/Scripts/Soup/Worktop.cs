using UnityEngine;

/// <summary>A table or board to put vegetables on, where the player looks or as close to it as there is room. The knife goes back to its own place.</summary>
public class Worktop : MonoBehaviour, IUsable
{
    const float Near = 0.3f, Step = 0.03f; // How far from where the player looks.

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
        else hands.ReachFor(point + Vector3.up * 0.1f, () =>
        {
            hands.GiveItem().PutDown(point, hands.transform.right);
            GameSounds.Play(Sound.Place, 0.5f);
        });
    }

    // Only on top, and not where something else is. The closest free place counts.
    bool FindRoom(FirstPersonHands hands, out Vector3 point)
    {
        Transform view = hands.transform;
        point = default;
        if (!body.Raycast(new Ray(view.position, view.forward), out RaycastHit hit, FirstPersonHands.Reach)) return false;
        point = hit.point;
        if (point.y < body.bounds.max.y - 0.1f) return false;
        if (hands.Knife != null) return hands.Knife.IsHomeFree;
        for (float away = 0f; away <= Near; away += Step)
        {
            int count = Mathf.Max(1, Mathf.CeilToInt(2f * Mathf.PI * away / Step));
            for (int i = 0; i < count; i++)
            {
                point = hit.point + Quaternion.Euler(0f, 360f * i / count, 0f) * Vector3.forward * away;
                if (IsOnTop(ref point) && Placing.IsFree(point, Quaternion.identity, hands.Item.Room, 0.2f, 0.01f)) return true;
            }
        }
        return false;
    }

    bool IsOnTop(ref Vector3 point)
    {
        point.y = body.bounds.max.y + 0.1f;
        if (!body.Raycast(new Ray(point, Vector3.down), out RaycastHit hit, 0.12f)) return false;
        point = hit.point;
        return hit.normal.y > 0.9f;
    }
}
