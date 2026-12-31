using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The skeleton of a character. It remembers its T-pose, and is posed by saying how far each bone has turned
/// from it. All turns are in the character's own space: X right, Y up, Z forward.
/// </summary>
public class CharacterRig : MonoBehaviour
{
    [Tooltip("In the order the character meshes expect.")]
    public Transform[] bones;

    readonly Dictionary<string, int> indices = new Dictionary<string, int>();
    Quaternion[] rest, restTurns; // Turns are from the parent.
    Vector3[] restPositions;
    readonly int[] fingers = new int[30]; // Left hand first, three joints for every finger.

    /// <summary>Height of the hips above the ground in the T-pose.</summary>
    public float HipHeight => RestPosition("Hips").y;

    void Awake()
    {
        rest = new Quaternion[bones.Length];
        restTurns = new Quaternion[bones.Length];
        restPositions = new Vector3[bones.Length];
        Quaternion toLocal = Quaternion.Inverse(transform.rotation);
        for (int i = 0; i < bones.Length; i++)
        {
            indices[bones[i].name] = i;
            rest[i] = toLocal * bones[i].rotation;
            restTurns[i] = bones[i].localRotation;
            restPositions[i] = transform.InverseTransformPoint(bones[i].position);
        }
        for (int i = 0; i < fingers.Length; i++) fingers[i] = indices[Grip.Bone(i < 15 ? "L" : "R", i % 15 / 3, i % 3 + 1)];
    }

    public Transform Bone(string bone) => bones[indices[bone]];

    /// <summary>Where a bone is in the T-pose.</summary>
    public Vector3 RestPosition(string bone) => restPositions[indices[bone]];

    /// <summary>Turns a bone this far from its T-pose, whatever its parents do. Set parents before children.</summary>
    public void Turn(string bone, Quaternion turn)
    {
        int i = indices[bone];
        bones[i].rotation = transform.rotation * turn * rest[i];
    }

    /// <summary>How far a bone is turned from its T-pose now, in the world.</summary>
    public Quaternion TurnOf(string bone)
    {
        int i = indices[bone];
        return bones[i].rotation * Quaternion.Inverse(rest[i]);
    }

    /// <summary>Back to the T-pose. The hips stay where they are.</summary>
    public void ToRest()
    {
        for (int i = 0; i < bones.Length; i++) bones[i].localRotation = restTurns[i];
    }

    /// <summary>Bends the fingers of a hand that has been turned by "hand". 0 is flat, 1 is a fist.</summary>
    public void Curl(string side, Quaternion hand, float amount)
    {
        float sign = side == "L" ? 1f : -1f; // Palms face down in the T-pose.
        for (int finger = 0; finger < 5; finger++)
        {
            Quaternion turn = hand;
            for (int joint = 0; joint < 3; joint++)
            {
                turn *= finger == 4
                    ? Quaternion.Euler(0f, sign * 22f * amount, sign * 12f * amount)
                    : Quaternion.Euler(0f, 0f, sign * (joint == 0 ? 62f : 72f) * Mathf.Clamp01(amount * (0.9f + 0.09f * finger)));
                TurnFinger(side, finger, joint, turn);
            }
        }
    }

    /// <summary>Bends every finger joint by its own angle, and turns the thumb "across" the palm. See Grip.</summary>
    public void Bend(string side, Quaternion hand, float[] bends, float across)
    {
        for (int finger = 0; finger < 5; finger++)
        {
            Quaternion turn = finger == 4 ? hand * Quaternion.Euler(0f, side == "R" ? across : -across, 0f) : hand;
            for (int joint = 0; joint < 3; joint++)
            {
                turn *= Grip.Bend(side, finger, bends[finger * 3 + joint]);
                TurnFinger(side, finger, joint, turn);
            }
        }
    }

    void TurnFinger(string side, int finger, int joint, Quaternion turn)
    {
        int i = fingers[(side == "L" ? 0 : 15) + finger * 3 + joint];
        bones[i].rotation = transform.rotation * turn * rest[i];
    }
}
