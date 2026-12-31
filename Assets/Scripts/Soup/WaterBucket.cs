using UnityEngine;

/// <summary>A bucket only for water. It is filled at the river and emptied into the pot.</summary>
public class WaterBucket : Bucket
{
    [SerializeField] Renderer water;

    public bool IsFull { get; private set; }

    void Start() => SetFull(false);

    public void SetFull(bool full)
    {
        IsFull = full;
        water.enabled = full;
    }

    public override string Hint(FirstPersonHands hands, out bool possible)
    {
        possible = hands.IsEmpty;
        return possible ? "Pick up the water bucket" : "Your hands are full";
    }

    public override void Use(FirstPersonHands hands) => hands.ReachFor(transform.position + transform.up * 0.15f, () => hands.TakeBucket(this), "L");

    // The water is gone when it is thrown.
    public override void Loosen()
    {
        base.Loosen();
        SetFull(false);
    }
}
