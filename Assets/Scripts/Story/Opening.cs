using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// The beginning of the story: the burning village, waking up in the cabin, and the voice on the radio that teaches the player to make
/// and sell the first soup. Nobody comes to the shop until that soup is on the stove. Turn this object off to start right at the shop.
/// </summary>
[DefaultExecutionOrder(-100)]
public class Opening : MonoBehaviour
{
    // What the player has to do, in this order.
    enum Goal
    {
        ReachShop, TakeBucket, FillBucket, PourWater, PutBucket, PickTomato, PlaceTomato, TakeKnife, CutTomato, PutKnife, TakeCut, AddTomato, FillPot,
        Cook, TakeBowl, FillBowl, CloseBowl, Sell
    }

    [Serializable]
    struct Step
    {
        public string objective;
        public StoryLine[] lines;
    }

    const float EyeHeight = 1.62f, ShopDistance = 6.5f;
    const float Breath = 1.3f; // Seconds of quiet between two things to do.
    const float RipeEnough = 0.6f;

    [SerializeField] FirstPersonPlayer player;
    [SerializeField] FirstPersonHands hands;
    [SerializeField] Canvas hud;
    [SerializeField] CustomerSpawner customers;
    [SerializeField] BurningVillage fire;
    [SerializeField] StoryVoice voice;
    [SerializeField] Radio radio;
    [Tooltip("Closed until everything is said in the cabin.")]
    [SerializeField] CabinDoor door;
    [Tooltip("Where the eyes are in bed, and where the player stands after getting up.")]
    [SerializeField] Transform pillow, bedside;

    [Header("Screen")]
    [SerializeField] CanvasGroup black;
    [Tooltip("The eyelids. Each one covers half of the screen when closed.")]
    [SerializeField] RectTransform upperLid, lowerLid;
    [Tooltip("How the world looks to somebody who is still half asleep.")]
    [SerializeField] Volume sleepy;
    [Tooltip("How the world sounds to them. On the listener.")]
    [SerializeField] AudioLowPassFilter muffle;
    [SerializeField] AudioReverbFilter echo;
    [SerializeField] CanvasGroup objectiveCard;
    [SerializeField] TMP_Text objective;

    [Header("Radio")]
    [SerializeField] string answerObjective = "Answer the radio";
    [Tooltip("Repeated until the player answers. He does not know if anybody hears it.")]
    [SerializeField] StoryLine[] call;
    [SerializeField] StoryLine[] answer;
    [Tooltip("In the order of the goals in the script.")]
    [SerializeField] Step[] steps;
    [SerializeField] StoryLine[] ending;

    [Header("What the arrow points at")]
    [SerializeField] ItemMark mark;
    [SerializeField] Transform board, riverSpot;

    readonly List<Vegetable> tomatoes = new List<Vegetable>(); // All the player has picked.
    SoupPot pot;
    WaterBucket bucket;
    Knife knife;
    BowlStack bowls;
    CapStack caps;
    WindowShelf shelf;
    Vegetable ripe; // The one on a plant that the arrow points at.
    bool showObjective;
    Coroutine calling;

    // While waking up.
    Vector3 eye;
    Quaternion gaze;
    bool waking;
    float drowsy = 1f, drowsyGoal = 1f;

    void Awake()
    {
        player.enabled = hands.enabled = hud.enabled = customers.enabled = false;
        objectiveCard.alpha = 0f;
        door.Lock();
        black.alpha = 1f;
        Lids(0f);
    }

    IEnumerator Start()
    {
        pot = FindAnyObjectByType<SoupPot>();
        bucket = FindAnyObjectByType<WaterBucket>();
        knife = FindAnyObjectByType<Knife>();
        bowls = FindAnyObjectByType<BowlStack>();
        caps = FindAnyObjectByType<CapStack>();
        shelf = FindAnyObjectByType<WindowShelf>();
        yield return fire.Play(hands.transform, voice, dark => black.alpha = dark);
        yield return WakeUp();

        yield return new WaitForSeconds(2f); // A moment to look around.
        ShowObjective(answerObjective);
        mark.On(radio.transform);
        while (!radio.IsTaken) yield return null;
        StopCoroutine(calling);
        voice.Silence();
        EndStep();
        yield return new WaitForSeconds(1.2f); // He needs a moment to notice.
        voice.Say(answer);

        for (int i = 0; i < steps.Length; i++)
        {
            yield return Rest();
            if (IsPast(i)) continue;
            voice.Say(steps[i].lines);
            while (!IsPast(i))
            {
                if (!voice.IsTalking) // First listen, then do.
                {
                    ShowObjective(Text(i));
                    MarkNext((Goal)i);
                }
                yield return null;
            }
            EndStep();
        }
        yield return Rest();
        voice.Say(ending);
    }

    // The voice on the radio, already heard in the sleep.
    IEnumerator KeepCalling()
    {
        radio.Call();
        for (int i = 0; ; i = (i + 1) % call.Length)
        {
            yield return new WaitForSeconds(i == 0 ? 1.5f : 2.2f); // Only static.
            voice.Say(new[] { call[i] }, radio.Voice);
            while (voice.IsTalking) yield return null;
        }
    }

    // Waits until everything is said, and then a little longer.
    IEnumerator Rest()
    {
        while (voice.IsTalking) yield return null;
        yield return new WaitForSeconds(Breath);
    }

    void EndStep()
    {
        showObjective = false;
        mark.Hide();
    }

    void Update()
    {
        objectiveCard.alpha = Mathf.MoveTowards(objectiveCard.alpha, showObjective ? 1f : 0f, Time.deltaTime * 4f);
        if (pot != null && pot.IsCooking) customers.enabled = true;
        if (hands.Item != null && hands.Item.Kind == Ingredient.Tomato && !tomatoes.Contains(hands.Item)) tomatoes.Add(hands.Item);
    }

    // ---------------------------------------------------------------- Waking up

    IEnumerator WakeUp()
    {
        var body = player.GetComponent<CharacterController>();
        body.enabled = false;
        player.transform.SetPositionAndRotation(bedside.position, bedside.rotation);
        body.enabled = true;

        Vector3 standing = player.transform.TransformPoint(new Vector3(0f, EyeHeight, 0f));
        Vector3 lying = pillow.position, sitting = lying + Vector3.up * 0.55f;
        Vector3 edge = Vector3.Lerp(sitting, standing, 0.5f); // Of the bed.
        edge.y = sitting.y;
        eye = lying;
        gaze = pillow.rotation;
        yield return new WaitForSeconds(1f); // Silence after the fire.

        // Still dark, but the river, the birds and a voice in the static come into the dream.
        waking = sleepy.enabled = muffle.enabled = echo.enabled = true;
        GameSounds.WakeUp();
        calling = StartCoroutine(KeepCalling());
        yield return new WaitForSeconds(5.5f);
        Lids(1f);
        black.alpha = 0f;

        // The eyes open a little and fall shut again, twice.
        yield return Blink(1f, 0.78f, 1.5f);
        yield return Blink(0.78f, 1f, 0.6f);
        yield return new WaitForSeconds(0.9f);
        yield return Blink(1f, 0.5f, 1.2f);
        yield return Blink(0.5f, 1f, 0.4f);
        yield return new WaitForSeconds(0.5f);
        yield return Blink(1f, 0.25f, 1.1f);

        // The head rolls towards the light of the door, and back.
        yield return Move(lying, Gaze(-26f, 26f, 11f), 2.2f);
        yield return Blink(0.25f, 1f, 0.25f);
        yield return Blink(1f, 0.15f, 0.5f);
        yield return Move(lying, Gaze(-44f, -3f, -4f), 1.6f);

        // Tries to get up, and sinks back into the pillow.
        drowsyGoal = 0.65f;
        yield return Move(lying + Vector3.up * 0.2f, Gaze(-16f, 4f, 3f), 1.1f);
        StartCoroutine(Blink(0.15f, 1f, 0.6f));
        yield return Move(lying, Gaze(-46f, 0f, 5f), 0.8f);
        yield return new WaitForSeconds(0.8f);
        yield return Blink(1f, 0f, 0.8f);

        // Sits up with the head hanging, then looks around.
        yield return Move(sitting, Gaze(33f, 8f, -4f), 1.8f);
        yield return new WaitForSeconds(0.6f);
        drowsyGoal = 0.3f;
        yield return Blink(0f, 1f, 0.16f);
        yield return Blink(1f, 0f, 0.3f);
        yield return Move(sitting, Gaze(5f, -12f, 2f), 1.5f);
        yield return new WaitForSeconds(0.3f);
        yield return Move(sitting, Gaze(4f, 20f, -1f), 1.5f);

        // Legs out of the bed, and up. Still a little dizzy.
        yield return Move(edge, Gaze(24f, 28f, 3f), 1.3f);
        yield return new WaitForSeconds(0.3f);
        drowsyGoal = 0f;
        yield return Move(standing, bedside.rotation * Quaternion.Euler(9f, 0f, -5f), 1.4f);
        yield return Move(standing, bedside.rotation * Quaternion.Euler(-1f, 0f, 2.5f), 0.9f);
        yield return Move(standing, bedside.rotation, 0.8f);
        while (drowsy > 0f) yield return null;

        waking = sleepy.enabled = muffle.enabled = echo.enabled = false;
        hands.transform.SetLocalPositionAndRotation(new Vector3(0f, EyeHeight, 0f), Quaternion.identity);
        player.enabled = hands.enabled = hud.enabled = true;
    }

    // Seen from the bed: down, to the right, and tilted, in degrees.
    Quaternion Gaze(float down, float right, float tilt) => Quaternion.Euler(down, pillow.eulerAngles.y + right, tilt);

    IEnumerator Move(Vector3 to, Quaternion toTurn, float seconds)
    {
        Vector3 from = eye;
        Quaternion fromTurn = gaze;
        for (float t = 0f; t < 1f; t += Time.deltaTime / seconds)
        {
            float s = Mathf.SmoothStep(0f, 1f, t);
            eye = Vector3.Lerp(from, to, s);
            gaze = Quaternion.Slerp(fromTurn, toTurn, s);
            yield return null;
        }
        eye = to;
        gaze = toTurn;
    }

    // The view breathes and sways, less and less as the player wakes up.
    void LateUpdate()
    {
        if (!waking) return;
        drowsy = Mathf.MoveTowards(drowsy, drowsyGoal, Time.deltaTime * 0.25f);
        sleepy.weight = drowsy;
        muffle.cutoffFrequency = 16000f * Mathf.Pow(1500f / 16000f, drowsy);
        echo.reverbLevel = Mathf.Lerp(-3000f, -200f, drowsy);
        echo.room = Mathf.Lerp(-3000f, -400f, drowsy);
        float breath = Mathf.Sin(Time.time * 1.7f) * drowsy, sway = Mathf.Sin(Time.time * 0.9f) * drowsy;
        hands.transform.SetPositionAndRotation(eye + Vector3.up * (0.012f * breath), gaze * Quaternion.Euler(0.8f * breath, 0.5f * sway, 1.1f * sway));
    }

    IEnumerator Blink(float from, float to, float seconds)
    {
        for (float t = 0f; t < 1f; t += Time.deltaTime / seconds)
        {
            Lids(Mathf.SmoothStep(from, to, t));
            yield return null;
        }
        Lids(to);
    }

    // 1 is closed.
    void Lids(float closed)
    {
        upperLid.anchorMin = new Vector2(0f, 1f - 0.5f * closed);
        lowerLid.anchorMax = new Vector2(1f, 0.5f * closed);
    }

    // ---------------------------------------------------------------- Learning to cook

    // Done, or not needed any more because the player is already further.
    bool IsPast(int step)
    {
        for (int i = steps.Length - 1; i >= step; i--)
            if (IsDone((Goal)i)) return true;
        return false;
    }

    bool IsDone(Goal goal) => goal switch
    {
        Goal.ReachShop => Vector3.Distance(player.transform.position, pot.transform.position) < ShopDistance,
        Goal.TakeBucket => hands.Bucket is WaterBucket,
        Goal.FillBucket => hands.Bucket is WaterBucket { IsFull: true },
        Goal.PourWater => pot.HasWater,
        Goal.PutBucket => pot.HasWater && hands.Bucket == null,
        Goal.PickTomato => pot.HasWater && hands.Item != null && hands.Item.Kind == Ingredient.Tomato,
        Goal.PlaceTomato => pot.HasWater && Lying() != null,
        Goal.TakeKnife => pot.HasWater && Lying() != null && hands.Knife != null,
        Goal.CutTomato => pot.HasWater && Lying() is { IsCut: true },
        Goal.PutKnife => pot.HasWater && Lying() is { IsCut: true } && hands.Knife == null,
        Goal.TakeCut => pot.HasWater && hands.Holds(Ingredient.Tomato),
        Goal.AddTomato => pot.HasWater && pot.Has(Ingredient.Tomato) > 0,
        Goal.FillPot => pot.IsCooking,
        Goal.Cook => pot.Bowls > 0,
        Goal.TakeBowl => pot.Bowls > 0 && hands.Bowl != null,
        Goal.FillBowl => hands.Bowl != null && hands.Bowl.Soup != null,
        Goal.CloseBowl => hands.Bowl != null && hands.Bowl.IsPacked,
        _ => hands.Money > 0
    };

    // A picked tomato that lies somewhere, a cut one first. It cannot be touched while it is held or in the pot.
    Vegetable Lying()
    {
        Vegetable whole = null;
        foreach (Vegetable tomato in tomatoes)
        {
            if (tomato == null || !tomato.GetComponent<Collider>().enabled) continue;
            if (tomato.IsCut) return tomato;
            whole = tomato;
        }
        return whole;
    }

    // Points at what the player needs now. It follows what they hold, so it is also right for the second and third tomato.
    void MarkNext(Goal goal)
    {
        if (goal is Goal.PutBucket or Goal.Cook) mark.Hide();
        else if (goal == Goal.ReachShop)
        {
            door.Unlock();
            mark.On(door.IsOpen ? bucket.transform : door.transform);
        }
        else if (goal <= Goal.PourWater)
        {
            if (hands.Bucket != bucket) mark.On(bucket.transform);
            else if (bucket.IsFull) mark.On(pot.transform);
            else mark.At(riverSpot.position);
        }
        else if (goal <= Goal.FillPot) MarkTomato();
        else if (hands.Bowl == null) mark.On(bowls.transform);
        else if (hands.Bowl.Soup == null) mark.On(pot.transform);
        else if (!hands.Bowl.IsPacked) mark.On(caps.transform);
        else mark.On(shelf.transform);
    }

    void MarkTomato()
    {
        Vegetable lying = Lying();
        if (hands.Holds(Ingredient.Tomato)) mark.On(pot.transform);
        else if (hands.Item != null) mark.On(board);
        else if (hands.Knife != null && lying is { IsCut: false }) mark.On(lying.transform);
        else if (hands.Knife != null) mark.At(knife.Home + Vector3.up * 0.1f);
        else if (lying != null) mark.On(lying.IsCut ? lying.transform : knife.transform);
        else
        {
            if (ripe == null || ripe.IsPicked) ripe = FindRipe();
            if (ripe != null) mark.On(ripe.transform);
            else mark.Hide();
        }
    }

    // The closest one to the pot.
    Vegetable FindRipe()
    {
        Vegetable best = null;
        float least = float.MaxValue;
        foreach (Vegetable vegetable in FindObjectsByType<Vegetable>())
        {
            if (vegetable.Kind != Ingredient.Tomato || vegetable.IsPicked || vegetable.Ripeness < RipeEnough) continue;
            float away = Vector3.Distance(vegetable.transform.position, pot.transform.position);
            if (away >= least) continue;
            least = away;
            best = vegetable;
        }
        if (best != null) best.MakeShape(); // So it can have a line around it.
        return best;
    }

    // The pot needs several tomatoes, so this one counts.
    string Text(int step) => (Goal)step == Goal.FillPot ? $"{steps[step].objective} ({pot.Has(Ingredient.Tomato)}/3)" : steps[step].objective;

    void ShowObjective(string text)
    {
        objective.text = text;
        showObjective = true;
    }
}
