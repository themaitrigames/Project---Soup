using System.Collections.Generic;
using UnityEngine;

/// <summary>A villager who strolls from one house to another over the village paths, sometimes past the shop, and stops now and then.</summary>
public class Roamer : Villager
{
    CustomerSpawner.Route[] routes;
    System.Random random;
    readonly List<Vector3> trip = new List<Vector3>();
    int from, home, next; // The houses they come from and go to, and where on the way they are.
    float lane, pause;

    public void Begin(CharacterRig body, CustomerSpawner.Route[] paths, Transform lookAt, System.Random numbers)
    {
        Setup(body, lookAt, numbers);
        routes = paths;
        random = numbers;
        lane = Roll(0.2f, 0.7f);
        home = random.Next(routes.Length);
        PlanTrip();
        next = random.Next(1, trip.Count); // Already on the way when the game starts.
        transform.position = OnGround(Beside(next - 1));
        turn = Heading(trip[next] - trip[next - 1]);
        transform.rotation = Quaternion.Euler(0f, turn, 0f);
    }

    // From this house to where the paths meet, or all the way to the shop, and from there to another house.
    void PlanTrip()
    {
        from = home;
        home = (home + random.Next(1, routes.Length)) % routes.Length;
        Vector3[] there = routes[from].points, back = routes[home].points;
        int leave = there.Length - 1, join = back.Length - 1;
        if (random.NextDouble() < 0.6)
        {
            for (int i = 0; i < there.Length; i++)
            {
                int nearest = 0;
                for (int k = 1; k < back.Length; k++)
                    if (Vector3.Distance(back[k], there[i]) < Vector3.Distance(back[nearest], there[i])) nearest = k;
                if (Vector3.Distance(back[nearest], there[i]) > 1.6f) continue;
                leave = i;
                join = nearest;
                break;
            }
        }
        trip.Clear();
        for (int i = 0; i <= leave; i++) trip.Add(there[i]);
        for (int k = join; k >= 0; k--) trip.Add(back[k]);
    }

    // Everyone walks on the right side of the path.
    Vector3 Beside(int i)
    {
        Vector3 along = trip[Mathf.Min(i + 1, trip.Count - 1)] - trip[Mathf.Max(i - 1, 0)];
        return trip[i] + Vector3.Cross(Vector3.up, along).normalized * (i == 0 || i == trip.Count - 1 ? 0f : lane);
    }

    // Home, to the house on the side where the player is not.
    protected override void Flee()
    {
        pause = 0f;
        int nearest = Nearest(trip), before = Mathf.Max(nearest - 2, 0), after = Mathf.Min(nearest + 2, trip.Count - 1);
        Vector3 here = transform.position, away = here - player.position;
        bool back = Vector3.Dot((trip[before] - here).normalized, away) > Vector3.Dot((trip[after] - here).normalized, away);
        if (back)
        {
            trip.Reverse();
            nearest = trip.Count - 1 - nearest;
            home = from;
        }
        next = Mathf.Min(nearest + 1, trip.Count - 1);
    }

    void Update()
    {
        if (IsDown()) return;
        if (pause > 0f)
        {
            pause -= Time.deltaTime;
            Stop();
            if (pause <= 0f && !rig.gameObject.activeSelf)
            {
                // Out of the door again.
                PlanTrip();
                next = 1;
                CalmDown();
                Show(true);
            }
        }
        else if (WalkTo(Beside(next)))
        {
            if (++next == trip.Count)
            {
                Show(false);
                pause = Roll(4f, 14f);
            }
            else if (random.NextDouble() < 0.07) pause = Roll(2f, 6f);
        }
        Face();
    }

    void Show(bool outside)
    {
        rig.gameObject.SetActive(outside);
        GetComponent<Collider>().enabled = outside;
    }

    protected override void LateUpdate()
    {
        if (rig.gameObject.activeSelf) base.LateUpdate();
    }

    float Roll(float from, float to) => Mathf.Lerp(from, to, (float)random.NextDouble());
}
