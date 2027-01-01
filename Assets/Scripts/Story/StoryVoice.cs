using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>Something that is said in the story. Without a recording only the subtitle is shown.</summary>
[Serializable]
public class StoryLine
{
    public string speaker;
    [TextArea] public string text;
    [Tooltip("The recorded voice. Can stay empty until it is made.")]
    public AudioClip voice;
    [Tooltip("Extra seconds of quiet afterwards, as if the player answers.")]
    public float silence;
}

/// <summary>Plays the lines of the story one after another, with subtitles.</summary>
public class StoryVoice : MonoBehaviour
{
    const float Pause = 0.35f, RadioPause = 0.9f; // Between two lines. The voice on the radio takes its time.

    [SerializeField] AudioSource voice;
    [Tooltip("Loops softly while somebody talks over the radio.")]
    [SerializeField] AudioSource hiss;
    [SerializeField] CanvasGroup card;
    [SerializeField] TMP_Text subtitle;
    [Tooltip("The names of the voice on the radio, before and after he tells his own.")]
    [SerializeField] string[] radioSpeakers = { "Radio", "Stephen" };

    readonly Queue<StoryLine> waiting = new Queue<StoryLine>();
    float left, pause; // Seconds of the line that is being said, with the pause after it.
    bool overRadio;
    AudioSource source; // Where the voice comes from.

    public bool IsTalking => left > 0f || waiting.Count > 0;

    void Awake() => card.alpha = hiss.volume = 0f;

    /// <summary>What is being said now is finished first, but lines that still wait are dropped. "from" is a place in the world, or null for a voice close to the ear.</summary>
    public void Say(IEnumerable<StoryLine> lines, AudioSource from = null)
    {
        source = from != null ? from : voice;
        waiting.Clear();
        foreach (StoryLine line in lines) waiting.Enqueue(line);
    }

    public void Silence()
    {
        waiting.Clear();
        if (source != null) source.Stop();
        left = card.alpha = 0f;
    }

    void Update()
    {
        left -= Time.deltaTime;
        if (left <= 0f && waiting.Count > 0) Begin(waiting.Dequeue());
        bool talking = left > pause;
        card.alpha = Mathf.MoveTowards(card.alpha, talking ? 1f : 0f, Time.deltaTime * 8f);
        hiss.volume = Mathf.MoveTowards(hiss.volume, talking && overRadio ? 0.015f : 0f, Time.deltaTime);
    }

    void Begin(StoryLine line)
    {
        overRadio = Array.IndexOf(radioSpeakers, line.speaker) >= 0;
        subtitle.text = $"<color=#FFC64A>{line.speaker}:</color> {line.text}";
        pause = (overRadio ? RadioPause : Pause) + line.silence;
        left = pause + (line.voice != null ? line.voice.length : 1.2f + line.text.Length * 0.055f); // Time to read it.
        if (line.voice != null) source.PlayOneShot(line.voice);
    }
}
