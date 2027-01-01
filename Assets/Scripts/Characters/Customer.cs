using UnityEngine;

/// <summary>
/// A villager who walks to the soup shop, stands at the serving window and waits for the soup they want. When they get it, packed
/// with a cap, they pay and carry it home. When it takes too long they go home hungry, and when they are knocked over too.
/// </summary>
public class Customer : Villager, IUsable
{
    enum State { Coming, Waiting, Taking, Leaving }

    const float TakeTime = 0.4f, StayTime = 0.7f; // They hold the bowl for a moment before they go.
    const int QuickTip = 3; // For soup served in the first third of the wait.

    static readonly int BaseMap = Shader.PropertyToID("_BaseMap");

    Transform bubble;
    Vector3[] route;
    Transform spot;
    State state;
    int next;
    float patience, timer, lane, pop;
    Vector3 takenFrom, bubbleSize;
    SoupBowl bowl;

    public Transform Spot => spot;

    /// <summary>The soup they want. They take no other.</summary>
    public SoupRecipe Order { get; private set; }

    public bool IsWaiting => state == State.Waiting;

    /// <summary>Called when the villager does not need the spot at the window any more.</summary>
    public System.Action<Customer> left;

    public void Begin(CharacterRig body, Vector3[] path, Transform place, GameObject bubblePrefab, SoupRecipe order, Transform lookAt, float waitTime, System.Random random)
    {
        Setup(body, lookAt, random);
        route = path;
        spot = place;
        patience = waitTime;
        lane = Mathf.Lerp(-0.6f, 0.6f, (float)random.NextDouble());
        bubble = Instantiate(bubblePrefab, transform).transform;
        bubbleSize = bubble.localScale;
        Order = order;
        var picture = new MaterialPropertyBlock();
        picture.SetTexture(BaseMap, order.bubble);
        bubble.GetComponent<Renderer>().SetPropertyBlock(picture);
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
                if (next < route.Length ? WalkTo(Offset(next)) : WalkTo(spot.position, true)) next++;
                if (next > route.Length) Enter(State.Waiting);
                break;
            case State.Waiting:
                Stand();
                if (timer > patience) Leave();
                break;
            case State.Taking:
                Stand();
                if (timer > StayTime) Leave();
                break;
            case State.Leaving:
                if (WalkTo(Offset(next))) next--;
                if (next >= 0) break;
                GiveUpSpot();
                Destroy(gameObject);
                return;
        }
        pop = Mathf.MoveTowards(pop, state == State.Waiting ? 1f : 0f, Time.deltaTime / 0.35f);
        bubble.gameObject.SetActive(pop > 0f);
        bubble.localScale = bubbleSize * Mathf.Max(0f, Ease.Overshoot(pop));
        Face();
    }

    void GiveUpSpot()
    {
        left?.Invoke(this);
        left = null;
    }

    // Drops the soup.
    protected override void Fallen()
    {
        GiveUpSpot();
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
        possible = state == State.Waiting && hands.Bowl != null && hands.Bowl.IsPacked && hands.Bowl.Soup == Order;
        if (state != State.Waiting) return null;
        return possible ? $"Serve {Order.title}" : $"Wants {Order.title}, packed";
    }

    public void Use(FirstPersonHands hands) => hands.ReachFor(spot.TransformPoint(BowlPlace), () =>
    {
        if (state == State.Waiting && hands.Bowl != null && hands.Bowl.Soup == Order) Take(hands.GiveBowl(), hands);
    });

    /// <summary>Takes a packed bowl, from the player's hands or from the shelf, and pays the player.</summary>
    public void Take(SoupBowl packed, FirstPersonHands seller)
    {
        bowl = packed;
        bowl.Hold();
        bowl.transform.SetParent(transform, true);
        takenFrom = bowl.transform.position;
        seller.Earn(bowl.Soup.price, timer < patience / 3f ? QuickTip : 0);
        Enter(State.Taking);
    }

    static readonly Vector3 BowlPlace = new Vector3(0f, 1.05f, 0.45f); // Over the shelf of the serving window.

    void Enter(State newState)
    {
        state = newState;
        timer = 0f;
    }

    // Everyone keeps to a line of their own on the path.
    Vector3 Offset(int i)
    {
        Vector3 along = route[Mathf.Min(i + 1, route.Length - 1)] - route[Mathf.Max(i - 1, 0)];
        return route[i] + Vector3.Cross(Vector3.up, along).normalized * (i == 0 ? 0f : lane);
    }

    // Faces the window.
    void Stand()
    {
        Stop();
        turn = spot.eulerAngles.y;
    }

    void Leave()
    {
        next = route.Length - 1;
        Enter(State.Leaving);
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
