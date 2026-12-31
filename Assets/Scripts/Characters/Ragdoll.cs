using System.Collections.Generic;
using UnityEngine;

/// <summary>Lets physics take over a character: every part of the body gets weight and hangs on the next one by a joint.</summary>
public class Ragdoll
{
    readonly CharacterRig rig;
    readonly List<Rigidbody> bodies = new List<Rigidbody>();
    readonly List<Joint> joints = new List<Joint>();
    readonly List<GameObject> limbs = new List<GameObject>();
    readonly List<Vector3> places = new List<Vector3>(); // Of the bones, from their parents. Joints give way a little.

    /// <summary>The body has come to rest.</summary>
    public bool Settled => bodies[0].linearVelocity.magnitude < 0.25f;

    public Ragdoll(CharacterRig rig, Vector3 velocity)
    {
        this.rig = rig;

        // The joints are made in the T-pose, because their limits count from there.
        Transform[] bones = rig.bones;
        var pose = new Quaternion[bones.Length];
        for (int i = 0; i < bones.Length; i++) pose[i] = bones[i].localRotation;
        rig.ToRest();

        // A joint lets a part turn from "low" to "high" around its axis, against the direction of Quaternion.Euler, and "swing" sideways.
        Rigidbody hips = Add("Hips", 12f, At("UpLeg.L"), At("UpLeg.R"), 0.13f);
        Rigidbody chest = Add("Spine1", 16f, At("Spine1") + Vector3.up * 0.08f, At("Neck") + Vector3.down * 0.1f, 0.16f);
        Join(chest, hips, Vector3.right, Vector3.forward, -40f, 20f, 15f);
        Rigidbody head = Add("Head", 5f, At("Head") + Vector3.up * 0.13f, At("Head") + Vector3.up * 0.18f, 0.17f);
        Join(head, chest, Vector3.right, Vector3.forward, -35f, 30f, 25f);
        foreach (string side in new[] { "L", "R" })
        {
            bool left = side == "L";
            Rigidbody thigh = Add("UpLeg." + side, 7f, At("UpLeg." + side), At("Leg." + side), 0.08f);
            Join(thigh, hips, Vector3.right, Vector3.forward, -25f, 95f, 25f);
            Rigidbody shin = Add("Leg." + side, 4f, At("Leg." + side), At("Foot." + side), 0.065f);
            Join(shin, thigh, Vector3.right, Vector3.forward, -130f, 0f, 3f);
            Rigidbody arm = Add("Arm." + side, 2.5f, At("Arm." + side), At("ForeArm." + side), 0.055f);
            Join(arm, chest, Vector3.forward, Vector3.up, left ? -85f : -60f, left ? 60f : 85f, 60f);
            Rigidbody forearm = Add("ForeArm." + side, 2f, At("ForeArm." + side), Vector3.LerpUnclamped(At("ForeArm." + side), At("Hand." + side), 1.3f), 0.05f);
            Join(forearm, arm, Vector3.up, Vector3.forward, left ? -140f : 0f, left ? 0f : 140f, 5f);
        }

        for (int i = 0; i < bones.Length; i++) bones[i].localRotation = pose[i];
        foreach (Rigidbody body in bodies) body.linearVelocity = velocity;
    }

    Vector3 At(string bone) => rig.RestPosition(bone);

    // From and to are in the space of the character.
    Rigidbody Add(string bone, float mass, Vector3 from, Vector3 to, float radius)
    {
        Transform part = rig.Bone(bone);
        places.Add(part.localPosition);
        var limb = new GameObject("Limb") { layer = 2 }; // Ignore Raycast, like all villagers.
        Vector3 shift = part.position - rig.transform.TransformPoint(rig.RestPosition(bone)); // The hips are not where they are in the T-pose.
        limb.transform.SetParent(part, false);
        limb.transform.SetPositionAndRotation(rig.transform.TransformPoint((from + to) * 0.5f) + shift, rig.transform.rotation * Quaternion.FromToRotation(Vector3.up, to - from));
        var shape = limb.AddComponent<CapsuleCollider>();
        shape.radius = radius;
        shape.height = Vector3.Distance(from, to) + radius * 2f;
        shape.excludeLayers = LayerMask.GetMask("Ignore Raycast", "Player");
        limbs.Add(limb);

        var body = part.gameObject.AddComponent<Rigidbody>();
        body.mass = mass;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.angularDamping = 0.8f;
        body.maxDepenetrationVelocity = 2f;
        body.solverIterations = 14;
        bodies.Add(body);
        return body;
    }

    void Join(Rigidbody body, Rigidbody to, Vector3 axis, Vector3 swingAxis, float low, float high, float swing)
    {
        var joint = body.gameObject.AddComponent<CharacterJoint>();
        joint.axis = body.transform.InverseTransformDirection(rig.transform.TransformDirection(axis));
        joint.swingAxis = body.transform.InverseTransformDirection(rig.transform.TransformDirection(swingAxis));
        joint.lowTwistLimit = new SoftJointLimit { limit = low };
        joint.highTwistLimit = new SoftJointLimit { limit = high };
        joint.swing1Limit = joint.swing2Limit = new SoftJointLimit { limit = swing };
        joint.enableProjection = true;
        joint.connectedBody = to;
        joints.Add(joint);
    }

    /// <summary>Knocks the whole body this way, in metres per second, and the part closest to the point even more.</summary>
    public void Push(Vector3 point, Vector3 push)
    {
        Rigidbody nearest = bodies[0];
        foreach (Rigidbody body in bodies)
        {
            body.AddForce(push, ForceMode.VelocityChange);
            if ((body.worldCenterOfMass - point).sqrMagnitude < (nearest.worldCenterOfMass - point).sqrMagnitude) nearest = body;
        }
        nearest.AddForce(push * 0.8f, ForceMode.VelocityChange);
    }

    /// <summary>Gives the character back to its animation. It stays in the pose it has now.</summary>
    public void End()
    {
        foreach (Joint joint in joints) Object.Destroy(joint);
        for (int i = 0; i < bodies.Count; i++)
        {
            bodies[i].interpolation = RigidbodyInterpolation.None;
            bodies[i].isKinematic = true;
            if (i > 0) bodies[i].transform.localPosition = places[i];
            Object.Destroy(bodies[i]);
        }
        foreach (GameObject limb in limbs)
        {
            limb.SetActive(false);
            Object.Destroy(limb);
        }
    }
}
