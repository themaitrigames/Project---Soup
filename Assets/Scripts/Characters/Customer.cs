using UnityEngine;

/// <summary>
/// A villager who walks to the soup shop, sits down on a stool and waits for soup. When they get it, packed
/// with a cap, they pay and carry it home. When it takes too long they go home hungry, and when they are knocked over too.
/// </summary>
public class Customer : Villager, IUsable
{
    enum State { Coming, SittingDown, Waiting, StandingUp, Leaving }

    const float SitTime = 0.7f, TakeTime = 0.4f;
    const int QuickTip = 3; // For soup served in the first third of the wait.

    Transform bubble;
    Vector3[] route;
    Transform seat;
    State state;
    int next;
    float patience, timer, lane, pop;
    Vector3 standing, takenFrom, bubbleSize;
    SoupBowl bowl;

    public Transform Seat => seat;

    /// <summary>Called when the villager does not need the stool any more.</summary>
    public System.Action<Customer> left;

    public void Begin(CharacterRig body, Vector3[] path, Transform stool, GameObject bubblePrefab, Transform lookAt, float waitTime, System.Random random)
    {
        Setup(body, lookAt, random);
        route = path;
        seat = stool;
        patience = waitTime;
        lane = Mathf.Lerp(-0.6f, 0.6f, (float)random.NextDouble());
        bubble = Instantiate(bubblePrefab, transform).transform;
        bubbleSize = bubble.localScale;
        bubble.gameObject.SetActive(false);
        transform.position = OnGround(route[0]);
        turn = Heading(route[1] - route[0]);
        next = 1;
    }

    void Update()
    {
        if (IsDown()) return;
        timer += Time.deltaTime;
        switch (state)
        {
            case State.Coming:
                if (next < route.Length ? WalkTo(Offset(next)) : WalkTo(InFrontOfSeat(), true)) next++;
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
            case State.StandingUp:
                Sit(1f - timer / SitTime);
                if (timer < SitTime) break;
                next = route.Length - 1;
                Enter(State.Leaving);
                break;
            case State.Leaving:
                if (WalkTo(Offset(next))) next--;
                if (next >= 0) break;
                GiveUpSeat();
                Destroy(gameObject);
                return;
        }
        pop = Mathf.MoveTowards(pop, state == State.Waiting ? 1f : 0f, Time.deltaTime / 0.35f);
        bubble.gameObject.SetActive(pop > 0f);
        bubble.localScale = bubbleSize * Mathf.Max(0f, Ease.Overshoot(pop));
        Face();
    }

    void GiveUpSeat()
    {
        left?.Invoke(this);
        left = null;
    }

    // Drops the soup.
    protected override void Fallen()
    {
        GiveUpSeat();
        if (state != State.Leaving) next = state == State.Coming ? Mathf.Max(next - 1, 0) : route.Length - 1;
        Enter(State.Leaving);
        pop = 0f;
        bubble.gameObject.SetActive(false);
        if (bowl == null) return;
        bowl.transform.SetParent(null, true);
        Thrown.Throw(bowl, Vector3.up * 1.5f, Vector3.right * 3f);
        bowl = null;
    }

    // Home, from the closest point of the path.
    protected override void Flee() => next = Mathf.Max(Mathf.Min(next, Nearest(route) - 1), 0);

    public string Hint(FirstPersonHands hands, out bool possible)
    {
        possible = state == State.Waiting && hands.Bowl != null && hands.Bowl.IsPacked;
        if (state != State.Waiting) return null;
        return possible ? $"Serve {hands.Bowl.Soup.title}" : "Wants a packed bowl of soup";
    }

    public void Use(FirstPersonHands hands) => hands.ReachFor(seat.TransformPoint(BowlPlace), () =>
    {
        if (state != State.Waiting || hands.Bowl == null) return;
        bowl = hands.GiveBowl();
        bowl.transform.SetParent(transform, true);
        takenFrom = bowl.transform.position;
        hands.Earn(bowl.Soup.price, timer < patience / 3f ? QuickTip : 0);
        Enter(State.StandingUp);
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

    void Sit(float amount)
    {
        sitting = Mathf.SmoothStep(0f, 1f, amount);
        Stop();
        turn = seat.eulerAngles.y;
        Vector3 onSeat = seat.position + Vector3.up * (0.1f - rig.HipHeight) - seat.forward * 0.04f;
        transform.position = Vector3.Lerp(standing, onSeat, sitting);
    }

    protected override void LateUpdate()
    {
        if (bowl != null) holding = Mathf.MoveTowards(holding, 1f, Time.deltaTime / TakeTime);
        base.LateUpdate();
        if (bowl != null)
        {
            Vector3 hands = (rig.Bone("Hand.L").position + rig.Bone("Hand.R").position) * 0.5f;
            bowl.transform.SetPositionAndRotation(Vector3.LerpUnclamped(takenFrom, hands + transform.forward * 0.08f, Ease.Overshoot(holding)), transform.rotation);
        }

        if (!bubble.gameObject.activeSelf || Camera.main == null) return;
        bubble.position = rig.Bone("Head").position + Vector3.up * (0.62f + 0.03f * Mathf.Sin(Time.time * 2f));
        bubble.rotation = Quaternion.LookRotation(bubble.position - Camera.main.transform.position);
    }
}
