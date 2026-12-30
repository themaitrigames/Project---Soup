using UnityEngine;

/// <summary>A bowl with soup in it.</summary>
public class SoupBowl : MonoBehaviour
{
    [SerializeField] Renderer surface;

    Vector3 full, size;
    Material material;

    public SoupRecipe Soup { get; private set; }

    /// <summary>How much soup is left, from 1 to 0.</summary>
    public float Fill
    {
        set
        {
            float left = Mathf.Clamp01(value);
            surface.enabled = left > 0.02f;
            surface.transform.localPosition = full + Vector3.down * (0.05f * (1f - left));
            surface.transform.localScale = size * Mathf.Lerp(0.55f, 1f, left);
        }
    }

    public void Pour(SoupRecipe soup)
    {
        Soup = soup;
        full = surface.transform.localPosition;
        size = surface.transform.localScale;
        material = surface.material;
        material.SetColor("_BaseColor", soup.color);
    }

    void OnDestroy() => Destroy(material);
}
