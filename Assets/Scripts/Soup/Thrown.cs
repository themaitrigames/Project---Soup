using UnityEngine;

/// <summary>Something the player can throw.</summary>
public interface IThrowable
{
    /// <summary>Turns on the collider it flies with.</summary>
    void Loosen();

    /// <summary>It lies still, where the player can get it.</summary>
    void Land();

    /// <summary>It ended up where the player cannot get it, like in the river or on a roof.</summary>
    void Lost();
}

/// <summary>On a thing while it flies and rolls. Villagers who are hit by it fall over.</summary>
public class Thrown : MonoBehaviour
{
    const float HardEnough = 3f; // In metres per second.
    const float TooHigh = 2.1f, TooDeep = -0.95f; // Above the terrain, and as deep as the player can wade.

    Rigidbody body;
    Vector3 velocity; // Before the last physics step.
    float age, still;

    public static void Throw(IThrowable thing, Vector3 velocity, Vector3 spin)
    {
        GameObject item = ((Component)thing).gameObject;
        thing.Loosen();
        var thrown = item.AddComponent<Thrown>();
        Rigidbody body = thrown.body = item.AddComponent<Rigidbody>();
        body.mass = 1f;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        body.excludeLayers = LayerMask.GetMask("Player");
        body.angularDamping = 1.5f;
        body.maxAngularVelocity = 30f;
        body.sleepThreshold = 0f;
        body.linearVelocity = thrown.velocity = velocity;
        body.angularVelocity = spin;
    }

    /// <summary>Stops physics when somebody takes the thing.</summary>
    public static void Catch(GameObject item)
    {
        if (item.TryGetComponent(out Thrown thrown)) thrown.Stop();
    }

    void Stop()
    {
        body.interpolation = RigidbodyInterpolation.None;
        body.isKinematic = true;
        Destroy(body);
        Destroy(this);
        enabled = false;
    }

    void FixedUpdate()
    {
        velocity = body.linearVelocity;
        age += Time.deltaTime;
        still = velocity.magnitude < 0.12f ? still + Time.deltaTime : 0f;
        bool gone = transform.position.y < -8f;
        if (still < 0.4f && age < 12f && !gone) return;

        Stop();
        Terrain terrain = Terrain.activeTerrain;
        float ground = terrain == null ? 0f : terrain.SampleHeight(transform.position) + terrain.transform.position.y;
        var thing = GetComponent<IThrowable>();
        if (gone || transform.position.y < TooDeep || transform.position.y > ground + TooHigh) thing.Lost();
        else thing.Land();
    }

    void OnCollisionEnter(Collision collision)
    {
        if (!enabled || velocity.magnitude < HardEnough) return;
        var villager = collision.collider.GetComponentInParent<Villager>();
        if (villager == null) return;
        Vector3 push = Vector3.ProjectOnPlane(velocity, Vector3.up).normalized * Mathf.Clamp(velocity.magnitude * 0.3f, 2.5f, 4.5f);
        villager.Fall(collision.GetContact(0).point, push + Vector3.up);
    }

    // It does not stay lying on somebody who is going to get up.
    void OnCollisionStay(Collision collision)
    {
        if (collision.gameObject.layer == 2 || collision.collider.gameObject.layer == 2) still = 0f;
    }
}
