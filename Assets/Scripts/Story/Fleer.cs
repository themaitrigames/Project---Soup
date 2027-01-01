using UnityEngine;

/// <summary>A villager who runs out of the burning village. Some trip on the way and get up again.</summary>
public class Fleer : Villager
{
    Vector3[] way;
    int next;
    float wait, tripIn;

    public void Begin(CharacterRig body, Vector3[] points, float delay, float trip, System.Random random)
    {
        Setup(body, null, random);
        way = points;
        wait = delay;
        tripIn = trip;
        next = 1;
        turn = Heading(way[1] - way[0]);
        transform.SetPositionAndRotation(OnGround(way[0]), Quaternion.Euler(0f, turn, 0f));
        Hurry();
    }

    protected override void Flee() { }

    void Update()
    {
        if (IsDown()) return;
        if ((wait -= Time.deltaTime) > 0f || next == way.Length)
        {
            Stop();
            return;
        }
        if (tripIn > 0f && (tripIn -= Time.deltaTime) <= 0f) Fall(transform.position + Vector3.up * 1.3f, transform.forward * 2.5f);
        else if (WalkTo(way[next])) next++;
        Face();
    }
}
