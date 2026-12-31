using UnityEngine;
using UnityEngine.UI;

/// <summary>The dot in the middle of the screen. It grows when there is something to use.</summary>
public class PlayerHud : MonoBehaviour
{
    [SerializeField] Image dot;

    bool aiming;

    public void ShowAim(bool possible) => aiming = possible;

    void Update() => dot.rectTransform.localScale = Vector3.one * Mathf.Lerp(dot.rectTransform.localScale.x, aiming ? 2.2f : 1f, 1f - Mathf.Exp(-18f * Time.deltaTime));
}
