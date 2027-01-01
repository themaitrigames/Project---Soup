using System.Collections.Generic;
using UnityEngine;

/// <summary>Somebody from the village. Walking, sitting, carrying and looking around are all animated here.</summary>
public abstract class Villager : MonoBehaviour
{
    const float StepHeight = 0.6f;
    const float Space = 0.75f; // Between two villagers who pass each other.
    const float RunSpeed = 3.3f;
    const float LieTime = 3f, RiseTime = 1.2f; // After a fall.

    static readonly List<Villager> everyone = new List<Villager>();

    protected CharacterRig rig;
    protected Transform player;
    protected float turn, sitting, holding, walking; // The last three go from 0 to 1.
    float speed, stride, mood; // Stride counts walk cycles.
    float lastTurn, lastWalking;
    Vector3 lean; // Forward and sideways, in degrees.
    Legs legs;
    Vector3 velocity;
    float dodge; // Sideways, from -1 (left) to 1 (right).
    Quaternion lookTurn = Quaternion.identity;
    Ragdoll ragdoll; // While lying on the ground.
    float lying, rising = 1f;
    bool running;
    Vector3 fallenHips;
    Quaternion[] fallenPose;

    protected void Setup(CharacterRig body, Transform lookAt, System.Random random)
    {
        rig = body;
        legs = new Legs(rig, transform);
        player = lookAt;
        speed = Mathf.Lerp(1.25f, 1.7f, (float)random.NextDouble());
        mood = (float)random.NextDouble() * 10f;
    }

    void OnEnable() => everyone.Add(this);

    void OnDisable() => everyone.Remove(this);

    protected void Face() => transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.Euler(0f, turn, 0f), 1f - Mathf.Exp(-7f * Time.deltaTime));

    protected void Stop()
    {
        walking = Mathf.MoveTowards(walking, 0f, Time.deltaTime * 4f);
        velocity = Vector3.zero;
    }

    float Speed => running ? RunSpeed : speed;

    // Where others have to walk around.
    Vector3 Place => ragdoll != null ? rig.Bone("Hips").position : transform.position;

    // Length of a walk cycle, two steps. Fast walkers take longer steps.
    float Cycle => running ? 1.5f : Mathf.LerpUnclamped(1.14f, 1.32f, Mathf.InverseLerp(1.25f, 1.7f, speed));

    // Looks ahead for others on the way. Gives how far to step aside (1 is right), and how fast to go on.
    float Avoid(Vector3 way, out float pace, out Vector3 push)
    {
        float aside = 0f, most = 0f;
        pace = 1f;
        push = Vector3.zero;
        Vector3 ahead = way.normalized, right = Vector3.Cross(Vector3.up, ahead);
        foreach (Villager other in everyone)
        {
            if (other == this || other.rig == null || other.sitting > 0f || !other.rig.gameObject.activeSelf) continue;
            Vector3 to = other.Place - transform.position;
            to.y = 0f;
            float distance = to.magnitude;
            if (distance > 5f || distance < 0.001f) continue;
            if (distance < 0.55f) push -= to / distance * (0.55f - distance);

            // Where the two are when they are closest.
            Vector3 closing = other.velocity - ahead * Speed;
            float time = Mathf.Clamp(-Vector3.Dot(to, closing) / Mathf.Max(closing.sqrMagnitude, 0.01f), 0f, 2.2f);
            Vector3 then = to + closing * time;
            if (then.magnitude > Space || Vector3.Dot(to, ahead) < -0.1f) continue;
            float danger = (1f - then.magnitude / Space * 0.5f) * (1f - time / 2.6f);
            if (danger <= most) continue;
            most = danger;
            float side = Vector3.Dot(then, right);
            aside = (side > 0.12f ? -1f : 1f) * Mathf.Clamp01(danger * 1.6f); // Head-on, everyone goes to the right.
            bool follows = Vector3.Dot(other.velocity, ahead) > 0.3f;
            pace = follows && distance < 1.1f ? 0.6f : 1f;
        }
        return aside;
    }

    // Nothing in the way there, and no drop, like next to the bridge.
    bool IsFree(Vector3 side)
    {
        if (Physics.Raycast(transform.position + Vector3.up * 0.9f, side, 0.6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return false;
        return Mathf.Abs(OnGround(transform.position + side * 0.45f).y - transform.position.y) < 0.25f;
    }

    // Returns true on arrival. Only an exact target is walked up to all the way when others are around.
    protected bool WalkTo(Vector3 target, bool exact = false)
    {
        Vector3 way = target - transform.position;
        way.y = 0f;
        bool blocked = !running && player != null && Vector3.Distance(player.position, transform.position) < 1.1f && Vector3.Dot(player.position - transform.position, way) > 0f;
        if (walking == 0f && legs.Still) stride = Mathf.Floor(stride) + 0.5f; // Always sets off with the same foot.
        walking = Mathf.MoveTowards(walking, blocked ? 0f : 1f, Time.deltaTime * 4f);
        Vector3 direction = way.normalized, right = Vector3.Cross(Vector3.up, direction), push = Vector3.zero;
        float aside = 0f, pace = 1f;
        if (!exact || way.magnitude > 0.8f) aside = Avoid(way, out pace, out push);
        if (aside != 0f && !IsFree(right * Mathf.Sign(aside)))
        {
            aside = 0f;
            pace = Mathf.Min(pace, 0.5f);
        }
        if (push != Vector3.zero && !IsFree(push.normalized)) push = Vector3.zero;
        dodge = Mathf.MoveTowards(dodge, aside, Time.deltaTime * 2.5f);
        direction = (direction + right * (dodge * 0.75f)).normalized;
        if (way.magnitude > 0.05f) turn = Heading(direction);
        float step = Speed * walking * pace * Time.deltaTime;
        velocity = direction * (Speed * walking * pace);
        stride += step / Cycle;
        Vector3 position = OnGround(transform.position + direction * Mathf.Min(way.magnitude, step) + push * Mathf.Min(1f, 4f * Time.deltaTime));
        position.y = Mathf.Lerp(transform.position.y, position.y, 1f - Mathf.Exp(-14f * Time.deltaTime));
        transform.position = position;
        return way.magnitude < (exact ? 0.25f : 0.25f + 0.7f * Mathf.Abs(dodge));
    }

    protected static float Heading(Vector3 direction) => Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;

    protected static Vector3 OnGround(Vector3 position)
    {
        if (Physics.Raycast(position + Vector3.up * (StepHeight + 1f), Vector3.down, out RaycastHit hit, 12f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) position.y = hit.point.y;
        return position;
    }

    // ---------------------------------------------------------------- Falling

    /// <summary>Knocks them over, in metres per second. They lie on the ground for a while, get up and run home.</summary>
    public void Fall(Vector3 point, Vector3 push)
    {
        if (rig == null || !rig.gameObject.activeSelf) return;
        if (ragdoll == null)
        {
            if (sitting > 0.5f && Vector3.Dot(push, transform.forward) > 0f)
            {
                // The counter is in the way, so they fall off the stool sideways and back.
                float side = Vector3.Dot(push, transform.right) < 0f ? -1f : 1f;
                push = (transform.right * side - transform.forward).normalized * push.magnitude + Vector3.up;
            }
            ragdoll = new Ragdoll(rig, velocity);
            lying = 0f;
            rising = 1f;
            GetComponent<Collider>().enabled = false;
            Fallen();
            sitting = holding = walking = dodge = lastWalking = 0f;
            velocity = lean = Vector3.zero;
        }
        ragdoll.Push(point, push);
    }

    /// <summary>They have just been knocked over.</summary>
    protected virtual void Fallen() { }

    /// <summary>They are on their feet again, and run.</summary>
    protected abstract void Flee();

    protected void Hurry() => running = true;

    protected void CalmDown() => running = false;

    // Returns true as long as they are not back on their feet.
    protected bool IsDown()
    {
        if (ragdoll != null)
        {
            lying += Time.deltaTime;
            if (lying > LieTime && (ragdoll.Settled || lying > LieTime * 2f)) StandUp();
            return true;
        }
        if (rising >= 1f) return false;
        rising = Mathf.Min(1f, rising + Time.deltaTime / RiseTime);
        if (rising < 1f) return true;
        running = true;
        Flee();
        return false;
    }

    // The point of a path that is closest to where they are now.
    protected int Nearest(IList<Vector3> path)
    {
        int nearest = 0;
        for (int i = 1; i < path.Count; i++)
            if ((path[i] - transform.position).sqrMagnitude < (path[nearest] - transform.position).sqrMagnitude) nearest = i;
        return nearest;
    }

    void StandUp()
    {
        ragdoll.End();
        ragdoll = null;
        rising = 0f;

        // Those who lie on their back get up with their feet in front, the others with their head in front.
        Transform hips = rig.Bone("Hips");
        Vector3 along = rig.Bone("Head").position - hips.position;
        if ((rig.TurnOf("Spine2") * Vector3.forward).y > 0f) along = -along;
        fallenHips = hips.position;
        Quaternion hipsTurn = hips.rotation;
        Vector3 ground = fallenHips;
        if (Physics.Raycast(fallenHips + Vector3.up * 0.3f, Vector3.down, out RaycastHit hit, 12f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) ground = hit.point;
        turn = lastTurn = Heading(along);
        transform.SetPositionAndRotation(ground, Quaternion.Euler(0f, turn, 0f));
        hips.SetPositionAndRotation(fallenHips, hipsTurn);
        fallenPose = System.Array.ConvertAll(rig.bones, bone => bone.localRotation);
        legs.Reset();
        GetComponent<Collider>().enabled = true;
    }

    // From lying on the ground, through a crouch, to standing.
    void Rise()
    {
        float t = Mathf.SmoothStep(0f, 1f, rising / 0.6f);
        for (int i = 0; i < rig.bones.Length; i++) rig.bones[i].localRotation = Quaternion.Slerp(fallenPose[i], rig.bones[i].localRotation, t);
        Transform hips = rig.Bone("Hips");
        hips.position = Vector3.Lerp(fallenHips, hips.position, t);
    }

    // ---------------------------------------------------------------- Animation

    // Tips into turns, forward when setting off and back when stopping.
    Quaternion Lean()
    {
        float time = Mathf.Max(Time.deltaTime, 0.0001f), yaw = transform.eulerAngles.y;
        float turning = Mathf.DeltaAngle(lastTurn, yaw) * Mathf.Deg2Rad / time, pace = Speed * walking;
        float gaining = Speed * (walking - lastWalking) / time;
        lastTurn = yaw;
        lastWalking = walking;
        var target = new Vector3(Mathf.Clamp(Mathf.Atan(gaining / 9.81f) * Mathf.Rad2Deg, -4f, 5f), 0f, -Mathf.Clamp(Mathf.Atan(pace * turning / 9.81f) * Mathf.Rad2Deg, -9f, 9f));
        lean = Vector3.Lerp(lean, target * (1f - sitting), 1f - Mathf.Exp(-7f * Time.deltaTime));
        return Quaternion.Euler(lean);
    }

    protected virtual void LateUpdate()
    {
        if (ragdoll != null) return;
        float crouch = 1f - Mathf.SmoothStep(0f, 1f, (rising - 0.45f) / 0.55f);
        float time = Time.time + mood, phase = stride * 2f * Mathf.PI;
        float going = walking * (1f - sitting), swing = Mathf.Sin(phase) * going, weight = Mathf.Cos(phase) * going, breath = Mathf.Sin(time * 1.7f);

        Transform hips = rig.Bone("Hips");
        Quaternion tip = Lean();
        Quaternion pelvis = Quaternion.Slerp(Quaternion.identity, tip, 0.5f) * Quaternion.Euler(2f * walking + 30f * crouch, 7f * swing, 2.5f * weight);
        // The hips are over the foot that carries the weight, highest when that leg is straight.
        Vector3 middle = rig.RestPosition("Hips") + new Vector3(0.018f * weight, -0.012f * going * (1f - Mathf.Cos(phase * 2f)) - 0.004f * breath, 0f);
        legs.Step(stride, Cycle, walking, sitting == 0f);
        middle.y -= legs.Drop(middle, pelvis, walking) * (1f - sitting);
        middle.y -= 0.4f * crouch;
        hips.position = rig.transform.TransformPoint(middle);
        rig.Turn("Hips", pelvis);
        Quaternion chest = tip * Quaternion.Euler((running ? 12f : 3f) * walking + 5f * sitting + 55f * crouch + breath, -9f * swing, 0f);
        rig.Turn("Spine", Quaternion.Slerp(pelvis, chest, 0.35f));
        rig.Turn("Spine1", Quaternion.Slerp(pelvis, chest, 0.7f));
        rig.Turn("Spine2", chest);

        // Look around, or at the player when they are close.
        Quaternion look = Quaternion.Euler(3f * Mathf.Sin(time * 0.6f), 22f * Mathf.PerlinNoise1D(time * 0.25f) - 11f, 0f);
        if (player != null)
        {
            Vector3 toPlayer = Quaternion.Inverse(transform.rotation) * (player.position - transform.position);
            if (toPlayer.magnitude < 4.5f && toPlayer.z > -0.6f) look = Quaternion.Euler(0f, Mathf.Clamp(Heading(toPlayer), -62f, 62f), 0f);
        }
        lookTurn = Quaternion.Slerp(lookTurn, look, 1f - Mathf.Exp(-4f * Time.deltaTime));
        rig.Turn("Neck", Quaternion.Slerp(chest, lookTurn, 0.5f));
        rig.Turn("Head", lookTurn);

        float front = Mathf.Max(sitting, holding); // Both hands in front.
        bool close = Camera.main == null || Vector3.Distance(Camera.main.transform.position, transform.position) < 14f; // Nobody sees fingers from afar.
        for (int i = 0; i < 2; i++)
        {
            string side = i == 0 ? "L" : "R";
            float sign = i == 0 ? 1f : -1f, leg = phase + (i == 0 ? 0f : Mathf.PI);

            Quaternion upper = Quaternion.Euler(-86f, -5f * sign, 0f);
            legs.Pose(i, upper, upper * Quaternion.Euler(84f, 0f, 0f), sitting);

            // Arms hang down from the T-pose and swing against the legs. Seated, they rest on the counter, and later they carry the bowl.
            float back = 24f * Mathf.Sin(leg) * walking * (1f - front);
            Quaternion arm = chest * Quaternion.Euler(Mathf.Lerp(back, -34f, front), 0f, 0f) * Quaternion.Euler(0f, 0f, sign * (74f + breath));
            Quaternion elbow = Quaternion.Euler(Mathf.Lerp(back * 1.15f - 7f - 8f * walking, -88f, front), 0f, 0f) * Quaternion.Euler(0f, 0f, sign * 80f);
            elbow = Quaternion.Slerp(elbow, Quaternion.Euler(0f, sign * 24f, 0f) * elbow, front);
            rig.Turn("Shoulder." + side, chest * Quaternion.Euler(0f, 0f, sign * 6f));
            rig.Turn("Arm." + side, arm);
            rig.Turn("ForeArm." + side, elbow);
            rig.Turn("Hand." + side, elbow);
            if (close) rig.Curl(side, elbow, 0.42f);
        }
        if (rising < 1f) Rise();
    }
}
