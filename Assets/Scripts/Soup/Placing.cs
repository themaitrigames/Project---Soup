using UnityEngine;

/// <summary>Finds out whether there is room to put something down without overlapping anything.</summary>
public static class Placing
{
    static readonly Collider[] near = new Collider[64];

    /// <summary>
    /// Whether an upright round thing fits here. "gap" is how far above the surface it starts, so the surface is not in the way.
    /// </summary>
    public static bool IsFree(Vector3 point, Quaternion turn, float radius, float height, float gap)
    {
        // Vegetables have a collider that is only for aiming, so their own size counts instead.
        int count = Physics.OverlapSphereNonAlloc(point, radius + 0.5f, near, Physics.AllLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            if (!near[i].TryGetComponent(out Vegetable other) || !other.IsPicked) continue;
            Vector3 away = Quaternion.Inverse(turn) * (other.transform.position - point);
            if (away.y > -0.1f && away.y < height + 0.1f && new Vector2(away.x, away.z).magnitude < radius + other.Room) return false;
        }

        // Four boxes across each other are nearly round.
        const float angle = 22.5f * Mathf.Deg2Rad;
        var half = new Vector3(radius * Mathf.Cos(angle), (height - gap) * 0.5f, radius * Mathf.Sin(angle));
        Vector3 middle = point + turn * Vector3.up * (gap + half.y);
        for (int k = 0; k < 4; k++)
        {
            count = Physics.OverlapBoxNonAlloc(middle, half, near, turn * Quaternion.Euler(0f, 45f * k, 0f), Physics.AllLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (near[i] is not TerrainCollider && !near[i].TryGetComponent(out Vegetable _)) return false;
        }
        return true;
    }
}
