using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// The Collector brings a storm, drops out of the sky in front of the shop with a bolt of lightning, and says what he wants. Then he leaps
/// up again and the storm passes. This object stands where he lands. He is a villager for now, until he gets a character of his own, and
/// for now he only comes when K is pressed in the editor.
/// </summary>
public class Collector : MonoBehaviour
{
    const float Height = 45f; // Where he appears and disappears.

    [SerializeField] FirstPersonPlayer player;
    [SerializeField] StoryVoice voice;
    [Tooltip("The canvas of the story, and the subtitles on it.")]
    [SerializeField] Transform screen, subtitle;
    [Tooltip("His voice. It moves with him.")]
    [SerializeField] AudioSource mouth;
    [SerializeField] StoryLine[] lines;

    [Header("The landing")]
    [SerializeField] AudioSource impact;
    [SerializeField] ParticleSystem dust, smoke;
    [Tooltip("The lightning that hits the ground.")]
    [SerializeField] LineRenderer bolt;

    [Header("Until he has a character of his own")]
    [SerializeField] CharacterLibrary library;
    [Tooltip("Every number is another villager.")]
    [SerializeField] int looks;

    Weather weather;
    CharacterRig rig; // Null while he is not there.
    Transform body; // Moves up and down. This object stays on the ground.
    bool visiting;
    float kneel; // 0 is standing, 1 is down on one knee with a fist on the ground.

    void Awake()
    {
        weather = FindAnyObjectByType<Weather>();
        body = mouth.transform.parent;
        bolt.enabled = false;
        if (voice.gameObject.activeInHierarchy) return;
        // The story is turned off, but he needs its voice and subtitles.
        voice.transform.SetParent(null);
        foreach (Transform part in screen) part.gameObject.SetActive(part == subtitle);
        screen.SetParent(null, false);
    }

    void Update()
    {
#if UNITY_EDITOR
        if (!visiting && player.enabled && !voice.IsTalking && Keyboard.current != null && Keyboard.current.kKey.wasPressedThisFrame) StartCoroutine(Visit());
#endif
    }

    IEnumerator Visit()
    {
        visiting = true;
        weather.Summon(true);
        yield return new WaitForSeconds(2.6f);
        weather.Strike(transform.position); // A warning.
        yield return new WaitForSeconds(2f);

        rig = library.CreateVillager(new System.Random(looks), body);
        body.rotation = ToPlayer();
        kneel = 0.45f;
        yield return Fly(Height, 0f, 0.75f);
        kneel = 1f;
        Blast();
        yield return new WaitForSeconds(1.7f);
        yield return Kneel(0f, 1.5f);
        yield return new WaitForSeconds(0.4f);

        voice.Say(lines, mouth);
        while (voice.IsTalking) yield return null;

        yield return Kneel(0.8f, 0.45f);
        Blast();
        kneel = 0.1f;
        yield return Fly(0f, Height, 0.9f);
        Destroy(rig.gameObject);
        rig = null;
        yield return new WaitForSeconds(1.5f);
        weather.Summon(false);
        visiting = false;
    }

    // Lightning, thunder, smoke and a shaking view, all at once.
    void Blast()
    {
        weather.Strike(transform.position);
        impact.Play();
        dust.Play();
        smoke.Play();
        StartCoroutine(Flash());
        StartCoroutine(Shake());
    }

    IEnumerator Flash()
    {
        for (int flicker = 0; flicker < 3; flicker++)
        {
            Vector3 place = transform.position;
            for (int i = 0; i < bolt.positionCount; i++)
            {
                bolt.SetPosition(i, place);
                Vector2 aside = Random.insideUnitCircle * 0.75f;
                place += new Vector3(aside.x, Height * 1.5f / bolt.positionCount, aside.y);
            }
            bolt.enabled = true;
            yield return new WaitForSeconds(0.08f);
            bolt.enabled = false;
            yield return new WaitForSeconds(0.04f);
        }
    }

    IEnumerator Shake()
    {
        float strength = 1f / (1f + Vector3.Distance(player.transform.position, transform.position) / 15f);
        player.Nudge(90f * strength);
        for (int i = 10; i > 0; i--)
        {
            yield return new WaitForSeconds(0.05f);
            player.Nudge(Random.Range(-6f, 6f) * i * strength, Random.Range(-6f, 6f) * i * strength);
        }
    }

    IEnumerator Fly(float from, float to, float seconds)
    {
        for (float t = 0f; t < 1f; t += Time.deltaTime / seconds)
        {
            body.localPosition = Vector3.up * Mathf.Lerp(from, to, t * t); // Faster and faster, both ways.
            yield return null;
        }
        body.localPosition = Vector3.up * to;
    }

    IEnumerator Kneel(float to, float seconds)
    {
        float from = kneel;
        for (float t = 0f; t < 1f; t += Time.deltaTime / seconds)
        {
            kneel = Mathf.SmoothStep(from, to, t);
            yield return null;
        }
        kneel = to;
    }

    Quaternion ToPlayer()
    {
        Vector3 way = player.transform.position - transform.position;
        way.y = 0f;
        return way.sqrMagnitude < 0.01f ? body.rotation : Quaternion.LookRotation(way);
    }

    void LateUpdate()
    {
        if (rig == null) return;
        if (kneel < 0.5f) body.rotation = Quaternion.Slerp(body.rotation, ToPlayer(), 1f - Mathf.Exp(-3f * Time.deltaTime));
        float breath = Mathf.Sin(Time.time * 2.2f);
        rig.Bone("Hips").position = rig.transform.TransformPoint(rig.RestPosition("Hips"));

        Turn("Hips", Quaternion.identity, Quaternion.Euler(15f, 0f, 0f));
        Turn("Spine", Quaternion.identity, Quaternion.Euler(32f, 0f, -4f));
        Turn("Spine1", Quaternion.Euler(breath, 0f, 0f), Quaternion.Euler(50f, 0f, -8f));
        Turn("Spine2", Quaternion.Euler(2f * breath, 0f, 0f), Quaternion.Euler(64f, 0f, -12f));
        Turn("Neck", Quaternion.identity, Quaternion.Euler(50f, 0f, 0f));
        Turn("Head", Quaternion.Euler(4f, 0f, 0f), Quaternion.Euler(38f, 0f, 0f));

        // The left arm goes up behind him, the right fist to the ground.
        Arm("L", 1f, Quaternion.Euler(70f, 0f, 0f) * Quaternion.Euler(0f, 0f, 30f), breath);
        Arm("R", -1f, Quaternion.Euler(-10f, 0f, 0f) * Quaternion.Euler(0f, 0f, -88f), breath);

        // The left foot in front, the right knee on the ground.
        Turn("UpLeg.L", Quaternion.Euler(0f, 0f, -5f), Quaternion.Euler(-86f, -12f, 0f));
        Turn("Leg.L", Quaternion.Euler(0f, 0f, -5f), Quaternion.identity);
        Turn("Foot.L", Quaternion.identity, Quaternion.identity);
        Turn("ToeBase.L", Quaternion.identity, Quaternion.identity);
        Turn("UpLeg.R", Quaternion.Euler(0f, 0f, 5f), Quaternion.Euler(8f, 0f, 0f));
        Turn("Leg.R", Quaternion.Euler(0f, 0f, 5f), Quaternion.Euler(86f, 0f, 0f));
        Turn("Foot.R", Quaternion.identity, Quaternion.Euler(75f, 0f, 0f));
        Turn("ToeBase.R", Quaternion.identity, Quaternion.Euler(35f, 0f, 0f));

        // Whatever is lowest stands on the ground.
        float lowest = float.MaxValue;
        foreach (string side in new[] { "L", "R" })
        {
            lowest = Mathf.Min(lowest, rig.Bone("ToeBase." + side).position.y, rig.Bone("Leg." + side).position.y - 0.07f);
            lowest = Mathf.Min(lowest, rig.Bone("Foot." + side).position.y - Mathf.Lerp(rig.RestPosition("Foot." + side).y, 0.04f, side == "R" ? kneel : 0f));
        }
        rig.Bone("Hips").position += Vector3.up * (body.position.y - lowest);
    }

    void Turn(string bone, Quaternion standing, Quaternion kneeling) => rig.Turn(bone, Quaternion.Slerp(standing, kneeling, kneel));

    void Arm(string side, float sign, Quaternion kneeling, float breath)
    {
        Quaternion elbow = Quaternion.Slerp(Quaternion.Euler(-22f, 0f, 0f) * Quaternion.Euler(0f, 0f, sign * 76f), kneeling, kneel);
        Turn("Shoulder." + side, Quaternion.Euler(0f, 0f, sign * 4f), Quaternion.Euler(50f, 0f, -12f));
        Turn("Arm." + side, Quaternion.Euler(0f, 0f, sign * (64f + breath)), kneeling);
        rig.Turn("ForeArm." + side, elbow);
        rig.Turn("Hand." + side, elbow);
        rig.Curl(side, elbow, 1f); // Fists.
    }
}
