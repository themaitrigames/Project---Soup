using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// The player's arms and hands in front of the camera, and everything they do: picking into the basket,
/// cooking and serving. Attack or Interact uses whatever is in the middle of the view.
/// </summary>
public class FirstPersonHands : MonoBehaviour
{
    const float Reach = 2.6f, RipeEnough = 0.45f;

    [SerializeField] FirstPersonPlayer player;
    [SerializeField] InputActionAsset actions;
    [SerializeField] CharacterLibrary library;
    [SerializeField] PlayerHud hud;
    [SerializeField] Mesh sleeves, hands;
    [SerializeField] Color skin = new Color(0.96f, 0.68f, 0.55f);
    [Tooltip("Where the body stands below the camera.")]
    [SerializeField] Vector3 bodyOffset = new Vector3(0f, -1.60f, -0.02f);

    [Header("Basket")]
    [SerializeField] GameObject basketPrefab;
    [SerializeField] int basketSize = 12;
    [SerializeField] Vector3 basketOffset = new Vector3(0.115f, -0.055f, 0.19f), basketTilt = new Vector3(-18f, 0f, 0f);

    [Header("Bowl")]
    [SerializeField] SoupBowl bowlPrefab;

    readonly List<(Ingredient kind, Transform item)> inBasket = new List<(Ingredient, Transform)>();
    CharacterRig rig;
    InputAction attack, interact;
    Transform basket;
    Vector3 lag, palm, reachPoint;
    Action atReach;
    float reach, grip;
    bool returning;
    int coins;

    /// <summary>The bowl of soup in the right hand, if any.</summary>
    public SoupBowl Bowl { get; private set; }

    bool Busy => atReach != null || reach > 0f;

    void Start()
    {
        attack = actions.FindAction("Player/Attack", true);
        interact = actions.FindAction("Player/Interact", true);
        rig = library.CreateArms(0, sleeves, hands, skin, transform);
        rig.transform.localPosition = bodyOffset;
        var body = rig.GetComponentInChildren<SkinnedMeshRenderer>();
        body.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        body.updateWhenOffscreen = true;
        basket = Instantiate(basketPrefab, transform).transform;
        basket.localScale = Vector3.one * 0.86f; // Leaves more of the view free.
        hud.ShowBasket(0, basketSize);
    }

    void Update()
    {
        string hint = null;
        bool possible = false;
        IUsable thing = null;
        Tomato tomato = null;
        if (!Busy)
        {
            Look(out tomato, out thing);
            if (tomato != null) hint = TomatoHint(tomato, out possible);
            else if (thing != null) hint = thing.Hint(this, out possible);
        }
        hud.ShowHint(hint, possible);

        if (!possible || !(attack.WasPressedThisFrame() || interact.WasPressedThisFrame())) return;
        if (tomato != null) ReachFor(tomato.transform.position, () => Pick(tomato));
        else thing.Use(this);
    }

    // What the player looks at: a tomato, or something else that can be used.
    void Look(out Tomato tomato, out IUsable thing)
    {
        tomato = null;
        thing = null;
        var ray = new Ray(transform.position, transform.forward);

        // Customers are on the Ignore Raycast layer, so look at all layers but the player's own.
        int layers = Physics.AllLayers & ~(1 << player.gameObject.layer);
        bool found = Physics.Raycast(ray, out RaycastHit hit, Reach, layers, QueryTriggerInteraction.Ignore);
        if (found)
        {
            if (IsPickable(hit, out tomato)) return;
            thing = hit.collider.GetComponentInParent<IUsable>();
            if (thing != null) return;
        }
        // Small tomatoes are hard to hit exactly, so also take one right next to the dot.
        if (Physics.SphereCast(ray, 0.07f, out hit, Reach, layers)) IsPickable(hit, out tomato);
    }

    static bool IsPickable(RaycastHit hit, out Tomato tomato)
    {
        if (hit.collider.TryGetComponent(out tomato) && !tomato.IsPicked) return true;
        tomato = null;
        return false;
    }

    string TomatoHint(Tomato tomato, out bool possible)
    {
        possible = false;
        if (Bowl != null) return "Your hands are full";
        if (tomato.Ripeness < RipeEnough) return "Not ripe yet";
        if (inBasket.Count >= basketSize) return "The basket is full";
        possible = true;
        return "Pick tomato";
    }

    // ---------------------------------------------------------------- Actions

    /// <summary>Stretches the right hand out to a point and does something when it gets there.</summary>
    public void ReachFor(Vector3 point, Action whenThere)
    {
        reachPoint = point;
        atReach = whenThere;
        returning = false;
    }

    void Pick(Tomato tomato)
    {
        tomato.Pick();
        tomato.GetComponent<Collider>().enabled = false;
        inBasket.Add((Ingredient.Tomato, tomato.transform));
        tomato.transform.SetParent(basket, true);
        hud.ShowBasket(inBasket.Count, basketSize);
    }

    public bool HasInBasket(Ingredient kind) => inBasket.Exists(entry => entry.kind == kind);

    /// <summary>Hands over one item from the basket, or null if there is none.</summary>
    public Transform TakeFromBasket(Ingredient kind)
    {
        int i = inBasket.FindLastIndex(entry => entry.kind == kind);
        if (i < 0) return null;
        Transform item = inBasket[i].item;
        inBasket.RemoveAt(i);
        item.SetParent(null, true);
        item.position = palm;
        hud.ShowBasket(inBasket.Count, basketSize);
        return item;
    }

    public void TakeBowl(SoupRecipe soup)
    {
        Bowl = Instantiate(bowlPrefab);
        Bowl.Pour(soup);
        PlaceBowl();
    }

    public SoupBowl GiveBowl()
    {
        SoupBowl bowl = Bowl;
        Bowl = null;
        return bowl;
    }

    public void Earn(int price, int tip)
    {
        coins += price + tip;
        hud.ShowCoins(coins, price, tip);
    }

    // ---------------------------------------------------------------- Posing

    void LateUpdate()
    {
        // Reach out, do it, and pull back.
        reach = Mathf.MoveTowards(reach, atReach != null && !returning ? 1f : 0f, Time.deltaTime * (returning ? 3.6f : 5f));
        if (atReach != null && !returning && reach >= 1f)
        {
            Action action = atReach;
            atReach = null;
            returning = true;
            action();
        }
        if (reach <= 0f) returning = false;
        grip = Mathf.MoveTowards(grip, Bowl != null ? 0.3f : returning ? 0.5f : reach > 0f ? 0.12f : 0.34f, Time.deltaTime * 5f);

        // The hands trail a little behind the view.
        Vector2 turning = Vector2.ClampMagnitude(player.TurnSpeed, 220f);
        lag = Vector3.Lerp(lag, new Vector3(-turning.x, -turning.y, 0f) * 0.00022f, 1f - Mathf.Exp(-9f * Time.deltaTime));

        for (int i = 0; i < 2; i++) PoseArm(i == 0 ? "L" : "R", i == 0 ? -1f : 1f);
        PlaceBowl();
        SettleBasket();
    }

    void PlaceBowl()
    {
        if (Bowl != null) Bowl.transform.SetPositionAndRotation(palm + transform.up * 0.045f + transform.forward * 0.025f, Quaternion.Euler(0f, transform.eulerAngles.y, 0f)); // Level, so nothing spills.
    }

    // Everything in the basket moves to its own place: rings of items, one layer on top of the other.
    void SettleBasket()
    {
        for (int i = 0; i < inBasket.Count; i++)
        {
            int layer = i / 6, place = i % 6;
            float angle = (place * 72f + layer * 36f) * Mathf.Deg2Rad, radius = place == 5 ? 0f : 0.095f - 0.012f * layer;
            var home = new Vector3(Mathf.Cos(angle) * radius, 0.075f + 0.062f * layer + (place == 5 ? 0.012f : 0f), Mathf.Sin(angle) * radius);
            Transform item = inBasket[i].item;
            float follow = 1f - Mathf.Exp(-9f * Time.deltaTime);
            item.localPosition = Vector3.Lerp(item.localPosition, home, follow);
            item.localScale = Vector3.Lerp(item.localScale, Vector3.one * 0.72f, follow); // Slightly smaller, so a full basket stays tidy.
        }
    }

    // Everything here is in the space of the body, which moves with the camera.
    void PoseArm(string side, float sign)
    {
        float pace = Mathf.Min(player.Pace, 1.6f), step = player.Distance * 2.1f + (sign > 0f ? Mathf.PI : 0f);
        Vector3 eye = -bodyOffset;
        Vector3 hand = eye + new Vector3(sign * 0.255f, -0.305f, 0.41f) + lag;
        hand += new Vector3(0.012f * Mathf.Cos(step), 0.02f * Mathf.Abs(Mathf.Sin(step)), 0.05f * Mathf.Sin(step)) * pace;
        hand.y += 0.004f * Mathf.Sin(Time.time * 1.6f + sign);
        Vector3 fingers = new Vector3(-sign * 0.20f, 0.12f, 0.97f).normalized, back = new Vector3(sign * 0.62f, 0.78f, -0.05f).normalized;

        if (side == "R")
        {
            if (Bowl != null)
            {
                hand += new Vector3(-0.03f, 0.045f, 0.05f);
                fingers = new Vector3(-0.45f, 0.18f, 0.87f).normalized;
                back = new Vector3(0.86f, -0.36f, 0.35f).normalized; // Palm up, under the bowl.
            }
            if (reach > 0f)
            {
                float t = Mathf.SmoothStep(0f, 1f, reach);
                Vector3 target = rig.transform.InverseTransformPoint(reachPoint);
                Vector3 shoulderToTarget = target - eye;
                target = eye + Vector3.ClampMagnitude(shoulderToTarget, 0.74f) - shoulderToTarget.normalized * 0.12f;
                hand = Vector3.Lerp(hand, target, t);
                if (Bowl == null)
                {
                    fingers = Vector3.Slerp(fingers, shoulderToTarget.normalized, t);
                    back = Vector3.Slerp(back, new Vector3(0.45f, 0.85f, 0f).normalized, t);
                }
            }
        }
        else
        {
            // The left hand holds the basket by its rim.
            hand += new Vector3(-0.045f, 0.02f, 0.03f);
            fingers = new Vector3(0.42f, -0.12f, 0.90f).normalized;
            back = new Vector3(-0.80f, 0.60f, 0.05f).normalized;
        }

        // Two-bone arm: the elbow goes down and out.
        Vector3 shoulder = rig.RestPosition("Arm." + side) + new Vector3(0f, -0.03f, 0.05f + 0.16f * reach * (side == "R" ? 1f : 0f));
        float upper = Vector3.Distance(rig.RestPosition("Arm." + side), rig.RestPosition("ForeArm." + side));
        float lower = Vector3.Distance(rig.RestPosition("ForeArm." + side), rig.RestPosition("Hand." + side));
        Vector3 toHand = hand - shoulder;
        float distance = Mathf.Clamp(toHand.magnitude, 0.12f, (upper + lower) * 0.995f);
        toHand = toHand.normalized;
        hand = shoulder + toHand * distance;
        float along = (upper * upper - lower * lower + distance * distance) / (2f * distance);
        Vector3 pole = Vector3.ProjectOnPlane(new Vector3(sign * 0.55f, -1f, -0.1f), toHand).normalized;
        Vector3 elbow = shoulder + toHand * along + pole * Mathf.Sqrt(Mathf.Max(0f, upper * upper - along * along));

        Vector3 rest = Vector3.right * sign; // Arms point sideways in the T-pose, backs of the hands up.
        Quaternion Aim(Vector3 direction, Vector3 up) => Quaternion.LookRotation(direction, up) * Quaternion.Inverse(Quaternion.LookRotation(rest, Vector3.up));
        Quaternion handTurn = Aim(fingers, back);
        rig.Bone("Arm." + side).position = rig.transform.TransformPoint(shoulder);
        rig.Turn("Arm." + side, Aim(elbow - shoulder, Vector3.Slerp(Vector3.up, back, 0.3f)));
        rig.Bone("ForeArm." + side).position = rig.transform.TransformPoint(elbow);
        rig.Turn("ForeArm." + side, Aim(hand - elbow, back));
        rig.Turn("Hand." + side, handTurn);
        rig.Curl(side, handTurn, side == "R" ? grip : 0.5f);
        if (side == "R") palm = rig.transform.TransformPoint(hand + handTurn * (rest * 0.10f + Vector3.down * 0.03f));
        else basket.SetPositionAndRotation(rig.transform.TransformPoint(hand + basketOffset), transform.rotation * Quaternion.Euler(basketTilt));
    }
}
