using UnityEngine;

/// <summary>
/// The legs of a villager. A foot that is down stays where it is in the world until it takes the next step: it lands
/// on the heel, rolls flat and pushes off with the toes. Feet lie flat on slopes.
/// </summary>
public class Legs
{
    const float Down = 0.6f; // The part of a walk cycle that a foot is on the ground.
    const float Lead = 0.27f; // How far in front of the hips a foot lands.
    const float HeelStrike = -18f, PushOff = 55f;
    const float StepTime = 0.32f; // For steps on the spot.
    const float TooFar = 0.54f;

    class Foot
    {
        public string side;
        public float phase; // 0 when the heel lands, Down when the toes leave the ground.
        public Vector3 place, normal = Vector3.up; // Of the sole, below the ankle.
        public float yaw, pitch, height;
        public bool moving;
        public Vector3 from, fromNormal;
        public float fromYaw, fromPhase, progress;
        public Quaternion turn;
        public Vector3 ankle;
    }

    readonly CharacterRig rig;
    readonly Transform body;
    readonly Foot[] feet = { new Foot { side = "L" }, new Foot { side = "R" } };
    float drop;
    bool placed;

    /// <summary>Both feet are on the ground.</summary>
    public bool Still => !feet[0].moving && !feet[1].moving;

    public Legs(CharacterRig rig, Transform body)
    {
        this.rig = rig;
        this.body = body;
    }

    /// <summary>Puts both feet under the body again at the next step, after it has been moved.</summary>
    public void Reset() => placed = false;

    /// <summary>Moves the feet. Cycle counts walk cycles (two steps), length is how far one of them goes.</summary>
    public void Step(float cycle, float length, float walking, bool standing)
    {
        for (int i = 0; i < 2; i++)
        {
            Foot foot = feet[i], other = feet[1 - i];
            foot.phase = Mathf.Repeat(cycle - 0.2f + 0.5f * i, 1f);
            Vector3 rest = Rest(foot, walking);
            if (!placed || (foot.place - rest).sqrMagnitude > 2.25f) Put(foot, rest);

            bool swing = walking > 0.02f && foot.phase > Down;
            if (!foot.moving)
            {
                Vector3 off = foot.place - rest;
                off.y = 0f;
                bool begin = swing && foot.phase < 0.9f;
                if (walking > 0.02f) begin |= off.magnitude > TooFar; // Left behind.
                else if (standing && !other.moving) begin = off.magnitude > 0.05f || Mathf.Abs(Mathf.DeltaAngle(foot.yaw, Yaw(foot))) > 18f;
                if (begin)
                {
                    foot.moving = true;
                    foot.progress = 0f;
                    foot.from = foot.place;
                    foot.fromNormal = foot.normal;
                    foot.fromYaw = foot.yaw;
                    foot.fromPhase = swing ? foot.phase : 1f;
                }
            }
            if (foot.moving) Swing(foot, rest, length, walking, swing);

            // The foot rolls over the heel first and over the toes at the end.
            float roll = foot.moving
                ? Mathf.Lerp(PushOff, HeelStrike, Mathf.SmoothStep(0f, 1f, foot.progress))
                : foot.phase < 0.12f ? Mathf.Lerp(HeelStrike, 0f, foot.phase / 0.12f)
                : foot.phase < Down ? PushOff * Mathf.Pow(Mathf.InverseLerp(0.3f, Down, foot.phase), 1.6f) : 0f;
            foot.pitch = Mathf.MoveTowards(foot.pitch, roll * walking, 420f * Time.deltaTime);
        }
        placed = true;
    }

    void Swing(Foot foot, Vector3 rest, float length, float walking, bool swing)
    {
        float before = foot.progress;
        if (swing && foot.fromPhase < 1f) foot.progress = Mathf.Max(before, (foot.phase - foot.fromPhase) / (1f - foot.fromPhase));
        else foot.progress += Time.deltaTime / StepTime;
        foot.progress = Mathf.Min(foot.progress, 1f);

        // Where the body will be when the foot lands.
        float left = swing ? (1f - foot.phase) * length : 0f;
        Vector3 target = Ground(rest + body.forward * ((left + Lead) * walking), out Vector3 normal);
        float t = Mathf.SmoothStep(0f, 1f, foot.progress);
        foot.place = Vector3.Lerp(foot.from, target, t);
        foot.normal = Vector3.Slerp(foot.fromNormal, normal, t).normalized;
        foot.yaw = Mathf.LerpAngle(foot.fromYaw, Yaw(foot), t);
        float lift = Mathf.Sin(Mathf.Pow(foot.progress, 0.75f) * Mathf.PI);
        foot.height = Mathf.Lerp(0.05f, 0.13f, walking) * lift * lift; // The knee bends most early in the step.
        if (foot.progress < 1f) return;
        foot.moving = false;
        foot.height = 0f;
    }

    /// <summary>How far the hips have to come down so that both legs reach the ground.</summary>
    public float Drop(Vector3 hips, Quaternion pelvis, float walking)
    {
        float need = 0f;
        foreach (Foot foot in feet)
        {
            Place(foot);
            Vector3 hip = hips + pelvis * (rig.RestPosition("UpLeg." + foot.side) - rig.RestPosition("Hips")), way = foot.ankle - hip;
            float reach = Length(foot) * Mathf.Lerp(0.992f, 0.975f, walking), flat = way.x * way.x + way.z * way.z;
            float weight = foot.moving ? Mathf.Abs(1f - 2f * foot.progress) : 1f; // A foot in the air does not pull the hips down.
            need = Mathf.Max(need, (-way.y - Mathf.Sqrt(Mathf.Max(0.04f, reach * reach - flat))) * weight);
        }
        drop = Mathf.Lerp(drop, Mathf.Min(need, 0.1f), 1f - Mathf.Exp(-18f * Time.deltaTime));
        return drop;
    }

    /// <summary>Bends the legs so that the feet are in their places. Call after the hips are posed.</summary>
    public void Pose(int i, Quaternion seatedUpper, Quaternion seatedLower, float sitting)
    {
        Foot foot = feet[i];
        string side = foot.side;
        Vector3 hip = rig.transform.InverseTransformPoint(rig.Bone("UpLeg." + side).position);
        Vector3 restKnee = rig.RestPosition("Leg." + side);
        Vector3 thigh = restKnee - rig.RestPosition("UpLeg." + side), shin = rig.RestPosition("Foot." + side) - restKnee;
        float a = thigh.magnitude, b = shin.magnitude;

        Vector3 way = foot.ankle - hip;
        float far = Mathf.Max(way.magnitude, 0.2f), soft = (a + b) * 0.965f, rest = (a + b) * 0.034f;
        if (far > soft) far = soft + rest * (1f - Mathf.Exp((soft - far) / rest)); // The knee never snaps straight.
        Vector3 along = way.normalized;
        Vector3 front = Vector3.ProjectOnPlane(Vector3.forward + Quaternion.Inverse(rig.transform.rotation) * (Quaternion.Euler(0f, foot.yaw, 0f) * Vector3.forward), along).normalized;
        float before = (a * a - b * b + far * far) / (2f * far);
        Vector3 knee = along * before + front * Mathf.Sqrt(Mathf.Max(0f, a * a - before * before));

        Quaternion upper = Quaternion.LookRotation(knee, front) * Quaternion.Inverse(Quaternion.LookRotation(thigh, Vector3.forward));
        Quaternion lower = Quaternion.LookRotation(along * far - knee, front) * Quaternion.Inverse(Quaternion.LookRotation(shin, Vector3.forward));
        rig.Turn("UpLeg." + side, Quaternion.Slerp(upper, seatedUpper, sitting));
        rig.Turn("Leg." + side, Quaternion.Slerp(lower, seatedLower, sitting));
        rig.Turn("Foot." + side, Quaternion.Slerp(foot.turn * Quaternion.Euler(foot.pitch, 0f, 0f), Quaternion.identity, sitting));
        rig.Turn("ToeBase." + side, Quaternion.Slerp(foot.turn * Quaternion.Euler(foot.pitch > 0f ? foot.pitch * 0.2f : foot.pitch, 0f, 0f), Quaternion.identity, sitting));
    }

    // Finds the ankle, in the space of the rig, from where the sole is.
    void Place(Foot foot)
    {
        Quaternion flat = Quaternion.FromToRotation(Vector3.up, foot.normal) * Quaternion.Euler(0f, foot.yaw, 0f);
        Vector3 ankle = rig.RestPosition("Foot." + foot.side);
        Vector3 pivot = new Vector3(0f, 0f, foot.pitch > 0f ? rig.RestPosition("ToeBase." + foot.side).z - ankle.z : -0.05f);
        Vector3 world = foot.place + Vector3.up * foot.height + flat * (pivot + Quaternion.Euler(foot.pitch, 0f, 0f) * (new Vector3(0f, ankle.y, 0f) - pivot));
        foot.ankle = rig.transform.InverseTransformPoint(world);
        foot.turn = Quaternion.Inverse(rig.transform.rotation) * flat;
    }

    float Length(Foot foot)
    {
        Vector3 knee = rig.RestPosition("Leg." + foot.side);
        return Vector3.Distance(rig.RestPosition("UpLeg." + foot.side), knee) + Vector3.Distance(knee, rig.RestPosition("Foot." + foot.side));
    }

    float Yaw(Foot foot) => body.eulerAngles.y + (foot.side == "L" ? -6f : 6f);

    // Under the hips. Walking feet come closer to the middle.
    Vector3 Rest(Foot foot, float walking)
    {
        Vector3 rest = rig.RestPosition("Foot." + foot.side);
        return body.position + body.rotation * new Vector3(rest.x * Mathf.Lerp(1f, 0.6f, walking), 0f, rest.z);
    }

    void Put(Foot foot, Vector3 at)
    {
        foot.place = Ground(at, out foot.normal);
        foot.yaw = Yaw(foot);
        foot.moving = false;
        foot.height = foot.pitch = 0f;
    }

    Vector3 Ground(Vector3 at, out Vector3 normal)
    {
        normal = Vector3.up;
        if (!Physics.Raycast(at + Vector3.up * 0.6f, Vector3.down, out RaycastHit hit, 1.3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return at;
        if (hit.normal.y > 0.6f) normal = hit.normal;
        return hit.point;
    }
}
