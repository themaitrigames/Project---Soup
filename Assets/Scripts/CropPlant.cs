using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Makes the potatoes, corn cobs, cabbage heads or rice tufts of a crop pickable. They are found in the plant's
/// own mesh, by the part of the crop texture they use.
/// </summary>
public class CropPlant : Plant
{
    const int Tufts = 8; // Rice plants stand together in tufts.

    [SerializeField] Ingredient kind;
    [Tooltip("What the inside looks like when it is cut.")]
    [SerializeField] Material inside;
    [Tooltip("What the outside looks like once it is picked. The colour of its shadows is not that of a green field.")]
    [SerializeField] Material outside;
    [Tooltip("Half the length it has once it is picked, in metres. Bigger ones shrink to this, so they fit in a hand.")]
    [SerializeField] float mostLength = 0.1f;

    // Where the vegetables are in a mesh. Plants with the same mesh share this.
    class Layout
    {
        public int[] owner; // The vegetable every vertex belongs to, or -1.
        public int count;
        public readonly List<Shape> shapes = new List<Shape>();
    }

    struct Shape
    {
        public Vector3 center, half;
        public Quaternion turn; // Long ones lie along z, with the tip in front.
    }

    static readonly Dictionary<Mesh, Layout> layouts = new Dictionary<Mesh, Layout>();

    MeshFilter[] versions;
    Mesh[] originals;
    readonly HashSet<int> picked = new HashSet<int>();

    bool IsLong => kind is Ingredient.Corn or Ingredient.Rice;

    void Start()
    {
        versions = GetComponentsInChildren<MeshFilter>(); // The near one is first.
        originals = System.Array.ConvertAll(versions, version => version.sharedMesh);
        Layout layout = LayoutOf(originals[0]);
        for (int i = 0; i < layout.count; i++)
        {
            Shape shape = layout.shapes[i];
            Vector3 half = shape.half;

            // Nothing bumps into it, and villagers do not step on it.
            var child = new GameObject(kind.ToString()) { layer = 2 };
            child.transform.SetParent(transform, false);
            child.transform.localPosition = shape.center;
            child.transform.localRotation = shape.turn;
            var body = child.AddComponent<SphereCollider>();
            body.radius = Mathf.Max(half.x, half.y, half.z * 0.7f);
            body.excludeLayers = ~0;
            float radius = IsLong ? Mathf.Min(half.x, half.y) : Mathf.Max(half.x, half.y, half.z);
            if (kind == Ingredient.Rice) radius *= 0.4f; // The hand holds the stalks together.
            child.AddComponent<Vegetable>().Setup(this, i, kind, 1f, radius, IsLong ? half.z : 0f, mostLength, inside);
        }
    }

    void OnDestroy()
    {
        for (int i = 0; versions != null && i < versions.Length; i++)
            if (versions[i] != null && versions[i].sharedMesh != originals[i]) Destroy(versions[i].sharedMesh);
    }

    internal override Mesh Copy(int index, out Material[] materials)
    {
        materials = new[] { outside, outside };

        Mesh plant = originals[0];
        Layout layout = LayoutOf(plant);
        var points = new List<Vector3>();
        plant.GetVertices(points);
        Vector3 center = layout.shapes[index].center;
        Quaternion turn = Quaternion.Inverse(layout.shapes[index].turn);
        Vector3[] normals = plant.normals;
        Vector2[] uvs = plant.uv;
        var places = new int[points.Count];
        var ownPoints = new List<Vector3>();
        var ownNormals = new List<Vector3>();
        var ownUvs = new List<Vector2>();
        for (int v = 0; v < points.Count; v++)
        {
            if (layout.owner[v] != index) continue;
            places[v] = ownPoints.Count;
            ownPoints.Add(turn * (points[v] - center));
            ownNormals.Add(turn * normals[v]);
            ownUvs.Add(uvs[v]);
        }
        var indices = new List<int>();
        foreach (int v in plant.triangles)
            if (layout.owner[v] == index) indices.Add(places[v]);

        var mesh = new Mesh { name = kind.ToString(), subMeshCount = 2 };
        mesh.SetVertices(ownPoints);
        mesh.SetNormals(ownNormals);
        mesh.SetUVs(0, ownUvs);
        mesh.SetTriangles(indices, kind == Ingredient.Rice ? 0 : 1);
        return mesh;
    }

    internal override void Remove(int index)
    {
        picked.Add(index);
        for (int i = 0; i < versions.Length; i++)
        {
            if (versions[i].sharedMesh == originals[i]) versions[i].sharedMesh = Instantiate(originals[i]);
            Layout layout = LayoutOf(originals[i]);
            var indices = new List<int>();
            foreach (int v in originals[i].triangles)
                if (!picked.Contains(layout.owner[v])) indices.Add(v);
            versions[i].sharedMesh.SetTriangles(indices, 0, false);
        }
    }

    // ---------------------------------------------------------------- Finding them

    static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

    Shape ShapeOf(Layout layout, Vector3[] points, int index)
    {
        Bounds bounds = default;
        Vector3 first = Vector3.zero, last = Vector3.zero;
        bool any = false;
        for (int v = 0; v < points.Length; v++)
        {
            if (layout.owner[v] != index) continue;
            if (!any)
            {
                bounds = new Bounds(points[v], Vector3.zero);
                first = points[v];
            }
            any = true;
            bounds.Encapsulate(points[v]);
            last = points[v];
        }
        var shape = new Shape { center = bounds.center, turn = !IsLong ? Quaternion.identity : Quaternion.LookRotation(kind == Ingredient.Rice ? Vector3.up : last - first, Vector3.right) };
        for (int v = 0; v < points.Length; v++)
            if (layout.owner[v] == index) shape.half = Vector3.Max(shape.half, Abs(Quaternion.Inverse(shape.turn) * (points[v] - shape.center)));
        return shape;
    }

    Layout LayoutOf(Mesh mesh)
    {
        if (layouts.TryGetValue(mesh, out Layout layout)) return layout;

        // Triangles that hang together, also where only the texture has a seam, are one island.
        Vector3[] points = mesh.vertices;
        Vector2[] uvs = mesh.uv;
        int[] triangles = mesh.triangles;
        var next = new int[points.Length];
        var known = new Dictionary<Vector3, int>();
        for (int v = 0; v < next.Length; v++) next[v] = v;
        for (int v = 0; v < next.Length; v++)
        {
            if (float.IsNaN(points[v].x + points[v].y + points[v].z)) continue;
            if (known.TryGetValue(points[v], out int same)) Join(v, same);
            else known.Add(points[v], v);
        }
        for (int t = 0; t < triangles.Length; t += 3)
        {
            Join(triangles[t], triangles[t + 1]);
            Join(triangles[t], triangles[t + 2]);
        }
        var islands = new Dictionary<int, List<int>>();
        var ordered = new List<List<int>>();
        for (int v = 0; v < next.Length; v++)
        {
            if (!islands.TryGetValue(Root(v), out List<int> island))
            {
                islands.Add(Root(v), island = new List<int>());
                ordered.Add(island);
            }
            island.Add(v);
        }

        layout = new Layout { owner = new int[points.Length] };
        System.Array.Fill(layout.owner, -1);
        for (int i = 0; i < ordered.Count; i++)
        {
            Vector3 middle = Vector3.zero;
            Vector2 uv = Vector2.zero;
            foreach (int v in ordered[i])
            {
                middle += points[v] / ordered[i].Count;
                uv += uvs[v] / ordered[i].Count;
            }
            int owner = -1;
            if (kind == Ingredient.Rice) owner = i * Tufts / ordered.Count;
            else if (kind == Ingredient.Cabbage) owner = new Vector2(middle.x, middle.z).magnitude < 0.12f ? 0 : -1; // The leaves around the head stay.
            else if (uv.y > 0.5f && (int)(uv.x * 4f) == (kind == Ingredient.Corn ? 0 : 2)) owner = layout.count;
            if (owner < 0) continue;
            foreach (int v in ordered[i]) layout.owner[v] = owner;
            layout.count = Mathf.Max(layout.count, owner + 1);
        }
        for (int i = 0; i < layout.count; i++) layout.shapes.Add(ShapeOf(layout, points, i));
        layouts.Add(mesh, layout);
        return layout;

        int Root(int v)
        {
            while (next[v] != v) v = next[v] = next[next[v]];
            return v;
        }

        void Join(int a, int b)
        {
            a = Root(a);
            b = Root(b);
            next[Mathf.Max(a, b)] = Mathf.Min(a, b);
        }
    }
}
