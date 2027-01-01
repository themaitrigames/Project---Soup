using System;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// The player's arms and hands in front of the camera, and everything they do: carrying the
/// bucket, picking, cutting, cooking and serving. They hold one thing at a time. Attack or Interact uses whatever is in the
/// middle of the view, or hits the villager there. Throw throws what they hold.
/// </summary>
public class FirstPersonHands : MonoBehaviour
{
    public const float Reach = 2.6f;
    const float RipeEnough = 0.45f;
    const float HitReach = 1.8f, HitPush = 2.6f, ThrowSpeed = 14f;
    const float WristBend = 20f; // As far as the wrist bends with the knife. Beyond that the elbow moves.

    [SerializeField] FirstPersonPlayer player;
    [SerializeField] InputActionAsset actions;
    [SerializeField] CharacterLibrary library;
    [SerializeField] PlayerHud hud;
    [SerializeField] Mesh sleeves, hands;
    [SerializeField] Color skin = new Color(0.96f, 0.68f, 0.55f);
    [Tooltip("Where the body stands below the camera.")]
    [SerializeField] Vector3 bodyOffset = new Vector3(0f, -1.60f, -0.02f);

    [Header("Where things are held, from the eyes")]
    [SerializeField] Vector3 bucketPlace = new Vector3(0f, -0.40f, 0.60f);
    [SerializeField] Vector3 bucketTilt = new Vector3(-18f, 0f, 0f);
    [SerializeField] Vector3 bowlPlace = new Vector3(0.02f, -0.24f, 0.50f), knifePlace = new Vector3(0.205f, -0.162f, 0.548f), knifeTilt = new Vector3(60f, 163f, 0f);

    [Header("The knife inside the hand. The hand does not move")]
    [Tooltip("In metres: X sideways, Y towards the back of the blade, Z towards the end of the handle.")]
    [SerializeField] Vector3 knifeInHandPosition;
    [Tooltip("In degrees, around the middle of the handle.")]
    [SerializeField] Vector3 knifeInHandRotation;

    enum Phase { None, Out, Hold, Back }

    // A hand or a held thing, in the space of the body.
    struct Pose
    {
        public Vector3 position;
        public Quaternion turn;

        public static Pose Lerp(Pose a, Pose b, float t) => new Pose { position = Vector3.LerpUnclamped(a.position, b.position, t), turn = Quaternion.Slerp(a.turn, b.turn, t) };
    }

    class Arm
    {
        public string side;
        public float sign, across, raised, attached; // How much the hand is on the thing it holds.
        public Grip grip;
        public Pose onThing;
        public readonly float[] bends = new float[15], speeds = new float[15], relaxed = new float[15];
    }

    readonly Arm left = new Arm { side = "L", sign = -1f }, right = new Arm { side = "R", sign = 1f };
    CharacterRig rig;
    InputAction attack, interact, toss;
    Spring lag; // The hands trail behind the view, and get kicked when they do something.
    Vector3 reachPoint, takenFrom;
    Quaternion takenTurn, chopTurn;
    Action atReach;
    string reachSide = "R";
    Phase phase;
    float clock, reach, taken, takenSize, pressed = -1f;
    bool chopping, swinging, moving; // Swinging: to hit or throw.
    // Moving: the held thing goes along with the hand that reaches.
    SoupMenu menu;

    /// <summary>What the player has, in $.</summary>
    public int Money { get; private set; }

    /// <summary>The bowl in the right hand, empty or with soup, if any.</summary>
    public SoupBowl Bowl { get; private set; }

    /// <summary>The vegetable in the right hand, if any.</summary>
    public Vegetable Item { get; private set; }

    /// <summary>The bucket in the left hand, if any.</summary>
    public Bucket Bucket { get; private set; }

    /// <summary>The knife in the right hand, if any.</summary>
    public Knife Knife { get; private set; }

    public bool IsEmpty => Bowl == null && Item == null && Bucket == null && Knife == null;

    bool Busy => phase != Phase.None;

    Transform Thing => Bowl != null ? Bowl.transform : Item != null ? Item.transform : Bucket != null ? Bucket.transform : Knife != null ? Knife.transform : null;

    void Start()
    {
        attack = actions.FindAction("Player/Attack", true);
        interact = actions.FindAction("Player/Interact", true);
        toss = actions.FindAction("Player/Throw", true);
        menu = FindAnyObjectByType<SoupMenu>();
        rig = library.CreateArms(0, sleeves, hands, skin, transform);
        rig.transform.localPosition = bodyOffset;
        var body = rig.GetComponentInChildren<SkinnedMeshRenderer>();
        body.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        body.updateWhenOffscreen = true;
    }

    void Update()
    {
        bool possible = false, water = false; // Water: to fill the water bucket or empty it.
        string hint = null;
        IUsable thing = null;
        Vegetable vegetable = null;
        Villager villager = null;
        RaycastHit ground = default;
        if (!Busy) Look(out vegetable, out thing, out villager);
        Outline(vegetable, thing);
        if (!Busy && Bucket != null)
        {
            if (Bucket is WaterBucket && villager == null && (thing is River || thing is SoupPot)) hint = thing.Hint(this, out water);
            possible = water || villager == null && FindGround(out ground);
        }
        else if (!Busy)
        {
            if (vegetable != null)
            {
                bool ripe = vegetable.Ripeness >= RipeEnough;
                possible = IsEmpty && ripe;
                hint = !ripe ? "Not ripe yet" : possible ? $"Pick the {vegetable.Kind.ToString().ToLowerInvariant()}" : "Your hands are full";
            }
            else if (thing != null) hint = thing.Hint(this, out possible);
        }
        bool hit = !possible && villager != null;
        hud.ShowAim(possible || hit, hint, possible && (Bucket == null || water));
        if (!Busy) hud.ShowPot(thing as SoupPot);
        if (!Busy && !IsEmpty && toss.WasPressedThisFrame())
        {
            Swing(transform.position + transform.forward, Throw);
            return;
        }

        // A press while the hands are still busy counts as soon as they are done.
        bool press = attack.WasPressedThisFrame() || interact.WasPressedThisFrame();
        if (press && Busy) pressed = Time.time;
        if (!(possible || hit) || !(press || Time.time - pressed < 0.3f)) return;
        pressed = -1f;
        if (hit) Swing(transform.position + transform.forward * 1.1f, () => Hit(villager));
        else if (water) thing.Use(this);
        else if (Bucket != null) PutBucket(ground);
        else if (vegetable != null) ReachFor(vegetable.transform.position, () => Pick(vegetable));
        else thing.Use(this);
    }

    // Draws a line around the item the player looks at. Tables and customers are not items.
    void Outline(Vegetable vegetable, IUsable thing)
    {
        if (vegetable != null) vegetable.MakeShape();
        else if (thing is Bucket bucket && IsEmpty) vegetable = bucket.Aimed(this); // The one that would be taken.
        OutlineFeature.Hovered = vegetable != null ? vegetable.transform : thing is Component item and not Worktop and not WindowShelf and not StorageRack and not River and not Customer ? item.transform : null;
    }

    void OnDisable() => OutlineFeature.Hovered = null;

    // What the player looks at: a vegetable, something else that can be used, or a villager close enough to hit.
    void Look(out Vegetable vegetable, out IUsable thing, out Villager villager)
    {
        villager = null;
        vegetable = null;
        thing = null;
        var ray = new Ray(transform.position, transform.forward);

        // Customers are on the Ignore Raycast layer, so look at all layers but the player's own.
        int layers = Physics.AllLayers & ~(1 << player.gameObject.layer);
        bool found = Physics.Raycast(ray, out RaycastHit hit, Reach, layers, QueryTriggerInteraction.Ignore);
        if (found)
        {
            if (IsPickable(hit, out vegetable)) return;
            thing = hit.collider.GetComponentInParent<IUsable>();
            // Something that lies there does not keep the player from putting another one next to it.
            // A ray that starts inside of a collider does not hit it, so this one goes on to what is behind.
            RaycastHit behind = hit;
            for (int i = 0; i < 8 && Item != null && (thing is Vegetable || thing is Knife); i++)
            {
                if (!Physics.Raycast(behind.point + ray.direction * 0.002f, ray.direction, out behind, Reach, layers, QueryTriggerInteraction.Ignore)) break;
                thing = behind.collider.GetComponentInParent<IUsable>();
            }
            if (Bowl != null && thing is SoupBowl stored && stored.GetComponentInParent<StorageRack>() is { } rack) thing = rack;
            else if (Bowl != null && thing is SoupBowl && Physics.Raycast(hit.collider.bounds.center, Vector3.down, out behind, 0.3f, layers, QueryTriggerInteraction.Ignore))
                thing = behind.collider.GetComponentInParent<IUsable>();
            if (hit.distance < HitReach) villager = hit.collider.GetComponentInParent<Villager>();
            if (thing != null || villager != null) return;
        }
        // Small ones are hard to hit exactly, so also take one right next to the dot.
        if (Physics.SphereCast(ray, 0.07f, out hit, Reach, layers)) IsPickable(hit, out vegetable);
    }

    // Somewhere flat to put the bucket down, not right under the player's feet and not where something else is.
    bool FindGround(out RaycastHit hit)
    {
        int layers = Physics.AllLayers & ~(1 << player.gameObject.layer);
        if (!Physics.Raycast(transform.position, transform.forward, out hit, Reach, layers, QueryTriggerInteraction.Ignore)) return false;
        Vector3 away = hit.point - player.transform.position;
        away.y = 0f;
        return hit.normal.y > 0.7f && away.magnitude > 0.55f && hit.collider.GetComponentInParent<IUsable>() is null or Worktop && Placing.IsFree(hit.point, BucketTurn(hit), Bucket.Top, 0.3f, 0.05f);
    }

    static bool IsPickable(RaycastHit hit, out Vegetable vegetable)
    {
        if (hit.collider.TryGetComponent(out vegetable) && !vegetable.IsPicked) return true;
        vegetable = null;
        return false;
    }

    // ---------------------------------------------------------------- Actions

    /// <summary>Stretches a hand out to a point and does something when it gets there.</summary>
    public void ReachFor(Vector3 point, Action whenThere, string side = "R")
    {
        reachSide = side;
        reachPoint = point;
        atReach = whenThere;
        phase = Phase.Out;
        clock = 0f;
        chopping = swinging = false;
        moving = side == "R" ? !IsEmpty : Bucket != null;
    }

    /// <summary>Brings the knife down on a point, with the blade pointing along "way".</summary>
    public void Chop(Vector3 point, Vector3 way, Action whenThere)
    {
        chopTurn = Quaternion.LookRotation(-way);
        ReachFor(point - chopTurn * Knife.Edge, () =>
        {
            whenThere();
            GameSounds.Play(Sound.Chop);
            player.Nudge(9f);
        });
        chopping = true;
    }

    // Quickly, with whatever is in the hands.
    void Swing(Vector3 point, Action whenThere)
    {
        ReachFor(point, whenThere, Bucket != null ? "L" : "R");
        swinging = true;
    }

    void Hit(Villager villager)
    {
        if (villager == null) return;
        Vector3 way = transform.forward;
        way.y = 0f;
        villager.Fall(transform.position + transform.forward * 1.1f, way.normalized * HitPush + Vector3.up);
        GameSounds.Play(Sound.Hit);
        Kick(new Vector3(0f, 0.2f, -0.5f), 10f);
    }

    // To where the player looks, in an arc.
    void Throw()
    {
        Transform thing = Thing;
        Vector3 eye = transform.position, way = transform.forward, velocity = way * ThrowSpeed + Vector3.up * 1.5f;
        int layers = Physics.AllLayers & ~(1 << player.gameObject.layer);
        if (Physics.Raycast(eye, thing.position - eye, out RaycastHit wall, Vector3.Distance(eye, thing.position) + 0.1f, layers, QueryTriggerInteraction.Ignore))
            thing.position = Vector3.MoveTowards(wall.point, eye, 0.25f);
        if (Physics.Raycast(eye, way, out RaycastHit target, 25f, layers, QueryTriggerInteraction.Ignore))
        {
            Vector3 path = target.point - thing.position;
            float time = Mathf.Max(path.magnitude, 0.5f) / ThrowSpeed;
            velocity = path / time - Physics.gravity * (0.5f * time);
        }
        Bowl = null;
        Item = null;
        Bucket = null;
        Knife = null;
        Thrown.Throw(thing.GetComponent<IThrowable>(), velocity, transform.right * 9f);
        GameSounds.Play(Sound.Throw, 0.5f);
        player.Nudge(8f);
    }

    void Pick(Vegetable vegetable)
    {
        vegetable.Pick(transform.position - vegetable.transform.position);
        TakeItem(vegetable);
        GameSounds.Play(Sound.Pick);
        player.Nudge(-5f, 4f);
    }

    public void TakeItem(Vegetable vegetable)
    {
        vegetable.GetComponent<Collider>().enabled = false;
        Item = vegetable;
        Take(vegetable.transform, null, vegetable.Length > 0f ? Grip.Rod(rig, "R", vegetable.Radius) : Grip.Ball(rig, "R", vegetable.Radius));
    }

    public void TakeKnife(Knife knife)
    {
        Knife = knife;
        knife.Lift();
        Take(knife.transform, null, Grip.Handle(rig, "R", Knife.Handle + Vector3.forward * 0.025f, new Vector2(0.015f, 0.0175f)));
    }

    public void PutKnife()
    {
        GameSounds.Play(Sound.Place, 0.6f);
        Knife.PutBack();
        Knife = null;
    }

    /// <summary>Whether the right hand has this, cut or ground and ready to cook.</summary>
    public bool Holds(Ingredient kind) => Item != null && Item.IsReady && Item.Kind == kind;

    /// <summary>Hands over what is in the right hand.</summary>
    public Vegetable GiveItem()
    {
        Vegetable item = Item;
        Item = null;
        return item;
    }

    public void TakeBucket(Bucket bucket)
    {
        Bucket = bucket;
        bucket.Lift();
        var fingers = new Vector3(0.35f, 0f, 0.94f);
        Take(bucket.transform, Grip.Tub(rig, "L", Bucket.Bottom, Bucket.Top, Bucket.Rim, 0.11f, 0.35f, fingers), Grip.Tub(rig, "R", Bucket.Bottom, Bucket.Top, Bucket.Rim, 0.11f, 0.35f, fingers));
        player.Nudge(12f);
    }

    Quaternion BucketTurn(RaycastHit ground) => Quaternion.FromToRotation(Vector3.up, ground.normal) * Quaternion.Euler(0f, transform.eulerAngles.y, 0f);

    void PutBucket(RaycastHit ground)
    {
        Quaternion turn = BucketTurn(ground);
        ReachFor(ground.point + Vector3.up * 0.2f, () =>
        {
            Bucket.PutDown(ground.point, turn);
            Bucket = null;
            GameSounds.Play(Sound.Place);
            player.Nudge(14f);
        }, "L");
    }

    // From here on the thing moves into the hand.
    void Take(Transform thing, Grip inLeft, Grip inRight)
    {
        left.grip = inLeft;
        right.grip = inRight;
        taken = 0f;
        takenFrom = thing.position;
        takenTurn = thing.rotation;
        takenSize = thing.localScale.x;
        Thrown.Catch(thing.gameObject);
    }

    public void TakeBowl(SoupBowl bowl, float size = 1f)
    {
        Bowl = bowl;
        var fingers = new Vector3(0.45f, 0f, 0.89f); // With room for the cap.
        Take(bowl.transform, Grip.Tub(rig, "L", 0.08f, 0.121f, 0.1f, 0.04f, 0.6f, fingers), Grip.Tub(rig, "R", 0.08f, 0.121f, 0.1f, 0.04f, 0.6f, fingers));
        takenSize = size;
    }

    public SoupBowl GiveBowl()
    {
        SoupBowl bowl = Bowl;
        Bowl = null;
        return bowl;
    }

    /// <summary>Pushes the hands, in metres per second, and the view with them. They spring back.</summary>
    public void Kick(Vector3 push, float nudge = 0f)
    {
        lag.velocity += push;
        player.Nudge(nudge);
    }

    public void Earn(int price, int tip)
    {
        Money += price + tip;
        menu.AddXp(SoupMenu.SoupXp);
        hud.ShowMoney(Money, price + tip, menu);
        GameSounds.Play(Sound.Coins);
    }

    public void Pay(int price)
    {
        Money -= price;
        GameSounds.Play(Sound.Coins);
        hud.SetMoney(Money);
    }

    // ---------------------------------------------------------------- Posing

    void LateUpdate()
    {
        Reaching();
        Vector2 turning = Vector2.ClampMagnitude(player.TurnSpeed, 220f);
        lag.Follow(new Vector3(-turning.x, -turning.y, 0f) * 0.00022f, 190f, 15f, Time.deltaTime);

        taken = Mathf.MoveTowards(taken, 1f, Time.deltaTime / 0.3f);
        Transform thing = Thing;
        if (thing != null)
        {
            Pose pose = PoseThing();
            Pose shown = pose;
            if (Knife != null)
            {
                InHand(Mathf.SmoothStep(0f, 1f, taken), out Vector3 shift, out Quaternion turn);
                shown = new Pose { position = pose.position + pose.turn * shift, turn = pose.turn * turn };
            }
            thing.SetPositionAndRotation(rig.transform.TransformPoint(shown.position), rig.transform.rotation * shown.turn);
            if (Bowl != null) thing.localScale = Vector3.one * Mathf.Lerp(takenSize, 1f, taken);
            if (Item != null) thing.localScale = Vector3.MoveTowards(thing.localScale, Item.Size, Time.deltaTime * 2f); // They are a little smaller in the bucket.
            Attach(left, pose);
            Attach(right, pose);
        }
        PoseArm(left, thing != null && left.grip != null);
        PoseArm(right, thing != null);
    }

    // Winds up, reaches out, does it, holds on for a moment and swings back.
    void Reaching()
    {
        if (phase == Phase.None) return;
        clock += Time.deltaTime;
        float t = clock / (phase == Phase.Out ? chopping || swinging ? 0.17f : 0.22f : phase == Phase.Hold ? 0.045f : chopping ? 0.2f : 0.32f);
        if (phase == Phase.Out) reach = t >= 1f ? 1f : chopping || swinging ? Ease.Hit(t) : Ease.Windup(t);
        else if (phase == Phase.Back) reach = t >= 1f ? 0f : 1f - Ease.Settle(t);
        if (t < 1f) return;

        clock = 0f;
        phase = phase == Phase.Back ? Phase.None : phase + 1;
        if (phase != Phase.Hold) return;
        Action action = atReach;
        atReach = null;
        action();
        lag.velocity += new Vector3(0f, -0.35f, -0.25f);
    }

    Vector3 Local(Vector3 point) => rig.transform.InverseTransformPoint(point);

    // As far as a hand may go, from the eyes.
    Vector3 InReach(Vector3 point) => -bodyOffset + Vector3.ClampMagnitude(point + bodyOffset, 1.2f);

    Vector3 Step(float sign)
    {
        float pace = Mathf.Min(player.Pace, 1.6f), step = player.Distance * 2.1f + (sign > 0f ? Mathf.PI : 0f);
        return new Vector3(0.012f * Mathf.Cos(step), 0.02f * Mathf.Abs(Mathf.Sin(step)), 0.05f * Mathf.Sin(step)) * pace + Vector3.up * (0.004f * Mathf.Sin(Time.time * 1.6f + sign));
    }

    // How the knife is shifted and turned inside the hand.
    void InHand(float amount, out Vector3 shift, out Quaternion turn)
    {
        turn = Quaternion.Slerp(Quaternion.identity, Quaternion.Euler(knifeInHandRotation), amount);
        shift = knifeInHandPosition * amount + Knife.Handle - turn * Knife.Handle;
    }

    // Where the held thing is. The hands follow it.
    Pose PoseThing()
    {
        Vector3 eye = -bodyOffset;
        Quaternion level = Quaternion.Inverse(rig.transform.rotation) * Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
        Pose pose;
        if (Bowl != null) pose = new Pose { position = eye + bowlPlace, turn = level }; // So nothing spills.
        else if (Bucket != null) pose = new Pose { position = eye + bucketPlace, turn = Quaternion.Slerp(Quaternion.identity, level, 0.5f) * Quaternion.Euler(bucketTilt) };
        else if (Knife != null)
        {
            Quaternion turn = Quaternion.Euler(knifeTilt);
            pose = new Pose { position = eye + knifePlace - turn * Knife.Handle, turn = turn };
        }
        else
        {
            // In the open palm.
            Quaternion hand = TurnTo(new Vector3(-0.45f, 0.18f, 0.87f).normalized, new Vector3(0.86f, -0.36f, 0.35f).normalized, 1f);
            pose = new Pose { position = eye + new Vector3(0.225f, -0.26f, 0.46f) + hand * right.grip.place, turn = hand * right.grip.turn };
        }
        pose.position += lag.value + (left.grip != null ? (Step(1f) + Step(-1f)) * 0.5f : Step(1f));
        pose.turn = Sway(Bowl != null ? 0.4f : 1f) * pose.turn;

        if (taken < 1f)
        {
            var from = new Pose { position = Local(takenFrom), turn = Quaternion.Inverse(rig.transform.rotation) * takenTurn };
            pose = Pose.Lerp(from, pose, Ease.Settle(taken));
        }
        if (!moving) return pose;
        var to = new Pose { position = chopping ? Local(reachPoint) : InReach(Local(reachPoint)), turn = chopping ? Quaternion.Inverse(rig.transform.rotation) * chopTurn : level };
        if (Item != null || Knife != null && !chopping) to.turn = pose.turn;
        if (chopping && Knife != null)
        {
            // The blade itself has to hit the spot, however it lies in the hand.
            InHand(1f, out Vector3 shift, out Quaternion turn);
            to.turn *= Quaternion.Inverse(turn);
            to.position -= to.turn * shift;
        }
        pose = Pose.Lerp(pose, to, reach);
        if (chopping) pose.position.y += 0.13f * Mathf.Sin(Mathf.Clamp01(reach) * Mathf.PI) + 0.5f * Mathf.Max(0f, -reach); // Up first, then down.
        return pose;
    }

    // Things tilt when the view turns.
    Quaternion Sway(float amount) => Quaternion.Euler(-160f * amount * lag.value.y, 160f * amount * lag.value.x, -220f * amount * lag.value.x);

    static void Attach(Arm arm, Pose thing)
    {
        if (arm.grip == null) return;
        Quaternion hand = thing.turn * Quaternion.Inverse(arm.grip.turn);
        arm.onThing = new Pose { position = thing.position - hand * arm.grip.place, turn = hand };
    }

    // Everything here is in the space of the body, which moves with the camera.
    void PoseArm(Arm arm, bool holds)
    {
        string side = arm.side;
        float sign = arm.sign;
        bool reaches = Busy && !moving && (side == reachSide || reachSide == "L" && Bowl == null); // Both hands go for the bucket.
        float stretch = reaches ? reach : 0f;

        // The empty hand.
        Vector3 eye = -bodyOffset;
        Vector3 hand = eye + new Vector3(sign * 0.255f, -0.305f, 0.41f) + lag.value + Step(sign);
        Vector3 fingers = new Vector3(-sign * 0.20f, 0.12f, 0.97f).normalized, back = new Vector3(sign * 0.62f, 0.78f, -0.05f).normalized;
        if (reaches)
        {
            Vector3 way = (Local(reachPoint) - eye).normalized, target = InReach(Local(reachPoint)) - way * 0.12f;
            if (side != reachSide || Bucket != null) target += Vector3.right * (sign * 0.14f);
            hand = Vector3.LerpUnclamped(hand, target, stretch);
            fingers = Vector3.Slerp(fingers, way, stretch);
            back = Vector3.Slerp(back, new Vector3(sign * 0.45f, 0.85f, 0f).normalized, stretch);
        }
        var pose = new Pose { position = hand, turn = Sway(1f) * TurnTo(fingers, back, sign) };

        // On the thing it holds. The left hand lets go of the bowl to get a cap.
        bool on = holds && !(reaches && side == "L" && Bowl != null && phase != Phase.Back);
        arm.attached = Mathf.MoveTowards(arm.attached, on ? 1f : 0f, Time.deltaTime * 7f);
        pose = Pose.Lerp(pose, arm.onThing, Mathf.SmoothStep(0f, 1f, arm.attached));
        hand = pose.position;

        // Two-bone arm: the elbow goes down and out. The upper arm gets longer out of view when something is far away.
        Vector3 shoulder = rig.RestPosition("Arm." + side) + new Vector3(0f, -0.03f, 0.05f + 0.16f * Mathf.Max(stretch, moving ? reach : 0f));
        float upper = Vector3.Distance(rig.RestPosition("Arm." + side), rig.RestPosition("ForeArm." + side));
        float lower = Vector3.Distance(rig.RestPosition("ForeArm." + side), rig.RestPosition("Hand." + side));
        Vector3 toHand = hand - shoulder;
        upper += Mathf.Clamp(toHand.magnitude - (upper + lower) * 0.97f, 0f, 1f);
        float distance = Mathf.Clamp(toHand.magnitude, 0.12f, (upper + lower) * 0.995f);
        toHand = toHand.normalized;
        hand = shoulder + toHand * distance;
        float along = (upper * upper - lower * lower + distance * distance) / (2f * distance);
        arm.raised = Mathf.MoveTowards(arm.raised, Knife != null && side == "R" ? 1f : 0f, Time.deltaTime * 5f); // The elbow goes out to the side, in line with the knife hand.
        Vector3 pole = Vector3.ProjectOnPlane(Vector3.Lerp(new Vector3(sign * 0.55f, -1f, -0.1f), new Vector3(sign, -0.3f, 0f), Mathf.SmoothStep(0f, 1f, arm.raised)), toHand).normalized;
        Vector3 elbow = shoulder + toHand * along + pole * Mathf.Sqrt(Mathf.Max(0f, upper * upper - along * along));

        Vector3 palm = pose.turn * Vector3.right * sign, straight = Vector3.RotateTowards(palm, (hand - elbow).normalized, WristBend * Mathf.Deg2Rad, 0f);
        elbow = Vector3.Lerp(elbow, hand - straight * lower, Mathf.SmoothStep(0f, 1f, arm.raised));

        back = pose.turn * Vector3.up;
        rig.Bone("Arm." + side).position = rig.transform.TransformPoint(shoulder);
        rig.Turn("Arm." + side, TurnTo(elbow - shoulder, Vector3.Slerp(Vector3.up, back, 0.3f), sign));
        rig.Bone("ForeArm." + side).position = rig.transform.TransformPoint(elbow);
        rig.Turn("ForeArm." + side, TurnTo(hand - elbow, back, sign));
        rig.Turn("Hand." + side, pose.turn);

        // The fingers snap to what they hold.
        Grip.Relax(arm.relaxed, reaches && swinging && phase != Phase.Back ? 1f : reaches && phase == Phase.Out ? 0.1f : reaches && phase == Phase.Hold ? 0.5f : 0.34f);
        for (int i = 0; i < 15; i++)
        {
            float target = on ? arm.grip.bends[i] : arm.relaxed[i];
            var spring = new Spring { value = Vector3.right * arm.bends[i], velocity = Vector3.right * arm.speeds[i] };
            spring.Follow(Vector3.right * target, 620f, 46f, Time.deltaTime);
            arm.bends[i] = spring.value.x;
            arm.speeds[i] = spring.velocity.x;
        }
        arm.across = Mathf.MoveTowards(arm.across, on ? arm.grip.across : 0f, Time.deltaTime * 120f);
        rig.Bend(side, pose.turn, arm.bends, arm.across);
    }

    // Arms point sideways in the T-pose, backs of the hands up.
    static Quaternion TurnTo(Vector3 direction, Vector3 up, float sign) => Quaternion.LookRotation(direction, up) * Quaternion.Inverse(Quaternion.LookRotation(Vector3.right * sign, Vector3.up));
}
