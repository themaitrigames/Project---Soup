using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Sends random villagers to the soup shop, one for every free stool at most.</summary>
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
    [Tooltip("Seconds a customer waits at the counter.")]
    [SerializeField] Vector2 patience = new Vector2(60f, 100f);

    [Header("Set by the village generator")]
    [SerializeField] Route[] routes;
    [SerializeField] Transform[] seats;

    readonly List<Transform> free = new List<Transform>();
    System.Random random;
    Transform player;
    float wait;

    public void SetPlaces(Route[] newRoutes, Transform[] newSeats)
    {
        routes = newRoutes;
        seats = newSeats;
    }

    void Start()
    {
        random = new System.Random();
        free.AddRange(seats);
        var walker = FindAnyObjectByType<FirstPersonPlayer>();
        if (walker != null) player = walker.transform;
    }

    void Update()
    {
        wait -= Time.deltaTime;
        if (wait > 0f || free.Count == 0) return;
        wait = Roll(interval);

        Transform seat = free[random.Next(free.Count)];
        free.Remove(seat);
        var customer = new GameObject("Customer").AddComponent<Customer>();
        customer.transform.SetParent(transform, false);
        customer.gameObject.layer = 2; // Ignore Raycast, so nobody walks on somebody else's head.
        var body = customer.gameObject.AddComponent<CapsuleCollider>();
        body.radius = 0.25f;
        body.height = 1.7f;
        body.center = Vector3.up * 0.86f;
        customer.Begin(library.CreateVillager(random, customer.transform), routes[random.Next(routes.Length)].points, seat, bubble, player, Roll(patience), random);
        customer.left += c => free.Add(c.Seat);
    }

    float Roll(Vector2 range) => Mathf.Lerp(range.x, range.y, (float)random.NextDouble());
}
