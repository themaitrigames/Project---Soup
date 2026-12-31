using System;
using UnityEngine;

/// <summary>
/// How a hand holds something: where the thing is in the hand, and how far every finger joint bends until it touches.
/// Everything is in the space of a hand in the T-pose, from the wrist: fingers point sideways, palms down, thumbs forward.
/// </summary>
public class Grip
{
    const float Palm = 0.030f, Finger = 0.012f, Middle = 0.115f; // Thickness of the palm and a finger, and how far the middle of the palm is from the wrist.
    static readonly string[] Names = { "Index", "Middle", "Ring", "Pinky", "Thumb" };
    static readonly float[] Most = { 85f, 100f, 75f }, MostOfThumb = { 60f, 50f, 60f }, MostOfFist = { 95f, 110f, 95f };

    public Vector3 place;
    public Quaternion turn;
    public float across; // How far the thumb turns towards the fingers.
    public readonly float[] bends = new float[15];

    /// <summary>Something round, lying in the palm.</summary>
    public static Grip Ball(CharacterRig rig, string side, float radius)
    {
        float sign = side == "R" ? 1f : -1f;
        var grip = new Grip { place = new Vector3(sign * Middle, -Palm - radius, 0.005f), turn = Quaternion.FromToRotation(Vector3.up, new Vector3(-0.2f * sign, -0.9f, 0.3f)) };
        grip.Close(rig, side, p => p.magnitude - radius);
        return grip;
    }

    /// <summary>Something long, lying across the palm. Its length is along z.</summary>
    public static Grip Rod(CharacterRig rig, string side, float radius)
    {
        float sign = side == "R" ? 1f : -1f;
        var grip = new Grip { place = new Vector3(sign * Middle, -Palm - radius, 0.005f), turn = Quaternion.LookRotation(new Vector3(-0.25f * sign, 0f, 0.97f), Vector3.down) };
        grip.Close(rig, side, p => new Vector2(p.x, p.y).magnitude - radius);
        return grip;
    }

    /// <summary>A handle in the fist, like a sword: the fingers wrap around it and the thumb locks over them.
    /// "half" is half the width and height of the handle. The blade points along -z, its edge down.</summary>
    public static Grip Handle(CharacterRig rig, string side, Vector3 middle, Vector2 half)
    {
        const float Slant = 30f * Mathf.Deg2Rad; // The handle lies diagonally across the palm, so the wrist can stay straight.
        float sign = side == "R" ? 1f : -1f;
        Vector3 blade = new Vector3(sign * Mathf.Sin(Slant), 0f, Mathf.Cos(Slant)), edge = new Vector3(sign * Mathf.Cos(Slant), 0f, -Mathf.Sin(Slant));
        var grip = new Grip { turn = Quaternion.LookRotation(-blade, -edge), across = 19f };
        grip.place = new Vector3(sign * 0.110f, -0.014f - half.x, 0f) - grip.turn * middle;
        grip.Wrap(rig, side, p =>
        {
            var off = new Vector2(Mathf.Abs(p.x - middle.x) - half.x, Mathf.Abs(p.y - middle.y) - half.y);
            return Vector2.Max(off, Vector2.zero).magnitude + Mathf.Min(0f, Mathf.Max(off.x, off.y));
        });
        grip.bends[12] = 25f;
        return grip;
    }

    // Closes a fist joint after joint, each until its own part of the finger touches.
    void Wrap(CharacterRig rig, string side, Func<Vector3, float> distance)
    {
        Quaternion back = Quaternion.Inverse(turn);
        for (int finger = 0; finger < 4; finger++)
        {
            Vector3 joint = rig.RestPosition(Bone(side, finger, 1)) - rig.RestPosition("Hand." + side);
            Quaternion before = Quaternion.identity;
            for (int j = 0; j < 3; j++)
            {
                Vector3 bone = rig.RestPosition(Bone(side, finger, j + 2)) - rig.RestPosition(Bone(side, finger, j + 1)), along = bone;
                float angle = 0f;
                for (float next = 1f; next <= MostOfFist[j]; next++)
                {
                    Vector3 to = before * Bend(side, finger, next) * bone;
                    bool touches = false;
                    for (int k = 2; k <= 5; k++) touches |= distance(back * (joint + to * (k / 5f) - place)) < 0.009f;
                    if (touches) break;
                    angle = next;
                    along = to;
                }
                bends[finger * 3 + j] = angle;
                before *= Bend(side, finger, angle);
                joint += along;
            }
        }
    }

    /// <summary>A bowl or bucket, held at its side. "under" is how much the hand is below it, from 0 to 1.</summary>
    public static Grip Tub(CharacterRig rig, string side, float bottom, float top, float height, float at, float under, Vector3 fingers)
    {
        float sign = side == "R" ? 1f : -1f;
        fingers.x *= sign;
        Vector3 up = new Vector3(0f, -under, Mathf.Sqrt(1f - under * under));
        var grip = new Grip { turn = Quaternion.LookRotation(Vector3.right * sign, up) * Quaternion.Inverse(Quaternion.LookRotation(fingers, Vector3.up)) };

        // The farthest part of it towards the palm lies against the palm.
        float Out(float y, float radius) => (y - at) * up.y + radius * up.z;
        float away = Mathf.Max(Out(0f, bottom), Mathf.Max(Out(height, top), Out(at, Mathf.Lerp(bottom, top, at / height))));
        grip.place = new Vector3(sign * Middle, -Palm - away, 0f) - up * at;
        grip.Close(rig, side, p => Mathf.Max(new Vector2(p.x, p.z).magnitude - Mathf.Lerp(bottom, top, p.y / height), -p.y)); // As if it went on upwards, so no finger gets over the rim.
        return grip;
    }

    /// <summary>The bends of an empty hand. 0 is flat, 1 is a fist.</summary>
    public static void Relax(float[] bends, float amount)
    {
        for (int i = 0; i < 15; i++) bends[i] = i >= 12 ? 26f * amount : (i % 3 == 0 ? 62f : 72f) * amount * (0.9f + 0.09f * (i / 3));
    }

    /// <summary>The turn of one finger joint from the one before it. The last finger is the thumb.</summary>
    public static Quaternion Bend(string side, int finger, float angle) => finger == 4 ? Quaternion.Euler(angle, side == "R" ? 7f : -7f, 0f) : Quaternion.Euler(0f, 0f, side == "R" ? -angle : angle);

    public static string Bone(string side, int finger, int joint) => $"Hand{Names[finger]}{joint}.{side}";

    // Bends all joints little by little. A joint stops when any part of the finger beyond it would touch the thing.
    void Close(CharacterRig rig, string side, Func<Vector3, float> distance)
    {
        Quaternion back = Quaternion.Inverse(turn);
        Vector3 wrist = rig.RestPosition("Hand." + side);
        var bones = new Vector3[3];
        var angles = new float[3];
        for (int finger = 0; finger < 5; finger++)
        {
            float[] most = finger == 4 ? MostOfThumb : Most;
            Vector3 first = rig.RestPosition(Bone(side, finger, 1));
            for (int j = 0; j < 3; j++) bones[j] = rig.RestPosition(Bone(side, finger, j + 2)) - rig.RestPosition(Bone(side, finger, j + 1));

            bool Touches()
            {
                Vector3 joint = first - wrist;
                Quaternion bent = Quaternion.identity;
                for (int j = 0; j < 3; j++)
                {
                    bent *= Bend(side, finger, angles[j]);
                    Vector3 along = bent * bones[j];
                    for (int k = 1; k <= 3; k++)
                        if (distance(back * (joint + along * (k / 3f) - place)) < Finger) return true;
                    joint += along;
                }
                return false;
            }

            Array.Clear(angles, 0, 3);
            while (angles[0] > -36f && Touches()) angles[0] -= 3f; // Opens further when there is no room.
            for (bool moved = true; moved;)
            {
                moved = false;
                for (int j = 0; j < 3; j++)
                {
                    if (angles[j] >= most[j]) continue;
                    angles[j] += 2f;
                    if (Touches()) angles[j] -= 2f;
                    else moved = true;
                }
            }
            bool around = angles[0] < most[0] || angles[1] < most[1] || angles[2] < most[2];
            for (int j = 0; j < 3; j++) bends[finger * 3 + j] = around ? angles[j] : finger is 0 or 4 ? 25f : bends[(finger - 1) * 3 + j]; // Next to the thing: go along with the other fingers.
        }
    }
}
