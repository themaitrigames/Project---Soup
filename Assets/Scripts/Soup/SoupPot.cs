using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A pot on the stove. Pour in a bucket of water, put in the cut or ground ingredients of a recipe one by one and it starts to cook. When it is done,
/// bowls can be filled from it until it is empty. The next soup needs new water. Only soups that are on the menu can be made.
/// </summary>
public class SoupPot : MonoBehaviour, IUsable
{
    static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

    [SerializeField] SoupRecipe[] recipes;
    [SerializeField] SoupMenu menu;
    [Tooltip("The surface of the water or soup.")]
    [SerializeField] Renderer surface;
    [SerializeField] ParticleSystem steam;
    [SerializeField] Color water = new Color(0.62f, 0.82f, 0.86f);
    [Tooltip("How far the surface sinks when the pot is empty.")]
    [SerializeField] float depth = 0.2f;

    readonly Dictionary<Ingredient, int> contents = new Dictionary<Ingredient, int>();
    SoupRecipe soup; // Set while cooking and while there is soup left.
    float cooked;
    int bowls;
    bool hasWater;
    Material material;
    Vector3 full;
    float level, splash = 10f; // Splash: seconds since something last went in or out.

    bool Ready => soup != null && cooked >= soup.cookingSeconds;

    void Start()
    {
        material = surface.material;
        full = surface.transform.localPosition;
        SetSteam(0f);
    }

    void OnDestroy() => Destroy(material);

    void Update()
    {
        if (soup != null && !Ready)
        {
            cooked += Time.deltaTime;
            if (Ready)
            {
                bowls = soup.bowls;
                GameSounds.Play(Sound.SoupReady, 0.7f);
            }
        }
        float done = soup == null ? 0f : Mathf.Clamp01(cooked / soup.cookingSeconds);
        material.SetColor(BaseColor, Color.Lerp(water, soup != null ? soup.color : water, Mathf.SmoothStep(0f, 1f, done * 1.4f)));

        // A little simmering, and the level drops with every bowl.
        level = Mathf.MoveTowards(level, Ready ? (float)bowls / soup.bowls : hasWater ? 1f : 0f, Time.deltaTime * 0.8f);
        surface.enabled = level > 0f;
        float simmer = soup != null && !Ready ? 0.004f * Mathf.Sin(Time.time * 13f) : 0f;
        splash += Time.deltaTime;
        simmer += 0.022f * Mathf.Exp(-3.5f * splash) * Mathf.Sin(splash * 17f);
        surface.transform.localPosition = full + Vector3.up * (simmer - depth * (1f - level));
        SetSteam(soup == null ? 0f : Ready ? 4f : 7f);
    }

    void SetSteam(float rate)
    {
        ParticleSystem.EmissionModule emission = steam.emission;
        emission.rateOverTime = rate;
    }

    public string Hint(FirstPersonHands hands, out bool possible)
    {
        possible = false;
        if (Ready)
        {
            if (hands.Bowl == null || hands.Bowl.Soup != null) return "Needs an empty bowl";
            possible = true;
            return "Fill the bowl";
        }
        if (soup != null) return null;

        if (!hasWater)
        {
            possible = hands.Bucket is WaterBucket { IsFull: true };
            return possible ? "Pour the water in" : "Needs a bucket of water";
        }

        // See if what the player holds leads to a soup.
        if (hands.Bowl != null) return "Your hands are full";
        if (Choose(hands, out Ingredient ingredient, out _))
        {
            possible = true;
            return $"Add the {Name(ingredient)}";
        }
        if (hands.Item != null && !System.Array.Exists(recipes, recipe => menu.IsUnlocked(recipe) && recipe.Needed(hands.Item.Kind) > 0)) return "No soup on your menu needs this";
        if (hands.Item != null && !hands.Item.IsReady) return hands.Item.Kind == Ingredient.Rice ? "Grind it in the mill first" : hands.Item.Kind == Ingredient.Corn ? "Cut or grind it first" : "Cut it first";
        if (contents.Count == 0) return "Ready for ingredients";
        return hands.Item != null ? "Needs " + Missing(Goal()) : null;
    }

    /// <summary>The soup in the pot, or the first one that can still be made of what is in it. Null if nothing is in it.</summary>
    public SoupRecipe Recipe => soup != null ? soup : contents.Count > 0 ? Goal() : null;

    public bool IsCooking => soup != null && !Ready;

    public bool HasWater => hasWater;

    /// <summary>How far the soup is, from 0 to 1.</summary>
    public float Done => soup != null ? Mathf.Clamp01(cooked / soup.cookingSeconds) : 0f;

    /// <summary>How many bowls are left. 0 until the soup is ready.</summary>
    public int Bowls => Ready ? bowls : 0;

    /// <summary>How many of an ingredient are in the pot.</summary>
    public int Has(Ingredient ingredient) => soup != null ? soup.Needed(ingredient) : Count(ingredient);

    public void Use(FirstPersonHands hands)
    {
        if (!hasWater) hands.ReachFor(surface.transform.position + Vector3.up * 0.3f, () => PourWater(hands), "L");
        else if (Ready) hands.ReachFor(surface.transform.position + Vector3.up * 0.08f, () => Fill(hands));
        else if (Choose(hands, out Ingredient ingredient, out _)) hands.ReachFor(surface.transform.position + Vector3.up * 0.3f, () => Add(hands, ingredient));
    }

    void PourWater(FirstPersonHands hands)
    {
        if (hasWater || hands.Bucket is not WaterBucket { IsFull: true } bucket) return;
        bucket.SetFull(false);
        hasWater = true;
        splash = 0f;
        GameSounds.Play(Sound.Splash);
        Wobble.Squash(transform, 0.05f);
    }

    void Fill(FirstPersonHands hands)
    {
        if (!Ready || hands.Bowl == null || hands.Bowl.Soup != null) return;
        hands.Bowl.Pour(soup);
        GameSounds.Play(Sound.Splash, 0.6f);
        splash = 0f;
        if (--bowls > 0) return;
        soup = null;
        hasWater = false;
        cooked = 0f;
    }

    void Add(FirstPersonHands hands, Ingredient ingredient)
    {
        if (!hands.Holds(ingredient)) return;
        Vegetable item = hands.GiveItem();
        item.Pour();
        contents[ingredient] = Count(ingredient) + 1;
        StartCoroutine(FallIn(item.transform));

        foreach (SoupRecipe recipe in recipes)
        {
            if (!IsComplete(recipe)) continue;
            soup = recipe;
            cooked = 0f;
            contents.Clear();
            return;
        }
    }

    IEnumerator FallIn(Transform item)
    {
        Vector3 from = item.position, to = surface.transform.position + new Vector3(Random.Range(-0.15f, 0.15f), -0.02f, Random.Range(-0.15f, 0.15f));
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.32f)
        {
            item.position = Vector3.Lerp(from, to, t) + Vector3.up * (0.12f * Mathf.Sin(t * Mathf.PI));
            item.Rotate(0f, 260f * Time.deltaTime, 0f);
            yield return null;
        }
        splash = 0f;
        GameSounds.Play(Sound.Splash, 0.5f);
        Wobble.Squash(transform, 0.035f);
        for (float t = 0f; t < 1f; t += Time.deltaTime / 1.2f) // Bobs, then sinks.
        {
            item.position = to + Vector3.up * (0.02f * Mathf.Sin(t * 14f) * (1f - t) - 0.14f * t * t);
            yield return null;
        }
        Destroy(item.gameObject);
    }

    int Count(Ingredient ingredient) => contents.TryGetValue(ingredient, out int count) ? count : 0;

    bool IsComplete(SoupRecipe recipe)
    {
        foreach (SoupRecipe.Amount amount in recipe.ingredients)
            if (Count(amount.ingredient) != amount.count) return false;
        return Fits(recipe);
    }

    // Whether what is in the pot can still become this soup.
    bool Fits(SoupRecipe recipe)
    {
        if (!menu.IsUnlocked(recipe)) return false;
        foreach (KeyValuePair<Ingredient, int> item in contents)
            if (item.Value > recipe.Needed(item.Key)) return false;
        return true;
    }

    SoupRecipe Goal() => System.Array.Find(recipes, Fits) ?? recipes[0];

    bool Choose(FirstPersonHands hands, out Ingredient ingredient, out SoupRecipe recipe)
    {
        foreach (SoupRecipe candidate in recipes)
        {
            if (!Fits(candidate)) continue;
            foreach (SoupRecipe.Amount amount in candidate.ingredients)
            {
                if (Count(amount.ingredient) >= amount.count || !hands.Holds(amount.ingredient)) continue;
                ingredient = amount.ingredient;
                recipe = candidate;
                return true;
            }
        }
        ingredient = default;
        recipe = null;
        return false;
    }

    string Missing(SoupRecipe recipe)
    {
        var parts = new List<string>();
        foreach (SoupRecipe.Amount amount in recipe.ingredients)
        {
            int missing = amount.count - Count(amount.ingredient);
            if (missing > 0) parts.Add($"{missing} {Name(amount.ingredient)}{(missing == 1 ? "" : amount.ingredient is Ingredient.Corn or Ingredient.Rice ? "" : amount.ingredient == Ingredient.Cabbage ? "s" : "es")}");
        }
        return string.Join(" and ", parts);
    }

    static string Name(Ingredient ingredient) => ingredient.ToString().ToLowerInvariant();
}
