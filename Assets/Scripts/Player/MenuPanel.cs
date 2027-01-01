using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>The panel of the menu board, where new soups are unlocked. The player stands still while it is open.</summary>
public class MenuPanel : MonoBehaviour
{
    [Serializable]
    struct Row
    {
        public TMP_Text title, price, note, cost;
        public Image soup;
        public Image[] ingredients;
        public GameObject locked;
        public Button button;
    }

    [SerializeField] InputActionReference cancel;
    [SerializeField] TMP_Text money;
    [SerializeField] XpMeter xp;
    [SerializeField] Button close;
    [SerializeField] Row[] rows;
    [Tooltip("In the order of the Ingredient enum.")]
    [SerializeField] Sprite[] pictures;

    SoupMenu menu;
    FirstPersonHands hands;
    FirstPersonPlayer player;

    void Awake()
    {
        close.onClick.AddListener(Close);
        for (int i = 0; i < rows.Length; i++)
        {
            int index = i;
            rows[i].button.onClick.AddListener(() =>
            {
                menu.Unlock(menu.Recipes[index], hands);
                Fill();
                Select();
            });
        }
    }

    public void Open(SoupMenu opened, FirstPersonHands user)
    {
        menu = opened;
        hands = user;
        player = user.GetComponentInParent<FirstPersonPlayer>();
        gameObject.SetActive(true);
        player.enabled = false; // Also turns off its actions and frees the mouse.
        xp.Show(menu);
        Fill();
        Select();
    }

    void Close()
    {
        gameObject.SetActive(false);
        player.enabled = true;
    }

    void Update()
    {
        Fill(); // A customer can still pay at the window.
        if (cancel.action.WasPressedThisFrame()) Close();
    }

    // For a gamepad: the first soup that can be unlocked, or else the way out.
    void Select()
    {
        Button first = Array.Find(rows, row => row.button.gameObject.activeSelf && row.button.interactable).button;
        EventSystem.current.SetSelectedGameObject((first != null ? first : close).gameObject);
    }

    void Fill()
    {
        money.text = "$" + hands.Money;
        for (int i = 0; i < rows.Length; i++)
        {
            Row row = rows[i];
            SoupRecipe recipe = menu.Recipes[i];
            bool unlocked = menu.IsUnlocked(recipe), mill = menu.NeedsMill(recipe), open = !mill && menu.Level >= recipe.level;
            row.title.text = recipe.title;
            row.price.text = "Sells for $" + recipe.price;
            row.soup.color = recipe.color;
            for (int k = 0; k < row.ingredients.Length; k++)
            {
                bool needed = k < recipe.ingredients.Length;
                row.ingredients[k].gameObject.SetActive(needed);
                if (needed) row.ingredients[k].sprite = pictures[(int)recipe.ingredients[k].ingredient];
            }
            row.locked.SetActive(!unlocked && !open);
            row.note.text = unlocked ? "On the menu" : mill ? "Mill is broken" : open ? "" : "Level " + recipe.level;
            row.button.gameObject.SetActive(!unlocked && open);
            row.button.interactable = menu.CanUnlock(recipe, hands);
            row.cost.text = "Unlock $" + recipe.cost;
        }
    }
}
