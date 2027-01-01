using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Sends random villagers to the soup shop, one for every free spot at the serving window at most, and lets others roam the village.</summary>
public class CustomerSpawner : MonoBehaviour
{
    [Serializable]
    public class Route
    {
        public Vector3[] points; // From a villager's home to the shop.
    }

    [SerializeField] CharacterLibrary library;
    [SerializeField] GameObject bubble;
    [Tooltip("Seconds between two customers setting off.")]
    [SerializeField] Vector2 interval = new Vector2(5f, 14f);
    [Tooltip("Seconds a customer waits at the serving window.")]
    [SerializeField] Vector2 patience = new Vector2(60f, 100f);

    [Tooltip("Villagers who only stroll around.")]
    [SerializeField] int roamers = 14;

    [Header("Set by the village generator")]
    [SerializeField] Route[] routes;
    [SerializeField] Transform[] spots;

    readonly List<Transform> free = new List<Transform>();
    System.Random random;
    SoupMenu menu;
    Transform player;
    float wait;

    public void SetPlaces(Route[] newRoutes, Transform[] newSpots)
    {
        routes = newRoutes;
        spots = newSpots;
    }

    void Start()
    {
        random = new System.Random();
        free.AddRange(spots);
        menu = FindAnyObjectByType<SoupMenu>();
        var walker = FindAnyObjectByType<FirstPersonPlayer>();
        if (walker != null) player = walker.transform;
        for (int i = 0; i < roamers; i++)
        {
            var roamer = Create<Roamer>("Roamer");
            roamer.Begin(library.CreateVillager(random, roamer.transform), routes, player, random);
        }
    }

    void Update()
    {
        wait -= Time.deltaTime;
        if (wait > 0f || free.Count == 0) return;
        wait = Roll(interval);

        Transform spot = free[random.Next(free.Count)];
        free.Remove(spot);
        var customer = Create<Customer>("Customer");
        customer.Begin(library.CreateVillager(random, customer.transform), routes[random.Next(routes.Length)].points, spot, bubble, menu.RandomSoup(random), player, Roll(patience), random);
        customer.left += c => free.Add(c.Spot);
    }

    T Create<T>(string title) where T : Villager
    {
        var villager = new GameObject(title).AddComponent<T>();
        villager.transform.SetParent(transform, false);
        villager.gameObject.layer = 2; // Ignore Raycast, so nobody walks on somebody else's head.
        var body = villager.gameObject.AddComponent<CapsuleCollider>();
        body.radius = 0.25f;
        body.height = 1.7f;
        body.center = Vector3.up * 0.86f;
        return villager;
    }

    float Roll(Vector2 range) => Mathf.Lerp(range.x, range.y, (float)random.NextDouble());
}
