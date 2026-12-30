using UnityEngine;

/// <summary>
/// A villager who walks to the soup shop, sits down on a stool and waits for soup. When it is served they pay,
/// eat it and go home. When it takes too long they go home hungry.
/// Walking, sitting and looking around are all animated here.
/// </summary>
public class Customer : MonoBehaviour, IUsable
{
    enum State { Coming, SittingDown, Waiting, Eating, StandingUp, Leaving }

    const float SitTime = 0.7f, StepHeight = 0.6f, EatTime = 7f;
    const int QuickTip = 3; // For soup served in the first third of the wait.

    CharacterRig rig;
    Transform bubble, player;
    Vector3[] route;
    Transform seat;
    State state;
    int next;
    float speed, patience, stride, walking, sitting, timer, lane, mood, turn;
    Vector3 standing;
    Quaternion lookTurn = Quaternion.identity;
    SoupBowl bowl;

    public Transform Seat => seat;

    /// <summary>Called when the villager is back home.</summary>
    public System.Action<Customer> left;

    public void Begin(CharacterRig body, Vector3[] path, Transform stool, GameObject bubblePrefab, Transform lookAt, float waitTime, System.Random random)
    {
        rig = body;
        route = path;
        seat = stool;
        player = lookAt;
        patience = waitTime;
        speed = Mathf.Lerp(1.25f, 1.7f, (float)random.NextDouble());
        lane = Mathf.Lerp(-0.6f, 0.6f, (float)random.NextDouble());
        mood = (float)random.NextDouble() * 10f;
        bubble = Instantiate(bubblePrefab, transform).transform;
        bubble.gameObject.SetActive(false);
        transform.position = OnGround(route[0]);
        turn = Heading(route[1] - route[0]);
        next = 1;
    }

    void Update()
    {
        timer += Time.deltaTime;
        switch (state)
        {
            case State.Coming:
                if (WalkTo(next < route.Length ? Offset(next) : InFrontOfSeat())) next++;
                if (next > route.Length) Enter(State.SittingDown);
                break;
            case State.SittingDown:
                Sit(timer / SitTime);
                if (timer > SitTime) Enter(State.Waiting);
                break;
            case State.Waiting:
                Sit(1f);
                if (timer > patience) Enter(State.StandingUp);
                break;
            case State.Eating:
                Sit(1f);
                bowl.Fill = 1f - timer / EatTime;
                if (timer < EatTime) break;
                Destroy(bowl.gameObject);
                Enter(State.StandingUp);
                break;
            case State.StandingUp:
                Sit(1f - timer / SitTime);
                if (timer < SitTime) break;
                next = route.Length - 1;
                Enter(State.Leaving);
                break;
            case State.Leaving:
                if (WalkTo(Offset(next))) next--;
                if (next >= 0) break;
                left?.Invoke(this);
                Destroy(gameObject);
                return;
        }
        bubble.gameObject.SetActive(state == State.Waiting);
        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.Euler(0f, turn, 0f), 1f - Mathf.Exp(-7f * Time.deltaTime));
    }

    public string Hint(FirstPersonHands hands, out bool possible)
    {
        possible = state == State.Waiting && hands.Bowl != null;
        if (state != State.Waiting) return null;
        return possible ? $"Serve {hands.Bowl.Soup.title}" : "Wants a bowl of soup";
    }

    public void Use(FirstPersonHands hands) => hands.ReachFor(seat.TransformPoint(BowlPlace), () =>
    {
        if (state != State.Waiting || hands.Bowl == null) return;
        bowl = hands.GiveBowl();
        bowl.transform.SetPositionAndRotation(seat.TransformPoint(BowlPlace), seat.rotation);
        hands.Earn(bowl.Soup.price, timer < patience / 3f ? QuickTip : 0);
        Enter(State.Eating);
    });

    static readonly Vector3 BowlPlace = new Vector3(0f, 0.51f, 0.66f); // On the counter in front of the stool.

    void Enter(State newState)
    {
        state = newState;
        timer = 0f;
        if (newState == State.SittingDown) standing = transform.position;
    }

    // Everyone keeps to a line of their own on the path.
    Vector3 Offset(int i)
    {
        Vector3 along = route[Mathf.Min(i + 1, route.Length - 1)] - route[Mathf.Max(i - 1, 0)];
        return route[i] + Vector3.Cross(Vector3.up, along).normalized * (i == 0 ? 0f : lane);
    }

    Vector3 InFrontOfSeat() => seat.position - seat.forward * 0.42f;

    // Returns true on arrival.
    bool WalkTo(Vector3 target)
    {
        Vector3 way = target - transform.position;
        way.y = 0f;
        bool blocked = player != null && Vector3.Distance(player.position, transform.position) < 1.1f && Vector3.Dot(player.position - transform.position, way) > 0f;
        walking = Mathf.MoveTowards(walking, blocked ? 0f : 1f, Time.deltaTime * 4f);
        if (way.magnitude > 0.05f) turn = Heading(way);
        float step = speed * walking * Time.deltaTime;
        stride += step;
        Vector3 position = OnGround(transform.position + Vector3.ClampMagnitude(way, step));
        position.y = Mathf.Lerp(transform.position.y, position.y, 1f - Mathf.Exp(-14f * Time.deltaTime));
        transform.position = position;
        return way.magnitude < 0.25f;
    }

    void Sit(float amount)
    {
        sitting = Mathf.SmoothStep(0f, 1f, amount);
        walking = Mathf.MoveTowards(walking, 0f, Time.deltaTime * 4f);
        turn = seat.eulerAngles.y;
        Vector3 onSeat = seat.position + Vector3.up * (0.1f - rig.HipHeight) - seat.forward * 0.04f;
        transform.position = Vector3.Lerp(standing, onSeat, sitting);
    }

    static float Heading(Vector3 direction) => Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;

    static Vector3 OnGround(Vector3 position)
    {
        if (Physics.Raycast(position + Vector3.up * (StepHeight + 1f), Vector3.down, out RaycastHit hit, 12f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) position.y = hit.point.y;
        return position;
    }

    // ---------------------------------------------------------------- Animation

    void LateUpdate()
    {
        float time = Time.time + mood, phase = stride / 0.72f * Mathf.PI; // One step is 72 cm.
        float swing = Mathf.Sin(phase) * walking * (1f - sitting), breath = Mathf.Sin(time * 1.7f);

        Transform hips = rig.Bone("Hips");
        hips.position = rig.transform.TransformPoint(rig.RestPosition("Hips") + new Vector3(0f, -0.022f * walking * (1f + Mathf.Cos(phase * 2f)) - 0.004f * breath, 0f));
        Quaternion pelvis = Quaternion.Euler(2f * walking, 6f * swing, 2.5f * swing);
        rig.Turn("Hips", pelvis);
        Quaternion chest = Quaternion.Euler(3f * walking + 5f * sitting + breath, -7f * swing, 0f);
        rig.Turn("Spine", Quaternion.Slerp(pelvis, chest, 0.35f));
        rig.Turn("Spine1", Quaternion.Slerp(pelvis, chest, 0.7f));
        rig.Turn("Spine2", chest);

        // Look around, or at the player when they are close.
        Quaternion look = Quaternion.Euler(3f * Mathf.Sin(time * 0.6f), 22f * Mathf.PerlinNoise1D(time * 0.25f) - 11f, 0f);
        if (player != null)
        {
            Vector3 toPlayer = Quaternion.Inverse(transform.rotation) * (player.position - transform.position);
            if (state == State.Eating) look = Quaternion.Euler(20f + 4f * Mathf.Sin(time * 3.2f), 0f, 0f);
            else if (toPlayer.magnitude < 4.5f && toPlayer.z > -0.6f) look = Quaternion.Euler(0f, Mathf.Clamp(Heading(toPlayer), -62f, 62f), 0f);
        }
        lookTurn = Quaternion.Slerp(lookTurn, look, 1f - Mathf.Exp(-4f * Time.deltaTime));
        rig.Turn("Neck", Quaternion.Slerp(chest, lookTurn, 0.5f));
        rig.Turn("Head", lookTurn);

        for (int i = 0; i < 2; i++)
        {
            string side = i == 0 ? "L" : "R";
            float sign = i == 0 ? 1f : -1f, leg = phase + (i == 0 ? 0f : Mathf.PI);

            // Legs. Negative turns around X swing a leg forward.
            float thigh = Mathf.Lerp(-27f * Mathf.Sin(leg) * walking, -86f, sitting);
            float knee = Mathf.Lerp((8f + 46f * Mathf.Max(0f, Mathf.Cos(leg))) * walking, 84f, sitting);
            Quaternion upper = Quaternion.Euler(thigh, -5f * sign * sitting, 0f), lower = upper * Quaternion.Euler(knee, 0f, 0f);
            rig.Turn("UpLeg." + side, upper);
            rig.Turn("Leg." + side, lower);
            rig.Turn("Foot." + side, Quaternion.Slerp(Quaternion.identity, lower, 0.35f * walking));

            // Arms hang down from the T-pose and swing against the legs. Seated, they rest on the counter.
            float back = 24f * Mathf.Sin(leg) * walking * (1f - sitting);
            Quaternion arm = chest * Quaternion.Euler(Mathf.Lerp(back, -34f, sitting), 0f, 0f) * Quaternion.Euler(0f, 0f, sign * (74f + breath));
            Quaternion elbow = Quaternion.Euler(Mathf.Lerp(back * 1.15f - 7f - 8f * walking, -88f, sitting), 0f, 0f) * Quaternion.Euler(0f, 0f, sign * 80f);
            elbow = Quaternion.Slerp(elbow, Quaternion.Euler(0f, sign * 24f, 0f) * elbow, sitting);
            if (state == State.Eating && side == "R")
            {
                // The right hand goes from the bowl to the mouth and back.
                float spoon = Mathf.SmoothStep(0f, 1f, Mathf.Sin(time * 3.2f) * 0.8f + 0.5f);
                elbow = Quaternion.Slerp(elbow, Quaternion.FromToRotation(Vector3.right, new Vector3(-0.62f, 0.72f, 0.30f)), spoon);
            }
            rig.Turn("Shoulder." + side, chest * Quaternion.Euler(0f, 0f, sign * 6f));
            rig.Turn("Arm." + side, arm);
            rig.Turn("ForeArm." + side, elbow);
            rig.Turn("Hand." + side, elbow);
            rig.Curl(side, elbow, 0.42f);
        }

        if (!bubble.gameObject.activeSelf || Camera.main == null) return;
        bubble.position = rig.Bone("Head").position + Vector3.up * (0.62f + 0.03f * Mathf.Sin(time * 2f));
        bubble.rotation = Quaternion.LookRotation(bubble.position - Camera.main.transform.position);
    }
}
