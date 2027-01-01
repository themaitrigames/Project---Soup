using System.Collections;
using UnityEngine;

/// <summary>The door of the cabin. It stands open in the scene. The story closes it, and lets the player open it when the talk over the radio is over.</summary>
public class CabinDoor : MonoBehaviour, IUsable
{
    const float SwingSeconds = 1.3f;

    [Tooltip("Degrees from open to closed.")]
    [SerializeField] float closedAngle = 112f;
    [SerializeField] AudioSource creak;

    Quaternion open;
    bool locked;

    public bool IsOpen { get; private set; } = true;

    public void Lock()
    {
        IsOpen = false;
        locked = true;
        open = transform.localRotation;
        transform.localRotation = open * Quaternion.Euler(0f, closedAngle, 0f);
    }

    public void Unlock() => locked = false;

    public string Hint(FirstPersonHands hands, out bool possible)
    {
        possible = !IsOpen && !locked;
        return possible ? "Open the door" : locked ? "Listen to the radio first" : null;
    }

    public void Use(FirstPersonHands hands) => hands.ReachFor(hands.transform.position + hands.transform.forward * 0.7f, () =>
    {
        if (IsOpen) return;
        IsOpen = true;
        creak.Play();
        StartCoroutine(Swing());
    });

    IEnumerator Swing()
    {
        Quaternion from = transform.localRotation;
        for (float t = 0f; t < 1f; t += Time.deltaTime / SwingSeconds)
        {
            transform.localRotation = Quaternion.Slerp(from, open, 1f - (1f - t) * (1f - t)); // Slows down at the end.
            yield return null;
        }
        transform.localRotation = open;
    }
}
