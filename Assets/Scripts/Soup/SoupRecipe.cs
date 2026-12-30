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

    public int Needed(Ingredient ingredient)
    {
        foreach (Amount amount in ingredients)
            if (amount.ingredient == ingredient) return amount.count;
        return 0;
    }
}
