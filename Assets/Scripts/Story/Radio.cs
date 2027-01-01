using UnityEngine;

/// <summary>
/// The old radio in the cabin. Somebody calls over it, through the static, without knowing if anyone hears it.
/// It goes on until the player picks it up, and from then on they carry it with them.
/// </summary>
public class Radio : MonoBehaviour, IUsable
{
    [Tooltip("The static. It is softer while somebody speaks.")]
    [SerializeField] AudioSource crackle;
    [SerializeField] AudioSource voice;
    [SerializeField, Range(0f, 1f)] float crackleVolume = 0.5f;

    bool calling;
    float shake;

    /// <summary>The speaker of the radio, for the voice that calls.</summary>
    public AudioSource Voice => voice;

    public bool IsTaken { get; private set; }

    public void Call()
    {
        calling = true;
        crackle.volume = 0f;
        crackle.Play();
    }

    void Update()
    {
        if (!calling) return;
        crackle.volume = Mathf.MoveTowards(crackle.volume, voice.isPlaying ? 0.45f * crackleVolume : crackleVolume, Time.deltaTime * 0.6f);
        if ((shake -= Time.deltaTime) > 0f) return;
        shake = 1.6f;
        Wobble.Squash(transform, 0.06f);
    }

    public string Hint(FirstPersonHands hands, out bool possible)
    {
        possible = calling;
        return calling ? "Answer the radio" : null;
    }

    public void Use(FirstPersonHands hands) => hands.ReachFor(transform.position + Vector3.up * 0.1f, () =>
    {
        IsTaken = true;
        GameSounds.Play(Sound.Place, 0.6f);
        gameObject.SetActive(false);
    });
}
