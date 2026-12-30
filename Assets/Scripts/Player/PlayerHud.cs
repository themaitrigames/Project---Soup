using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>The few things on screen: the dot, a hint for what can be used, the basket and the coins.</summary>
public class PlayerHud : MonoBehaviour
{
    [SerializeField] Image dot;
    [SerializeField] TMP_Text hint, basket, coins, earned;
    [SerializeField] Color possibleColor = Color.white, impossibleColor = new Color(1f, 1f, 1f, 0.6f);

    int coinCount;
    float shownCoins, earnedAge = 10f, coinPop;
    bool aiming;
    Vector2 earnedPlace;

    void Awake() => earnedPlace = earned.rectTransform.anchoredPosition;

    public void ShowHint(string text, bool possible)
    {
        aiming = text != null;
        if (hint.text != (text ?? "")) hint.text = text ?? "";
        hint.color = possible ? possibleColor : impossibleColor;
    }

    public void ShowBasket(int count, int capacity) => basket.text = $"{count}/{capacity}";

    public void ShowCoins(int total, int price, int tip)
    {
        coinCount = total;
        coinPop = 1f;
        earned.text = tip > 0 ? $"+{price}  <size=70%>+{tip} quick tip!</size>" : $"+{price}";
        earnedAge = 0f;
    }

    void Update()
    {
        dot.rectTransform.localScale = Vector3.one * Mathf.Lerp(dot.rectTransform.localScale.x, aiming ? 2.2f : 1f, 1f - Mathf.Exp(-18f * Time.deltaTime));

        shownCoins = Mathf.MoveTowards(shownCoins, coinCount, Time.deltaTime * 25f);
        coins.text = Mathf.RoundToInt(shownCoins).ToString();
        coinPop = Mathf.MoveTowards(coinPop, 0f, Time.deltaTime * 3f);
        coins.rectTransform.localScale = Vector3.one * (1f + 0.3f * Mathf.Sin(coinPop * Mathf.PI));

        earnedAge += Time.deltaTime;
        earned.alpha = Mathf.Clamp01(2.2f - earnedAge);
        earned.rectTransform.anchoredPosition = earnedPlace + Vector2.up * (14f * (1f - Mathf.Exp(-3f * earnedAge)));
    }
}
