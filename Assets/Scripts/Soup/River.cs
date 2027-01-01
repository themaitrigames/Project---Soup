using UnityEngine;

/// <summary>The water of the village, where the water bucket is filled. Nothing else notices it.</summary>
public class River : MonoBehaviour, IUsable
{
    MeshCollider body;
    FirstPersonHands player;

    void Awake()
    {
        body = GetComponent<MeshCollider>();
        body.enabled = false;
        player = FindAnyObjectByType<FirstPersonHands>();
    }

    // Only there while it is needed, so it is not in the way of picking rice.
    void Update() => body.enabled = player != null && player.Bucket is WaterBucket;

    public string Hint(FirstPersonHands hands, out bool possible)
    {
        possible = hands.Bucket is WaterBucket { IsFull: false };
        return possible ? "Fill the bucket" : null;
    }

    public void Use(FirstPersonHands hands)
    {
        if (!body.Raycast(new Ray(hands.transform.position, hands.transform.forward), out RaycastHit hit, FirstPersonHands.Reach)) return;
        hands.ReachFor(hit.point, () =>
        {
            ((WaterBucket)hands.Bucket).SetFull(true);
            GameSounds.Play(Sound.Splash);
        }, "L");
    }
}
