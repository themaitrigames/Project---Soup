using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Runs the seasons one after another: sunny, rainy, winter. Rain and snowfall come and go at random within theirs.
/// A rainstorm also brings lightning and sound. Has no effect on crops or customers. The shaders read the values from Weather.hlsl.
/// </summary>
public class Weather : MonoBehaviour
{
    public enum Season { Sunny, Rainy, Winter }
    public enum Test { Automatic, Sunny, MildRain, MildRainWithRainbow, Rainstorm, SnowWithoutSnowfall, LightSnowfall, HeavySnowfall }

    static readonly int WeatherId = Shader.PropertyToID("_Weather"), FallingId = Shader.PropertyToID("_Falling");
    static readonly int AreaId = Shader.PropertyToID("_ShelterArea"), MapId = Shader.PropertyToID("_ShelterMap");
    static readonly int BoxId = Shader.PropertyToID("_FallingBox"), RainMovedId = Shader.PropertyToID("_RainMoved");
    static readonly int SnowMovedId = Shader.PropertyToID("_SnowMoved"), RainDirectionId = Shader.PropertyToID("_RainDirection");
    static readonly int LightningId = Shader.PropertyToID("_Lightning");
    static readonly Vector3 Box = new(30f, 18f, 30f); // Rain and snowflakes fill a box of this size around the camera.

    [Tooltip("For testing: shows one kind of weather at once while the game runs. Automatic runs the seasons.")]
    [SerializeField] Test testWeather = Test.Automatic;
    [Tooltip("The season now, and the one the game starts in.")]
    [SerializeField] Season season = Season.Sunny;
    [SerializeField] float minutesPerSeason = 4f;
    [SerializeField] Renderer rain, snowfall;
    [SerializeField] Shader roofHeight;

    [Header("Rainstorm")]
    [SerializeField] AudioSource rainSound;
    [SerializeField] AudioSource windSound, thunderSound;
    [Tooltip("The other kinds of weather.")]
    [SerializeField] AudioSource sunnySound, mildRainSound, winterSound, snowfallSound;
    [Tooltip("From close by to far away.")]
    [SerializeField] AudioClip[] thunder;
    [Tooltip("Shortest and longest time between two bolts, in seconds.")]
    [SerializeField] Vector2 lightningEvery = new(6f, 15f);

    // x, y, z, w as in Weather.hlsl: now, and where they are heading.
    Vector4 weather, falling, nextWeather, nextFalling;
    Vector3 rainMoved, snowMoved;
    float seasonLeft, spellLeft;
    bool hasRained;
    RenderTexture roofs;
    float strikeIn = 3f, sinceStrike = 10f, strikeDistance, thunderIn = -1f;
    Vector4 bolt; // Direction (x, z), brightness, which bolt.
    bool summoned, settling; // Settling: the test weather comes back slowly after a summoned storm.
    float loudness; // Of all weather sounds.
    StoryVoice story; // Null when nobody can talk.

    /// <summary>A rainstorm gathers within seconds, whatever the season. Without it the weather goes back to what it was.</summary>
    public void Summon(bool storm)
    {
        summoned = storm;
        settling = true;
    }

    /// <summary>Lightning in the sky behind a place, with its thunder at once.</summary>
    public void Strike(Vector3 place)
    {
        Vector3 way = place - Camera.main.transform.position;
        way.y = 0f;
        way = way.normalized;
        bolt = new Vector4(way.x, way.z, 0f, Random.Range(1, 500));
        strikeIn = Random.Range(lightningEvery.x, lightningEvery.y);
        strikeDistance = thunderIn = sinceStrike = 0f;
    }

    void Start() => story = FindAnyObjectByType<StoryVoice>();

    void OnEnable()
    {
        seasonLeft = minutesPerSeason * 60f;
        NextSpell();
        weather = nextWeather;
        falling = nextFalling;
        Apply();
    }

    void OnDisable()
    {
        Shader.SetGlobalVector(WeatherId, Vector4.zero);
        Shader.SetGlobalVector(FallingId, Vector4.zero);
        Shader.SetGlobalVector(AreaId, Vector4.zero);
        Shader.SetGlobalVector(LightningId, Vector4.zero);
        if (roofs) roofs.Release();
        roofs = null;
    }

    void Update()
    {
        if (!roofs) MapRoofs(); // Not in OnEnable: the houses may still have to build themselves.
        if (summoned)
        {
            bool winter = weather.x > 0.5f;
            Head(new Vector4(weather.x, winter ? weather.y : 1f, 1f, 1f), winter ? new Vector4(0f, 1f, 0f) : new Vector4(1f, 0f, 0f), 3f);
            Storm();
            return;
        }
        if (testWeather != Test.Automatic)
        {
            ShowTest();
            Storm();
            return;
        }
        if ((seasonLeft -= Time.deltaTime) <= 0f)
        {
            season = (Season)(((int)season + 1) % 3);
            seasonLeft = minutesPerSeason * 60f;
            hasRained = false;
            spellLeft = 0f;
        }
        if ((spellLeft -= Time.deltaTime) <= 0f) NextSpell();

        // Seconds a full change takes: snow, wetness, grey sky, storm, then rain, snowfall, rainbow.
        float drying = nextWeather.y > weather.y ? 10f : 35f;
        weather = new Vector4(Step(weather.x, nextWeather.x, 30f), Step(weather.y, nextWeather.y, drying), Step(weather.z, nextWeather.z, 14f), Step(weather.w, nextWeather.w, 8f));
        falling = new Vector4(Step(falling.x, nextFalling.x, 10f), Step(falling.y, nextFalling.y, 10f), Step(falling.z, nextFalling.z, 10f), 0f);
        Apply();
        Storm();
    }

    void ShowTest()
    {
        (Vector4 sky, Vector4 drops) = testWeather switch
        {
            Test.MildRain => (new Vector4(0f, 1f, 0.6f, 0f), new Vector4(0.3f, 0f, 0f)),
            Test.MildRainWithRainbow => (new Vector4(0f, 1f, 0.25f, 0f), new Vector4(0.3f, 0f, 1f)),
            Test.Rainstorm => (new Vector4(0f, 1f, 1f, 1f), new Vector4(1f, 0f, 0f)),
            Test.SnowWithoutSnowfall => (new Vector4(1f, 0f, 0.1f, 0f), Vector4.zero),
            Test.LightSnowfall => (new Vector4(1f, 0f, 0.33f, 0.1f), new Vector4(0f, 0.35f, 0f)),
            Test.HeavySnowfall => (new Vector4(1f, 0f, 0.75f, 0.3f), new Vector4(0f, 1f, 0f)),
            _ => (Vector4.zero, Vector4.zero)
        };
        Head(sky, drops, settling ? 8f : 0f);
        settling &= weather != sky || falling != drops;
    }

    // Everything changes at the same speed. In 0 seconds it is there at once.
    void Head(Vector4 sky, Vector4 drops, float seconds)
    {
        for (int i = 0; i < 4; i++)
        {
            weather[i] = seconds > 0f ? Step(weather[i], sky[i], seconds) : sky[i];
            falling[i] = seconds > 0f ? Step(falling[i], drops[i], seconds) : drops[i];
        }
        Apply();
    }

    static float Step(float now, float goal, float seconds) => Mathf.MoveTowards(now, goal, Time.deltaTime / seconds);

    // Picks what the sky does next within the season.
    void NextSpell()
    {
        spellLeft = Random.Range(25f, 60f);
        float dice = Random.value;
        nextWeather = nextFalling = Vector4.zero;
        if (season == Season.Rainy)
        {
            bool storm = dice < 0.35f, mild = !storm && dice < 0.8f;
            bool rainbow = !storm && Random.value < 0.45f && (mild || hasRained);
            nextWeather = new Vector4(0f, 1f, storm ? 1f : rainbow ? 0.25f : mild ? 0.6f : 0.3f, storm ? 1f : 0f);
            nextFalling = new Vector4(storm ? 1f : mild ? 0.3f : 0f, 0f, rainbow ? 1f : 0f);
            hasRained |= storm || mild;
        }
        else if (season == Season.Winter)
        {
            float flakes = dice < 0.4f ? 1f : dice < 0.7f ? 0.35f : 0f; // Heavy, light or none.
            nextWeather = new Vector4(1f, 0f, flakes * 0.65f + 0.1f, flakes * 0.3f);
            nextFalling = new Vector4(0f, flakes, 0f);
        }
    }

    void Apply()
    {
        // Heavy rain falls faster and is blown sideways. The way fallen so far is summed up, so nothing jumps when the wind turns.
        Vector3 rainSpeed = new(1.2f + 5f * weather.w, -13f - 5f * weather.w, 0.5f + 2f * weather.w);
        Vector3 snowSpeed = new(0.5f + 1.5f * weather.w, -1.5f, 0.3f);
        rainMoved = Wrap(rainMoved + rainSpeed * Time.deltaTime);
        snowMoved = Wrap(snowMoved + snowSpeed * Time.deltaTime);

        Shader.SetGlobalVector(WeatherId, weather);
        Shader.SetGlobalVector(FallingId, falling);
        Shader.SetGlobalVector(BoxId, Box);
        Shader.SetGlobalVector(RainMovedId, rainMoved);
        Shader.SetGlobalVector(SnowMovedId, snowMoved);
        Shader.SetGlobalVector(RainDirectionId, rainSpeed.normalized);
        rain.enabled = falling.x > 0f;
        snowfall.enabled = falling.y > 0f;
    }

    // The sounds of the weather, and the lightning of a rainstorm. Snowstorms and mild rain stay below the limit for that.
    void Storm()
    {
        float storm = Mathf.InverseLerp(0.3f, 1f, weather.w);
        bool talking = story != null && story.IsTalking; // Then the words come first.
        loudness = Mathf.MoveTowards(loudness, !GameSounds.IsAwake ? 0f : talking ? 0.3f : 1f, Time.deltaTime * 1.2f);
        rainSound.volume = storm * 0.55f * loudness;
        windSound.volume = storm * 0.6f * loudness;
        thunderSound.volume = loudness;
        float flakes = falling.y * weather.x;
        sunnySound.volume = Mathf.Clamp01(1f - weather.z * 2f) * (1f - weather.x) * (1f - Mathf.Clamp01(falling.x * 4f)) * 0.35f * loudness;
        mildRainSound.volume = Mathf.Clamp01(falling.x / 0.3f) * (1f - storm) * 0.5f * loudness;
        winterSound.volume = weather.x * (1f - flakes) * 0.35f * loudness;
        snowfallSound.volume = flakes * 0.4f * loudness;

        if (storm > 0.6f && (strikeIn -= Time.deltaTime) <= 0f)
        {
            strikeIn = Random.Range(lightningEvery.x, lightningEvery.y);
            strikeDistance = Random.Range(150f, 900f);
            thunderIn = strikeDistance / 343f; // Sound needs its time.
            sinceStrike = 0f;
            // Somewhere ahead, so most bolts are seen.
            float angle = (Camera.main.transform.eulerAngles.y + Random.Range(-75f, 75f)) * Mathf.Deg2Rad;
            bolt = new Vector4(Mathf.Sin(angle), Mathf.Cos(angle), 0f, Random.Range(1, 500));
        }

        // Two quick flashes that fade out.
        float flash = Mathf.Exp(-sinceStrike * 9f) + (sinceStrike > 0.16f ? 0.7f * Mathf.Exp(-(sinceStrike - 0.16f) * 6f) : 0f);
        float far = Mathf.InverseLerp(150f, 900f, strikeDistance);
        bolt.z = sinceStrike < 1.2f ? flash * Mathf.Lerp(1f, 0.55f, far) : 0f;
        sinceStrike += Time.deltaTime;
        Shader.SetGlobalVector(LightningId, bolt);

        if (thunderIn >= 0f && (thunderIn -= Time.deltaTime) < 0f)
        {
            thunderSound.pitch = Random.Range(0.88f, 1.08f);
            thunderSound.PlayOneShot(thunder[Mathf.Min((int)(far * thunder.Length), thunder.Length - 1)], Mathf.Lerp(1f, 0.55f, far));
        }
    }

    static Vector3 Wrap(Vector3 p) => new(Mathf.Repeat(p.x, Box.x), Mathf.Repeat(p.y, Box.y), Mathf.Repeat(p.z, Box.z));

    // Draws the houses and the shop from above into a map of heights. Everything below them stays dry and free of snow.
    // They are looked up by name, because generating the village replaces them.
    void MapRoofs()
    {
        Transform village = transform.parent.Find("Generated");
        Transform[] buildings = { village.Find("Houses"), village.Find("SoupShop"), transform.parent.Find("Cabin") };
        const int size = 2048;
        var bounds = new Bounds();
        foreach (Transform building in buildings)
        foreach (var part in building.GetComponentsInChildren<MeshRenderer>())
        {
            if (bounds.size == Vector3.zero) bounds = part.bounds;
            else bounds.Encapsulate(part.bounds);
        }
        float pixels = size / (Mathf.Max(bounds.size.x, bounds.size.z) + 1f);
        Shader.SetGlobalVector(AreaId, new Vector4(bounds.min.x - 0.5f, bounds.min.z - 0.5f, pixels, size));

        roofs = new RenderTexture(size, size, 0, RenderTextureFormat.RFloat) { name = "Roofs" };
        var material = new Material(roofHeight);
        var commands = new CommandBuffer();
        commands.SetRenderTarget(roofs);
        commands.ClearRenderTarget(false, true, new Color(-1000f, 0f, 0f));
        foreach (Transform building in buildings)
        foreach (var part in building.GetComponentsInChildren<MeshFilter>())
            for (int i = 0; i < part.sharedMesh.subMeshCount; i++)
                commands.DrawMesh(part.sharedMesh, part.transform.localToWorldMatrix, material, i);
        Graphics.ExecuteCommandBuffer(commands);
        commands.Release();
        CoreUtils.Destroy(material);
        Shader.SetGlobalTexture(MapId, roofs);
    }
}
