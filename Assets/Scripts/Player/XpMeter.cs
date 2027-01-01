using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>A star with the player's level, and how far it is to the next one.</summary>
public class XpMeter : MonoBehaviour
{
    [SerializeField] Image fill;
    [SerializeField] TMP_Text levelText, xpText;
    [Tooltip("Where the groove starts and ends in the picture, from 0 to 1.")]
    [SerializeField] float from, to;

    SoupMenu menu;
    int level;
    float shown;

    public void Show(SoupMenu shownMenu) => menu = shownMenu;

    void Update()
    {
        if (menu == null) return;
        // Fills up to the end before a new level starts from nothing.
        shown = Mathf.MoveTowards(shown, menu.Level > level && level > 0 ? 1f : menu.Progress, Time.deltaTime * 0.9f);
        if (level == 0) level = menu.Level;
        if (menu.Level > level && shown >= 1f)
        {
            level++;
            shown = menu.Level == level && menu.IsTopLevel ? 1f : 0f;
        }
        fill.fillAmount = Mathf.Lerp(from, to, shown);
        levelText.text = level.ToString();
        xpText.text = menu.IsTopLevel ? "Top level" : $"{menu.LevelXp} / {menu.NextXp} XP";
    }
}
