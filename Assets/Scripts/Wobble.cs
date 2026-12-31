using UnityEngine;

/// <summary>Squashes a thing for a moment, after which it wobbles back into shape.</summary>
public class Wobble : MonoBehaviour
{
    Vector3 shape;
    float amount, time;

    public static void Squash(Transform thing, float amount)
    {
        if (!thing.TryGetComponent(out Wobble wobble)) wobble = thing.gameObject.AddComponent<Wobble>();
        else if (wobble.enabled) thing.localScale = wobble.shape;
        wobble.shape = thing.localScale;
        wobble.amount = amount;
        wobble.time = 0f;
        wobble.enabled = true;
    }

    void Update()
    {
        time += Time.deltaTime;
        float x = amount * Mathf.Exp(-8f * time) * Mathf.Sin(30f * time + 0.6f);
        transform.localScale = Vector3.Scale(shape, new Vector3(1f + 0.5f * x, 1f - x, 1f + 0.5f * x));
        if (time < 0.6f) return;
        transform.localScale = shape;
        enabled = false;
    }
}
