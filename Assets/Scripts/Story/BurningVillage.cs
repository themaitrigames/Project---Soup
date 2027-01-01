using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The fire the game opens with. The player sees it through the eyes of somebody who stumbles through the village. It burns the real
/// village while it plays, and puts everything back afterwards.
/// </summary>
public class BurningVillage : MonoBehaviour
{
    [Serializable]
    struct Collapse
    {
        public float time;
        [Tooltip("The name of the cottage.")]
        public string house;
    }

    const float EyeHeight = 1.6f, Stumble = 1.3f; // Stumble: seconds the fall at the end takes.
    const int Bodies = 11, Glass = 4; // Glass: the place of the window panes in the materials of a cottage.

    static readonly int WeatherId = Shader.PropertyToID("_Weather"), BaseColor = Shader.PropertyToID("_BaseColor"), EmissionColor = Shader.PropertyToID("_EmissionColor");

    [SerializeField] CharacterLibrary library;
    [SerializeField] ParticleSystem fire, smoke, embers;
    [Tooltip("The colours of the night. Only on during the fire.")]
    [SerializeField] GameObject look;
    [SerializeField] AudioSource fireSound, crashSound;
    [Tooltip("The screaming of the village, and the blow when it cuts to black. The blow is not on this object, which turns off at that moment.")]
    [SerializeField] AudioSource panicSound, cutSound;
    [SerializeField] AudioSource music;
    [SerializeField] float seconds = 21f;
    [Tooltip("The way through the village, on the ground.")]
    [SerializeField] Vector3[] way;
    [SerializeField] Collapse[] collapses;
    [Tooltip("The cries for help.")]
    [SerializeField] StoryLine[] cries;

    readonly List<MeshRenderer> houses = new List<MeshRenderer>();
    readonly Dictionary<MeshRenderer, MaterialPropertyBlock[]> looks = new Dictionary<MeshRenderer, MaterialPropertyBlock[]>();
    readonly Dictionary<MeshRenderer, ParticleSystem> roofFires = new Dictionary<MeshRenderer, ParticleSystem>();
    readonly List<Collider> gone = new List<Collider>(); // Of the houses that fell.
    Transform stage; // Everything that is only there during the fire.
    Weather weather;
    System.Random random;

    /// <summary>Plays the whole scene. "dark" gets how black the screen is. At the end the cut to black is sudden.</summary>
    public IEnumerator Play(Transform view, StoryVoice voice, Action<float> dark)
    {
        Ignite();
        voice.Say(cries);
        int fallen = 0;
        Quaternion gaze = Quaternion.LookRotation(way[1] - way[0]);
        for (float time = 0f; time < seconds; time += Time.deltaTime)
        {
            dark(1f - Mathf.Clamp01((time - 1.5f) / 1.5f)); // Heard before it is seen.
            fireSound.volume = 0.75f * Mathf.Clamp01(time / 1.5f);
            panicSound.volume = 0.6f * fireSound.volume;
            if (fallen < collapses.Length && time >= collapses[fallen].time) Fall(Find(collapses[fallen++].house));

            // Looks at the house that is about to fall, and otherwise where the way goes.
            Vector3 place = Along(time / seconds, out Vector3 ahead);
            Vector3 eye = place + Vector3.up * (EyeHeight + 0.05f * Mathf.Sin(time * 7f));
            Vector3 target = ahead;
            foreach (Collapse collapse in collapses)
                if (time > collapse.time - 1.4f && time < collapse.time + 1.9f) target = Find(collapse.house).bounds.center - eye;
            gaze = Quaternion.Slerp(gaze, Quaternion.LookRotation(target), 1f - Mathf.Exp(-2.2f * Time.deltaTime));
            Quaternion sway = Quaternion.Euler(1.5f * Mathf.Sin(time * 7f), 2f * Mathf.Sin(time * 2.3f), 3f * Mathf.Sin(time * 3.5f));

            // At the end the legs give way.
            float fall = Mathf.Clamp01((time - seconds + Stumble) / Stumble);
            fall *= fall;
            view.SetPositionAndRotation(Vector3.Lerp(eye, place + Vector3.up * 0.25f, fall), gaze * sway * Quaternion.Euler(-12f * fall, 0f, 65f * fall));
            embers.transform.position = eye;
            yield return null;
        }
        dark(1f);
        cutSound.Play();
        voice.Silence();
        PutOut();
    }

    Vector3 Along(float t, out Vector3 ahead)
    {
        float at = Mathf.Clamp01(t) * (way.Length - 1);
        int i = Mathf.Min((int)at, way.Length - 2);
        ahead = way[Mathf.Min(i + 2, way.Length - 1)] - way[i];
        return Vector3.Lerp(way[i], way[i + 1], at - i);
    }

    void Ignite()
    {
        random = new System.Random(7);
        stage = new GameObject("Stage").transform;
        stage.SetParent(transform, false);
        look.SetActive(true);
        weather = FindAnyObjectByType<Weather>();
        weather.enabled = false;
        Shader.SetGlobalVector(WeatherId, new Vector4(0f, 0f, 0.9f, 0f)); // A sky full of smoke.
        fireSound.Play();
        panicSound.Play();
        music.Play();
        embers.Play();

        // Looked up by name, because generating the village replaces them.
        foreach (MeshRenderer house in weather.transform.parent.Find("Generated/Houses").GetComponentsInChildren<MeshRenderer>())
        {
            if (!house.GetComponent<Cottage>()) continue;
            houses.Add(house);
            Scorch(house);
            Bounds box = house.GetComponent<MeshFilter>().sharedMesh.bounds;
            roofFires[house] = Burn(fire, house.transform, new Vector3(0f, box.max.y * 0.68f, 0f), new Vector3(box.size.x * 0.75f, box.size.y * 0.25f, box.size.z * 0.5f));
            Burn(fire, house.transform, new Vector3(0f, 0.6f, 0f), new Vector3(box.size.x * 0.95f, 0.5f, box.size.z * 0.95f));
            Burn(smoke, house.transform, new Vector3(0f, box.max.y, 0f), new Vector3(box.size.x * 0.6f, 0.5f, box.size.z * 0.4f));
        }

        // The dead lie along the way, but not in the middle of it.
        for (int i = 0; i < Bodies; i++)
        {
            Vector3 place = Along((i + 1.2f) / (Bodies + 0.5f), out Vector3 ahead);
            Vector3 right = Vector3.Cross(Vector3.up, ahead).normalized;
            CharacterRig body = library.CreateVillager(random, stage);
            body.transform.SetPositionAndRotation(place + right * ((i % 2 == 0 ? 1f : -1f) * Roll(1.5f, 4.5f)) + Vector3.up * 0.05f, Quaternion.Euler(0f, Roll(0f, 360f), 0f));
            var ragdoll = new Ragdoll(body, Vector3.zero);
            ragdoll.Push(body.transform.position + Vector3.up * 1.4f, body.transform.forward * Roll(-2.5f, 2.5f) + body.transform.right);
        }

        // Everyone else runs out of the doors and down the road, past the player.
        for (int i = 0; i < houses.Count * 2; i++)
        {
            Transform home = houses[i % houses.Count].transform;
            var points = new List<Vector3> { home.position + home.forward * 4f };
            int from = 0;
            for (int k = 1; k < way.Length; k++)
                if ((way[k] - points[0]).sqrMagnitude < (way[from] - points[0]).sqrMagnitude) from = k;
            Vector3 aside = Vector3.right * ((i % 2 == 0 ? 1f : -1f) * Roll(1.1f, 2.2f));
            for (int k = from; k >= 0; k--) points.Add(way[k] + aside);
            points.Add(way[0] + (way[0] - way[1]).normalized * 25f + aside);

            var runner = new GameObject("Fleer") { layer = 2 }.AddComponent<Fleer>();
            runner.transform.SetParent(stage, false);
            var body = runner.gameObject.AddComponent<CapsuleCollider>();
            body.radius = 0.25f;
            body.height = 1.7f;
            body.center = Vector3.up * 0.86f;
            runner.Begin(library.CreateVillager(random, runner.transform), points.ToArray(), Roll(0f, 12f), i % 3 == 0 ? Roll(13f, 16f) : 0f, random);
        }
    }

    // Blackened, with the fire shining through the windows.
    void Scorch(MeshRenderer house)
    {
        Material[] materials = house.sharedMaterials;
        var blocks = new MaterialPropertyBlock[materials.Length];
        for (int i = 0; i < materials.Length; i++)
        {
            blocks[i] = new MaterialPropertyBlock();
            blocks[i].SetColor(BaseColor, materials[i].GetColor(BaseColor) * new Color(0.42f, 0.34f, 0.32f));
            if (i == Glass) blocks[i].SetColor(EmissionColor, new Color(4f, 1.5f, 0.2f));
            house.SetPropertyBlock(blocks[i], i);
        }
        looks[house] = blocks;
    }

    ParticleSystem Burn(ParticleSystem effect, Transform house, Vector3 place, Vector3 size)
    {
        ParticleSystem burning = Instantiate(effect, house.TransformPoint(place), house.rotation, stage);
        ParticleSystem.ShapeModule shape = burning.shape;
        shape.scale = size;
        burning.Play();
        return burning;
    }

    MeshRenderer Find(string title) => houses.Find(house => house.name == title);

    void Fall(MeshRenderer house)
    {
        foreach (Collider body in house.GetComponents<Collider>())
            if (body.enabled) gone.Add(body);
        FallingHouse.Collapse(house, looks[house], stage);
        roofFires[house].Stop();
        crashSound.transform.position = house.bounds.center;
        crashSound.pitch = Roll(0.85f, 1.1f);
        crashSound.Play();
        Bounds box = house.GetComponent<MeshFilter>().sharedMesh.bounds;
        Burn(smoke, house.transform, new Vector3(0f, 1f, 0f), new Vector3(box.size.x, 1f, box.size.z)).Emit(35);
    }

    void PutOut()
    {
        foreach (MeshRenderer house in houses)
        {
            house.enabled = true;
            for (int i = 0; i < house.sharedMaterials.Length; i++) house.SetPropertyBlock(null, i);
        }
        foreach (Collider body in gone) body.enabled = true;
        fireSound.Stop();
        panicSound.Stop();
        music.Stop();
        crashSound.Stop();
        look.SetActive(false);
        Destroy(stage.gameObject);
        gameObject.SetActive(false);
        weather.enabled = true;
    }

    float Roll(float from, float to) => Mathf.Lerp(from, to, (float)random.NextDouble());
}
