using UnityEngine;

public enum Sound { Pick, Chop, Splash, Place, Coins, SoupReady, Throw, Hit }

/// <summary>The sounds of the shop and the valley: what the player does, footsteps, the pot, the mill, the river, the birds and the music.</summary>
public class GameSounds : MonoBehaviour
{
    const float StepLength = 1.5f; // As in the swaying of the hands.

    static GameSounds current;

    [Tooltip("In the order of the Sound list in the script.")]
    [SerializeField] AudioClip[] clips;
    [SerializeField] AudioClip grassStep, woodStep;
    [Tooltip("Plays all of the above.")]
    [SerializeField] AudioSource effects;
    [Header("Loops")]
    [SerializeField] AudioSource boil;
    [SerializeField] AudioSource mill, river;
    [Tooltip("The music on a sunny day, in the rain and in the snow. Very soft.")]
    [SerializeField] AudioSource music, rainMusic, winterMusic;
    [Header("Birds. One calls now and then, somewhere around the player")]
    [SerializeField] AudioSource bird;
    [SerializeField] AudioClip[] birdCalls;
    [Tooltip("Shortest and longest silence between two calls, in seconds.")]
    [SerializeField] Vector2 birdEvery = new Vector2(5f, 14f);

    FirstPersonPlayer player;
    FirstPersonHands hands;
    SoupPot pot;
    StoryVoice story; // Null when the story is turned off.
    Vector3[] water; // Points of the river. The sound comes from the closest one.
    float stepped, searchIn, birdIn = 3f;
    bool awake; // Silent until the player wakes up.

    public static void Play(Sound sound, float volume = 1f)
    {
        if (current != null) current.Play(current.clips[(int)sound], volume);
    }

    /// <summary>False until the player wakes up at the beginning of the story.</summary>
    public static bool IsAwake => current != null && current.awake;

    /// <summary>The river and the birds begin. The music waits until the player can move.</summary>
    public static void WakeUp()
    {
        if (current != null) current.awake = true;
    }

    /// <summary>How fast the mill turns, from 0 to 1.</summary>
    public static void Mill(Vector3 place, float speed)
    {
        if (current == null) return;
        current.mill.transform.position = place;
        current.mill.volume = 0.5f * speed;
    }

    void Play(AudioClip clip, float volume)
    {
        effects.pitch = Random.Range(0.93f, 1.07f);
        effects.PlayOneShot(clip, volume);
    }

    void Start()
    {
        current = this;
        player = FindAnyObjectByType<FirstPersonPlayer>();
        hands = FindAnyObjectByType<FirstPersonHands>();
        pot = FindAnyObjectByType<SoupPot>();
        story = FindAnyObjectByType<StoryVoice>();
        boil.transform.position = pot.transform.position;
        var surface = FindAnyObjectByType<River>().GetComponent<MeshCollider>();
        water = surface.sharedMesh.vertices;
        for (int i = 0; i < water.Length; i++) water[i] = surface.transform.TransformPoint(water[i]);
        boil.volume = mill.volume = river.volume = music.volume = rainMusic.volume = winterMusic.volume = 0f;
    }

    void Update()
    {
        awake |= hands.enabled;
        if (!awake) return;
        bool inBed = !hands.enabled, talking = !inBed && story != null && story.IsTalking; // Everything else steps back then.
        Fade(river, inBed ? 0.9f : talking ? 0.2f : 0.45f, 0.3f);
        bool snow = Shader.GetGlobalVector("_Weather").x > 0.5f, rain = !snow && Shader.GetGlobalVector("_Falling").x > 0.1f; // As in Weather.
        float tune = inBed ? 0f : talking ? 0.05f : 0.15f;
        Fade(music, snow || rain ? 0f : tune, 0.05f);
        Fade(rainMusic, rain ? tune : 0f, 0.05f);
        Fade(winterMusic, snow ? tune : 0f, 0.05f);
        Fade(boil, !pot.IsCooking ? 0f : talking ? 0.15f : 0.35f, 0.4f);
        if (!talking && (birdIn -= Time.deltaTime) <= 0f) CallBird();

        if ((searchIn -= Time.deltaTime) <= 0f)
        {
            searchIn = 0.25f;
            river.transform.position = ClosestWater();
        }
        if (player.Distance - stepped < StepLength) return;
        stepped = player.Distance;
        bool grass = !Physics.Raycast(player.transform.position + Vector3.up * 0.3f, Vector3.down, out RaycastHit ground, 1f, ~(1 << player.gameObject.layer), QueryTriggerInteraction.Ignore) || ground.collider is TerrainCollider;
        Play(grass ? grassStep : woodStep, grass ? 0.2f : 0.14f);
    }

    // Not in snow or under a grey sky.
    void CallBird()
    {
        birdIn = Random.Range(birdEvery.x, birdEvery.y);
        Vector4 weather = Shader.GetGlobalVector("_Weather"); // As in Weather: x is snow, z a grey sky.
        if (weather.x > 0.3f || weather.z > 0.5f) return;
        bird.transform.position = player.transform.position + Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * new Vector3(0f, 5f, 10f);
        bird.pitch = Random.Range(0.95f, 1.05f);
        bird.clip = birdCalls[Random.Range(0, birdCalls.Length)];
        bird.volume = Random.Range(0.12f, 0.3f);
        bird.Play();
    }

    static void Fade(AudioSource loop, float volume, float speed) => loop.volume = Mathf.MoveTowards(loop.volume, volume, speed * Time.deltaTime);

    Vector3 ClosestWater()
    {
        Vector3 from = player.transform.position, closest = water[0];
        foreach (Vector3 point in water)
            if ((point - from).sqrMagnitude < (closest - from).sqrMagnitude) closest = point;
        return closest;
    }
}
