using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>A rack where the player keeps packed bowls, in stacks. When one is taken out of a stack, the ones above it come down.</summary>
public class StorageRack : MonoBehaviour, IUsable
{
    const float BowlHeight = 0.116f; // With the cap.

    [Serializable]
    struct Shelf
    {
        public float height;
        [Tooltip("How many bowls fit on top of each other.")]
        public int most;
    }

    [SerializeField] Shelf[] shelves;
    [Tooltip("Where the stacks stand on every shelf, from the middle.")]
    [SerializeField] float[] columns;

    List<SoupBowl>[] stacks; // For every column of every shelf.

    void Awake()
    {
        stacks = new List<SoupBowl>[shelves.Length * columns.Length];
        for (int i = 0; i < stacks.Length; i++) stacks[i] = new List<SoupBowl>();
    }

    public string Hint(FirstPersonHands hands, out bool possible)
    {
        possible = false;
        if (hands.Bowl == null) return null;
        if (!hands.Bowl.IsPacked) return "Needs a cap first";
        possible = FindRoom(hands) >= 0;
        return possible ? "Put the bowl down" : "The rack is full";
    }

    public void Use(FirstPersonHands hands)
    {
        int stack = FindRoom(hands);
        if (stack < 0) return;
        hands.ReachFor(transform.TransformPoint(Place(stack, stacks[stack].Count)) + Vector3.up * 0.1f, () =>
        {
            SoupBowl bowl = hands.GiveBowl();
            bowl.transform.SetParent(transform, true);
            stacks[stack].Add(bowl);
            GameSounds.Play(Sound.Place);
            bowl.Loosen(); // From here on the player can take it back.
        });
    }

    Vector3 Place(int stack, int level)
    {
        Shelf shelf = shelves[stack / columns.Length];
        return new Vector3(columns[stack % columns.Length], shelf.height + level * BowlHeight, 0f);
    }

    // The stack with room on top that is closest to where the player looks, or -1.
    int FindRoom(FirstPersonHands hands)
    {
        int closest = -1;
        float least = float.MaxValue;
        for (int i = 0; i < stacks.Length; i++)
        {
            if (stacks[i].Count >= shelves[i / columns.Length].most) continue;
            Vector3 middle = transform.TransformPoint(Place(i, stacks[i].Count)) + Vector3.up * (BowlHeight * 0.5f);
            float away = Vector3.Cross(hands.transform.forward, middle - hands.transform.position).magnitude;
            if (away >= least) continue;
            least = away;
            closest = i;
        }
        return closest;
    }

    // Every bowl moves to its place in the stack.
    void Update()
    {
        float follow = 1f - Mathf.Exp(-16f * Time.deltaTime);
        for (int i = 0; i < stacks.Length; i++)
        {
            stacks[i].RemoveAll(bowl => bowl == null || bowl.transform.parent != transform);
            for (int level = 0; level < stacks[i].Count; level++)
            {
                Transform bowl = stacks[i][level].transform;
                bowl.localPosition = Vector3.Lerp(bowl.localPosition, Place(i, level), follow);
                bowl.localRotation = Quaternion.Slerp(bowl.localRotation, Quaternion.identity, follow);
                bowl.localScale = Vector3.Lerp(bowl.localScale, Vector3.one, follow);
            }
        }
    }
}
