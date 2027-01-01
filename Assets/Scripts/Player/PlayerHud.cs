using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// What is drawn over the game. Only the dot is always there. The hint, the board of the pot, and the price tag
/// with the money and the XP meter fade in when there is something to say.
/// </summary>
public class PlayerHud : MonoBehaviour
{
    const float MoneySeconds = 3f, GainSeconds = 1.6f;

    /// <summary>A picture of something on the board, and its faint shape for when it is missing.</summary>
    [Serializable]
    struct Picture
    {
        public Sprite there, missing;
    }

    /// <summary>A place on the board. The soup is only for bowls and has the colour of the recipe.</summary>
    [Serializable]
    struct Place
    {
        public Image picture, soup;
    }

    [SerializeField] InputActionAsset actions;
    [SerializeField] Image dot;

    [Header("Hint")]
    [SerializeField] CanvasGroup hint;
    [SerializeField] GameObject key;
    [SerializeField] TMP_Text keyText, hintText;

    [Header("Pot")]
    [SerializeField] CanvasGroup pot;
    [SerializeField] TMP_Text potTitle;
    [SerializeField] Place[] places;
    [Tooltip("In the order of the Ingredient enum.")]
    [SerializeField] Picture[] ingredients;
    [SerializeField] Picture bowl;
    [SerializeField] GameObject clock;
    [SerializeField] Image clockFill;

    [Header("Money")]
    [SerializeField] CanvasGroup money;
    [SerializeField] TMP_Text moneyText, gainText;
    [SerializeField] XpMeter xp;

    InputActionMap map;
    InputAction interact;
    SoupPot lookedAt;
    bool aiming, hinting, gamepad;
    float paid = 100f; // Seconds since the last payment.
    Vector2 gainPlace;

    void Awake()
    {
        map = actions.FindActionMap("Player", true);
        interact = map.FindAction("Interact", true);
        gainPlace = gainText.rectTransform.anchoredPosition;
        hint.alpha = pot.alpha = money.alpha = 0f;
        NameKey();
    }

    /// <summary>Makes the dot grow, and shows a hint if there is one. The key is only shown when pressing it does something.</summary>
    public void ShowAim(bool possible, string text, bool usable)
    {
        aiming = possible;
        hinting = !string.IsNullOrEmpty(text);
        if (!hinting) return; // The old text stays while it fades out.
        hintText.text = text;
        key.SetActive(usable);
    }

    /// <summary>The pot the player looks at, or null.</summary>
    public void ShowPot(SoupPot looked) => lookedAt = looked;

    public void SetMoney(int total) => moneyText.text = "$" + total;

    public void ShowMoney(int total, int gain, SoupMenu menu)
    {
        xp.Show(menu);
        SetMoney(total);
        gainText.text = "+$" + gain;
        paid = 0f;
    }

    void Update()
    {
        dot.rectTransform.localScale = Vector3.one * Mathf.Lerp(dot.rectTransform.localScale.x, aiming ? 1.7f : 1f, 1f - Mathf.Exp(-18f * Time.deltaTime));

        SoupRecipe recipe = lookedAt != null ? lookedAt.Recipe : null;
        if (recipe != null) FillBoard(recipe);
        paid += Time.deltaTime;
        Fade(hint, hinting);
        Fade(pot, recipe != null);
        Fade(money, paid < MoneySeconds);

        // What was paid floats up and away.
        float t = Mathf.Clamp01(paid / GainSeconds);
        gainText.rectTransform.anchoredPosition = gainPlace + Vector2.up * (34f * t * (2f - t));
        gainText.alpha = Mathf.Clamp01((1f - t) * 2.5f);

        // The name of the button on what the player uses now.
        foreach (InputAction action in map)
        {
            if (action.activeControl == null || action.activeControl.device is Gamepad == gamepad) continue;
            gamepad = !gamepad;
            NameKey();
            break;
        }
    }

    // The bowls that are left, or else the ingredients, with the clock next to them while they cook.
    void FillBoard(SoupRecipe recipe)
    {
        potTitle.text = recipe.title;
        int used = 0;
        if (lookedAt.Bowls > 0)
        {
            for (int i = 0; i < recipe.bowls; i++) Fill(used++, bowl, i < lookedAt.Bowls, recipe);
        }
        else
        {
            foreach (SoupRecipe.Amount amount in recipe.ingredients)
                for (int i = 0; i < amount.count; i++) Fill(used++, ingredients[(int)amount.ingredient], i < lookedAt.Has(amount.ingredient), null);
        }
        for (int i = used; i < places.Length; i++) places[i].picture.gameObject.SetActive(false);
        clock.SetActive(lookedAt.IsCooking);
        clockFill.fillAmount = lookedAt.Done;
    }

    void Fill(int index, Picture picture, bool there, SoupRecipe soup)
    {
        if (index >= places.Length) return;
        Place place = places[index];
        place.picture.gameObject.SetActive(true);
        place.picture.sprite = there ? picture.there : picture.missing;
        place.soup.enabled = there && soup != null;
        if (soup != null) place.soup.color = soup.color;
    }

    void NameKey() => keyText.text = interact.GetBindingDisplayString(InputBinding.MaskByGroup(gamepad ? "Gamepad" : "Keyboard&Mouse"), InputBinding.DisplayStringOptions.DontIncludeInteractions);

    static void Fade(CanvasGroup card, bool shown) => card.alpha = Mathf.MoveTowards(card.alpha, shown ? 1f : 0f, Time.deltaTime * (shown ? 8f : 4f));
}
