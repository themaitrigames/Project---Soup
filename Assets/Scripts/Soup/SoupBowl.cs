using System;
using System.Collections;
using UnityEngine;

/// <summary>A bowl to take away. It gets soup from the pot, and then a cap.</summary>
public class SoupBowl : MonoBehaviour, IUsable, IThrowable
{
    [SerializeField] Renderer surface;
    [SerializeField] Transform cap;

    Material material, capMaterial;
    BoxCollider body; // Only once it has been thrown or put down.

    /// <summary>The soup in it, or null when it is empty.</summary>
    public SoupRecipe Soup { get; private set; }

    public bool IsPacked { get; private set; }

    void Awake()
    {
        surface.enabled = false;
        cap.gameObject.SetActive(false);
    }

    public void Pour(SoupRecipe soup)
    {
        Soup = soup;
        surface.enabled = true;
        material = surface.material;
        material.SetColor("_BaseColor", soup.color);
        StartCoroutine(Rise());
    }

    // The soup comes up from the bottom.
    IEnumerator Rise()
    {
        Vector3 full = surface.transform.localPosition, size = surface.transform.localScale;
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.45f)
        {
            float s = Ease.Overshoot(t);
            surface.transform.localPosition = full + Vector3.down * (0.05f * (1f - s));
            surface.transform.localScale = size * Mathf.LerpUnclamped(0.55f, 1f, Mathf.Min(s, 1f));
            yield return null;
        }
        surface.transform.localPosition = full;
        surface.transform.localScale = size;
    }

    /// <summary>Puts a cap on, that comes from "from". Every soup has its own colour of cap.</summary>
    public void Pack(Vector3 from, Action whenClosed)
    {
        IsPacked = true;
        capMaterial = cap.GetComponent<Renderer>().material;
        capMaterial.SetColor("_BaseColor", Soup.capColor);
        StartCoroutine(Close(from, whenClosed));
    }

    IEnumerator Close(Vector3 from, Action whenClosed)
    {
        Vector3 home = cap.localPosition;
        cap.gameObject.SetActive(true);
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.35f)
        {
            float s = t * t * (3f - 2f * t);
            cap.position = Vector3.Lerp(from, transform.TransformPoint(home), s) + Vector3.up * (0.1f * Mathf.Sin(s * Mathf.PI));
            yield return null;
        }
        cap.localPosition = home;
        Wobble.Squash(cap, 0.5f);
        whenClosed();
    }

    // ---------------------------------------------------------------- On the window shelf or a storage rack, or after a throw

    public string Hint(FirstPersonHands hands, out bool possible)
    {
        possible = hands.IsEmpty;
        return possible ? "Take the bowl" : "Your hands are full";
    }

    public void Use(FirstPersonHands hands) => hands.ReachFor(transform.position, () =>
    {
        if (!body.enabled) return; // A customer was faster.
        body.enabled = false;
        transform.SetParent(null, true); // Off the storage rack.
        hands.TakeBowl(this);
    });

    public void Loosen()
    {
        if (body == null)
        {
            body = gameObject.AddComponent<BoxCollider>();
            body.center = Vector3.up * 0.05f;
            body.size = new Vector3(0.19f, 0.1f, 0.19f);
        }
        body.enabled = true;
    }

    /// <summary>A customer takes it.</summary>
    public void Hold()
    {
        if (body != null) body.enabled = false;
    }

    public void Land() { }

    public void Lost() => Destroy(gameObject);

    // Without a cap, the soup is gone.
    void OnCollisionEnter()
    {
        if (IsPacked) return;
        Soup = null;
        surface.enabled = false;
    }

    void OnDestroy()
    {
        Destroy(material);
        Destroy(capMaterial);
    }
}
