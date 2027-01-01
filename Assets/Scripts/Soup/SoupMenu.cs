using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The menu board on the front of the shop. Selling soup gives XP, and with the XP level and some money the player can put
/// more soups on the menu. The others are locked: they cannot be made and nobody asks for them.
/// </summary>
public class SoupMenu : MonoBehaviour, IUsable
{
    public const int SoupXp = 10; // For every bowl sold.
    const int FirstXp = 80, MoreXp = 40; // To get to level 2, and how much more every next level takes.

    [Tooltip("In the order of the board.")]
    [SerializeField] SoupRecipe[] recipes;
    [Tooltip("The locked row of every soup on the board.")]
    [SerializeField] GameObject[] lockedRows;

    readonly List<SoupRecipe> unlocked = new List<SoupRecipe>();
    MenuPanel panel;
    int topLevel;

    public IReadOnlyList<SoupRecipe> Recipes => recipes;

    public int Level { get; private set; } = 1;

    /// <summary>The XP since the last level, and how much the next level takes.</summary>
    public int LevelXp { get; private set; }

    public int NextXp => FirstXp + MoreXp * (Level - 1);

    public bool IsTopLevel => Level >= topLevel;

    /// <summary>From 0 to 1, on the way to the next level.</summary>
    public float Progress => IsTopLevel ? 1f : (float)LevelXp / NextXp;

    void Awake()
    {
        foreach (SoupRecipe recipe in recipes)
        {
            topLevel = Mathf.Max(topLevel, recipe.level);
            if (recipe.level <= 1) unlocked.Add(recipe);
        }
        ShowRows();
    }

    void Start() => panel = FindAnyObjectByType<MenuPanel>(FindObjectsInactive.Include);

    public bool IsUnlocked(SoupRecipe recipe) => unlocked.Contains(recipe);

    public SoupRecipe RandomSoup(System.Random random) => unlocked[random.Next(unlocked.Count)];

    /// <summary>Rice has to be ground, so these soups need the mill next to the shop to work.</summary>
    public bool NeedsMill(SoupRecipe recipe) => recipe.Needed(Ingredient.Rice) > 0 && FindAnyObjectByType<GrainMill>() == null;

    public bool CanUnlock(SoupRecipe recipe, FirstPersonHands hands) => !IsUnlocked(recipe) && Level >= recipe.level && hands.Money >= recipe.cost && !NeedsMill(recipe);

    public void Unlock(SoupRecipe recipe, FirstPersonHands hands)
    {
        if (!CanUnlock(recipe, hands)) return;
        hands.Pay(recipe.cost);
        unlocked.Add(recipe);
        ShowRows();
    }

    public void AddXp(int xp)
    {
        if (IsTopLevel) return;
        LevelXp += xp;
        while (!IsTopLevel && LevelXp >= NextXp)
        {
            LevelXp -= NextXp;
            Level++;
        }
    }

    void ShowRows()
    {
        for (int i = 0; i < recipes.Length; i++) lockedRows[i].SetActive(!IsUnlocked(recipes[i]));
    }

    public string Hint(FirstPersonHands hands, out bool possible)
    {
        possible = true;
        return "Open the menu";
    }

    public void Use(FirstPersonHands hands) => panel.Open(this, hands);
}
