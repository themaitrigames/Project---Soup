using System.Collections.Generic;
using UnityEngine;

/// <summary>Breaks a cottage into pieces that fall down. What is close to the ground stays standing.</summary>
public static class FallingHouse
{
    const float Piece = 1.5f, Ruin = 0.75f; // Size of a piece, and how high the ruin stays, in metres.

    class Part
    {
        public readonly List<Vector3> vertices = new List<Vector3>(), normals = new List<Vector3>();
        public readonly List<Vector2> uvs = new List<Vector2>();
        public readonly SortedDictionary<int, List<int>> triangles = new SortedDictionary<int, List<int>>(); // By material.
        public readonly Dictionary<int, int> taken = new Dictionary<int, int>(); // From the vertices of the house.
    }

    /// <summary>The pieces go below "parent". Destroy their meshes with it, see OwnMesh. The house itself is hidden.</summary>
    public static void Collapse(MeshRenderer house, MaterialPropertyBlock[] looks, Transform parent)
    {
        Mesh mesh = house.GetComponent<MeshFilter>().sharedMesh;
        Vector3[] vertices = mesh.vertices, normals = mesh.normals;
        Vector2[] uvs = mesh.uv;
        var parts = new Dictionary<Vector3Int, Part>();
        for (int material = 0; material < mesh.subMeshCount; material++)
        {
            int[] triangles = mesh.GetTriangles(material);
            for (int i = 0; i < triangles.Length; i += 3)
            {
                Vector3 middle = (vertices[triangles[i]] + vertices[triangles[i + 1]] + vertices[triangles[i + 2]]) / 3f;
                Vector3Int cell = Vector3Int.FloorToInt(middle / Piece);
                if (!parts.TryGetValue(cell, out Part part)) parts[cell] = part = new Part();
                if (!part.triangles.TryGetValue(material, out List<int> list)) part.triangles[material] = list = new List<int>();
                int a = Take(triangles[i]), b = Take(triangles[i + 1]), c = Take(triangles[i + 2]);
                list.AddRange(new[] { a, b, c, a, c, b }); // Walls are thin, so both sides are seen now.

                int Take(int vertex)
                {
                    if (part.taken.TryGetValue(vertex, out int index)) return index;
                    part.taken[vertex] = index = part.vertices.Count;
                    part.vertices.Add(vertices[vertex]);
                    part.normals.Add(normals[vertex]);
                    part.uvs.Add(uvs[vertex]);
                    return index;
                }
            }
        }
        foreach (Part part in parts.Values) Drop(part, house, looks, parent);
        house.enabled = false;
        foreach (Collider body in house.GetComponents<Collider>()) body.enabled = false;
    }

    static void Drop(Part part, MeshRenderer house, MaterialPropertyBlock[] looks, Transform parent)
    {
        var bounds = new Bounds(part.vertices[0], Vector3.zero);
        foreach (Vector3 vertex in part.vertices) bounds.Encapsulate(vertex);
        for (int i = 0; i < part.vertices.Count; i++) part.vertices[i] -= bounds.center;

        var mesh = new Mesh { name = "Piece" };
        mesh.SetVertices(part.vertices);
        mesh.SetNormals(part.normals);
        mesh.SetUVs(0, part.uvs);
        mesh.subMeshCount = part.triangles.Count;
        var materials = new List<Material>();
        foreach (KeyValuePair<int, List<int>> list in part.triangles)
        {
            mesh.SetTriangles(list.Value, materials.Count);
            materials.Add(house.sharedMaterials[list.Key]);
        }
        mesh.RecalculateTangents();

        var piece = new GameObject("Piece") { layer = 2 }; // Ignore Raycast, so nobody climbs on it.
        piece.transform.SetParent(parent, false);
        piece.transform.SetPositionAndRotation(house.transform.TransformPoint(bounds.center), house.transform.rotation);
        piece.AddComponent<MeshFilter>().sharedMesh = mesh;
        piece.AddComponent<OwnMesh>();
        var renderer = piece.AddComponent<MeshRenderer>();
        renderer.sharedMaterials = materials.ToArray();
        int index = 0;
        foreach (int material in part.triangles.Keys) renderer.SetPropertyBlock(looks[material], index++);
        if (bounds.center.y < Ruin) return;

        piece.AddComponent<BoxCollider>().size = Vector3.Max(bounds.size * 0.6f, Vector3.one * 0.08f); // Smaller, so they do not push each other apart.
        var body = piece.AddComponent<Rigidbody>();
        body.mass = 30f;
        body.maxDepenetrationVelocity = 1f;
        Vector3 inward = house.transform.TransformDirection(new Vector3(-bounds.center.x, 0f, -bounds.center.z));
        body.linearVelocity = inward * 0.35f + Random.insideUnitSphere * 0.8f + Vector3.down * (0.4f * bounds.center.y);
        body.angularVelocity = Random.insideUnitSphere * 1.6f;
    }
}
