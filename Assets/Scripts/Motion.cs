using UnityEngine;

/// <summary>Curves for snappy movement, from 0 to 1.</summary>
public static class Ease
{
    /// <summary>Pulls back a little first, then goes.</summary>
    public static float Windup(float t) => (t < 0.5f ? 4f * t * t * t : 1f - 4f * (1f - t) * (1f - t) * (1f - t)) - 0.1f * Mathf.Sin(Mathf.Min(t / 0.45f, 1f) * Mathf.PI) * (1f - t);

    /// <summary>Pulls back first and arrives at full speed, for a hit.</summary>
    public static float Hit(float t) => t * t * (2.7f * t - 1.7f);

    /// <summary>Starts fast, goes a little too far and comes back.</summary>
    public static float Overshoot(float t) => 1f + 2.4f * (t - 1f) * (t - 1f) * (t - 1f) + 1.4f * (t - 1f) * (t - 1f);

    /// <summary>Like Overshoot, but starts gently.</summary>
    public static float Settle(float t) => Overshoot(t * t * (3f - 2f * t));
}

/// <summary>A value that is pulled to its target by a spring, and swings a little past it.</summary>
public struct Spring
{
    const float Step = 1f / 120f;

    public Vector3 value, velocity;

    public void Follow(Vector3 target, float stiffness, float damping, float time)
    {
        for (float left = Mathf.Min(time, 0.1f); left > 0f; left -= Step)
        {
            float t = Mathf.Min(left, Step);
            velocity += ((target - value) * stiffness - velocity * damping) * t;
            value += velocity * t;
        }
    }
}
