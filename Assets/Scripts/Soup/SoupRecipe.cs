using System;
using UnityEngine;

public enum Ingredient { Tomato, Potato, Cabbage, Corn, Rice }

/// <summary>What goes into a soup and what it is worth.</summary>
[CreateAssetMenu(menuName = "Soup Recipe")]
public class SoupRecipe : ScriptableObject
{
    [Serializable]
    public struct Amount
    {
        public Ingredient ingredient;
        public int count;
    }

    public string title;
    public Amount[] ingredients;
    public float cookingSeconds = 15f;
    public int bowls = 4;
    public int price = 10;
    public Color color = new Color(0.9f, 0.3f, 0.12f);
    [Tooltip("The cap of a packed bowl. Different enough to tell the soups apart in the shade.")]
    public Color capColor = new Color(0.886f, 0.227f, 0.18f);

    [Header("On the menu")]
    [Tooltip("The XP level the player needs to unlock it. Soups of level 1 are on the menu from the start.")]
    public int level = 1;
    [Tooltip("What unlocking costs, in $.")]
    public int cost;
    [Tooltip("The bubble over a customer who wants it.")]
    public Texture2D bubble;

    public int Needed(Ingredient ingredient)
    {
        foreach (Amount amount in ingredients)
            if (amount.ingredient == ingredient) return amount.count;
        return 0;
    }
}
