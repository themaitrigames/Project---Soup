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
    Quaternion[] rest;
    Vector3[] restPositions;
    Transform[][] fingers;

    /// <summary>Height of the hips above the ground in the T-pose.</summary>
    public float HipHeight => RestPosition("Hips").y;

    void Awake()
    {
        rest = new Quaternion[bones.Length];
        restPositions = new Vector3[bones.Length];
        Quaternion toLocal = Quaternion.Inverse(transform.rotation);
        for (int i = 0; i < bones.Length; i++)
        {
            indices[bones[i].name] = i;
            rest[i] = toLocal * bones[i].rotation;
            restPositions[i] = transform.InverseTransformPoint(bones[i].position);
        }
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

    /// <summary>Bends the fingers of a hand that has been turned by "hand". 0 is flat, 1 is a fist.</summary>
    public void Curl(string side, Quaternion hand, float amount)
    {
        float sign = side == "L" ? 1f : -1f; // Palms face down in the T-pose.
        string[] names = { "Index", "Middle", "Ring", "Pinky" };
        for (int f = 0; f < names.Length; f++)
        {
            Quaternion turn = hand;
            for (int joint = 1; joint <= 3; joint++)
            {
                turn *= Quaternion.Euler(0f, 0f, sign * (joint == 1 ? 62f : 72f) * Mathf.Clamp01(amount * (0.9f + 0.09f * f)));
                Turn($"Hand{names[f]}{joint}.{side}", turn);
            }
        }
        Quaternion thumb = hand;
        for (int joint = 1; joint <= 3; joint++)
        {
            thumb *= Quaternion.Euler(0f, sign * 22f * amount, sign * 12f * amount);
            Turn($"HandThumb{joint}.{side}", thumb);
        }
    }
}
