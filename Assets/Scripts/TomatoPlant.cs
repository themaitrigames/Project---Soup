using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

/// <summary>
/// Builds a random, smooth and chubby tomato plant. The same seed always gives the same plant,
/// and plants with the same seed share their meshes. In game, every tomato can be picked: see Tomato.
/// </summary>
[NoAutoStaticsCleanup] // Plants free their shared meshes themselves in OnDisable.
[ExecuteAlways]
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class TomatoPlant : MonoBehaviour
{
    // Submesh order, which is also the material order on the MeshRenderer.
    const int Stem = 0, Leaf = 1, Fruit = 2;

    [SerializeField] int seed = 1;
    [Tooltip("Mesh Filters that get the medium and far versions of the plant. The LOD Group shows them by distance.")]
    [SerializeField] MeshFilter[] lighterVersions = new MeshFilter[0];

    class TomatoInfo
    {
        public Vector3 center;
        public float radius, ripeness;
        public RangeInt vertices; // In the full version.
        public readonly RangeInt[,] triangles = new RangeInt[3, 3]; // By version and part.
    }

    class SharedMeshes
    {
        public (int seed, int picked) key;
        public readonly Mesh[] versions = new Mesh[3];
        public List<TomatoInfo> tomatoes = new List<TomatoInfo>();
        public int users;
    }

    static readonly Dictionary<(int, int), SharedMeshes> sharedMeshes = new Dictionary<(int, int), SharedMeshes>();

    // Working space, reused by every build.
    static readonly List<Vector3> vertices = new List<Vector3>();
    static readonly List<Vector2> uvs = new List<Vector2>();
    static readonly List<int>[] triangles = { new List<int>(), new List<int>(), new List<int>() };
    System.Random random;
    SharedMeshes shared;
    int builtSeed;
    int picked; // One bit per picked tomato. A plant never has more than 24.
    bool hasTomatoes;
    int tomatoCount; // Tomatoes added so far to the version being built.
    bool started;
    int detail; // Version being built: 0 full, 1 medium, 2 far.

    /// <summary>Rebuilds this plant from the given seed, with all its tomatoes back on.</summary>
    public void Generate(int newSeed)
    {
        seed = newSeed;
        picked = 0;
        hasTomatoes = false;
        if (isActiveAndEnabled) Build(); // Otherwise it builds when enabled.
    }

    void OnEnable()
    {
        // In game, a new plant waits for Start, so code that spawns it can call Generate
        // first without the default seed being built for nothing.
        if (started || !Application.isPlaying) Build();
    }

    void Start()
    {
        started = true;
        Build();
    }

    void OnDisable()
    {
        Release(shared);
        shared = null;
    }

#if UNITY_EDITOR
    bool seedChanged;

    void Reset() => seed = Random.Range(0, 100000);

    void OnValidate() => seedChanged = true;

    void Update()
    {
        if (seedChanged) Build();
    }

    [ContextMenu("Randomize")]
    void Randomize()
    {
        UnityEditor.Undo.RecordObject(this, "Randomize Tomato Plant");
        Generate(Random.Range(0, 100000));
        UnityEditor.EditorUtility.SetDirty(this);
    }
#endif

    void Build()
    {
#if UNITY_EDITOR
        seedChanged = false;
#endif
        if (seed != builtSeed)
        {
            builtSeed = seed;
            picked = 0;
            hasTomatoes = false;
        }
        UseMeshes();
        if (!hasTomatoes && Application.IsPlaying(this)) CreateTomatoes();
    }

    // Shows the shared meshes for this seed and these picked tomatoes, making them if no other plant has.
    void UseMeshes()
    {
        SharedMeshes old = shared;
        if (old != null && old.key == (seed, picked)) return;

        if (!sharedMeshes.TryGetValue((seed, picked), out shared))
        {
            shared = new SharedMeshes { key = (seed, picked) };
            sharedMeshes.Add(shared.key, shared);
        }
        shared.users++;

        // After a pick, copying the old meshes is much faster than building new ones.
        bool canCopy = old != null && old.key.seed == seed;
        if (canCopy) shared.tomatoes = old.tomatoes;

        int versions = Mathf.Min(1 + lighterVersions.Length, shared.versions.Length);
        for (detail = 0; detail < versions; detail++)
        {
            Mesh mesh = shared.versions[detail];
            if (mesh == null)
            {
                if (canCopy) mesh = Instantiate(old.versions[detail]);
                else BuildMesh(mesh = new Mesh());
                mesh.name = $"Tomato Plant {seed} LOD{detail}";
                mesh.hideFlags = HideFlags.DontSave;
                HidePicked(mesh);
                shared.versions[detail] = mesh;
            }
            MeshFilter filter = detail == 0 ? GetComponent<MeshFilter>() : lighterVersions[detail - 1];
            filter.sharedMesh = mesh;
        }
        Release(old);
    }

    // Stops using the shared meshes, and frees them if no other plant needs them.
    static void Release(SharedMeshes unused)
    {
        if (unused == null || --unused.users > 0) return;
        sharedMeshes.Remove(unused.key);
        foreach (Mesh mesh in unused.versions)
        {
            if (Application.isPlaying) Destroy(mesh);
            else DestroyImmediate(mesh);
        }
    }

    // Collapses the triangles of picked tomatoes, so they are no longer drawn.
    void HidePicked(Mesh mesh)
    {
        if (picked == 0) return;
        for (int part = Leaf; part <= Fruit; part++)
        {
            List<int> indices = triangles[part];
            mesh.GetTriangles(indices, part);
            for (int i = 0; i < shared.tomatoes.Count; i++)
            {
                if ((picked & (1 << i)) == 0) continue;
                RangeInt range = shared.tomatoes[i].triangles[detail, part];
                for (int t = range.start; t < range.end; t++) indices[t] = 0;
            }
            mesh.SetTriangles(indices, part, false);
        }
    }

    // Adds a collider with a Tomato component for every tomato on the plant.
    void CreateTomatoes()
    {
        hasTomatoes = true;
        foreach (Tomato old in GetComponentsInChildren<Tomato>(true)) Destroy(old.gameObject);

        for (int i = 0; i < shared.tomatoes.Count; i++)
        {
            TomatoInfo info = shared.tomatoes[i];
            var child = new GameObject("Tomato");
            child.layer = gameObject.layer;
            child.transform.SetParent(transform, false);
            child.transform.localPosition = info.center;
            child.AddComponent<SphereCollider>().radius = info.radius;
            child.AddComponent<Tomato>().Setup(this, i, info.ripeness);
        }
    }

    /// <summary>Removes a tomato from the plant's own meshes and returns a separate mesh of it.</summary>
    internal Mesh TakeTomato(int index, out Material[] materials)
    {
        Material[] all = GetComponent<MeshRenderer>().sharedMaterials;
        materials = new[] { all[Leaf], all[Fruit] };

        TomatoInfo info = shared.tomatoes[index];
        Mesh plant = shared.versions[0];
        int start = info.vertices.start, count = info.vertices.length;
        var positions = new List<Vector3>();
        var normals = new List<Vector3>();
        var tangents = new List<Vector4>();
        var coordinates = new List<Vector2>();
        plant.GetVertices(positions);
        plant.GetNormals(normals);
        plant.GetTangents(tangents);
        plant.GetUVs(0, coordinates);
        for (int i = start; i < start + count; i++) positions[i] -= info.center;

        var mesh = new Mesh { name = "Tomato", subMeshCount = 2 };
        mesh.SetVertices(positions, start, count);
        mesh.SetNormals(normals, start, count);
        mesh.SetTangents(tangents, start, count);
        mesh.SetUVs(0, coordinates, start, count);
        for (int part = Leaf; part <= Fruit; part++)
        {
            RangeInt range = info.triangles[0, part];
            List<int> indices = triangles[part];
            plant.GetTriangles(indices, part);
            indices = indices.GetRange(range.start, range.length);
            for (int i = 0; i < indices.Count; i++) indices[i] -= start;
            mesh.SetTriangles(indices, part - Leaf);
        }

        picked |= 1 << index;
        if (isActiveAndEnabled) UseMeshes();
        return mesh;
    }

    void BuildMesh(Mesh mesh)
    {
        // Every version draws the same random numbers in the same order, so their shapes match.
        random = new System.Random(seed);
        tomatoCount = 0;
        vertices.Clear();
        uvs.Clear();
        foreach (var list in triangles) list.Clear();

        AddPlant();

        mesh.Clear();
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uvs);
        mesh.subMeshCount = triangles.Length;
        for (int i = 0; i < triangles.Length; i++) mesh.SetTriangles(triangles[i], i);
        mesh.RecalculateNormals();
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
    }

    // Picks a value for the version being built.
    int ByDetail(int full, int medium, int far) => detail == 0 ? full : detail == 1 ? medium : far;

    void AddPlant()
    {
        float height = Range(0.85f, 1.15f);
        int nodes = random.Next(11, 14);
        var points = new Vector3[nodes + 1];
        var radii = new float[nodes + 1];
        Vector3 wander = Vector3.zero;
        for (int i = 0; i <= nodes; i++)
        {
            float t = (float)i / nodes;
            points[i] = wander + Vector3.up * (height * t);
            radii[i] = Mathf.Lerp(0.027f, 0.009f, t);
            wander += new Vector3(Range(-0.02f, 0.02f), 0f, Range(-0.02f, 0.02f));
        }
        AddMainStem(points, radii);

        float angle = Range(0f, 360f);
        int shoots = 0;
        for (int i = 1; i < nodes; i++)
        {
            float t = (float)i / nodes;
            if (points[i].y < 0.25f) continue; // Bare stem at the bottom keeps leaves off the ground.

            // Leaves spiral up the stem and get shorter and more upright near the top.
            angle += 137.5f + Range(-15f, 15f);
            AddLeaf(points[i], angle, Mathf.Lerp(0.34f, 0.17f, t) * Range(0.9f, 1.1f), Mathf.Lerp(28f, 55f, t), t);

            if (i % 2 == 0 && points[i].y > 0.38f && t < 0.8f)
                AddBunch(points[i], angle + 180f + Range(-40f, 40f), t);
            else if (shoots < 3 && t < 0.6f)
            {
                AddShoot(points[i], angle + 150f + Range(-30f, 30f), Range(0.2f, 0.3f));
                shoots++;
            }
            else if (t > 0.72f)
                AddFlowers(points[i], angle + 180f + Range(-40f, 40f));
        }
        AddSprout(points[nodes], angle, 0.13f);
    }

    // A side branch with a few smaller leaves of its own.
    void AddShoot(Vector3 start, float angle, float length)
    {
        const int segments = 6;
        Vector3[] points = Arc(start, angle, length, 45f, 65f, segments);
        AddTube(Stem, points, Taper(0.013f, 0.007f, segments), 8, 0.6f, 0.9f);
        AddLeaf(points[3], angle + 75f, length * 0.65f, 30f, 0.6f);
        AddLeaf(points[4], angle - 75f, length * 0.65f, 35f, 0.75f);
        AddSprout(points[segments], angle, 0.11f);
    }

    // Young leaves opening at the end of a stem.
    void AddSprout(Vector3 start, float angle, float size)
    {
        for (int i = 0; i < 5; i++)
        {
            float pitch = i < 3 ? 35f : 65f;
            Vector3 direction = Quaternion.Euler(-pitch, angle + 137.5f * i, 0f) * Vector3.forward;
            AddLeaflet(start, direction, size * (i < 3 ? 1f : 0.65f) * Range(0.9f, 1.1f), 0);
        }
    }

    void AddLeaf(Vector3 start, float angle, float length, float pitch, float youth)
    {
        const int segments = 8;
        Vector3[] points = Arc(start, angle, length, pitch, -Range(35f, 60f), segments);
        AddTube(Stem, points, Taper(0.0095f, 0.004f, segments), 7, 0.6f, 0.95f);

        // Old leaves low on the plant are darker, young ones at the top are lighter.
        int tile = Mathf.Clamp(Mathf.RoundToInt(2.4f - youth * 2.4f + Range(-0.6f, 0.6f)), 0, 2);
        if (random.Next(9) == 0) tile = 3;

        // Three pairs of large leaflets, small ones in between, and the biggest at the end.
        Vector3 side = Quaternion.Euler(0f, angle, 0f) * Vector3.right;
        for (int i = 2; i < segments; i++)
        {
            bool large = i % 2 == 1;
            Vector3 forward = (points[i + 1] - points[i - 1]).normalized;
            float size = length * (large ? 0.36f + 0.02f * i : 0.17f);
            for (int s = -1; s <= 1; s += 2)
                AddLeaflet(points[i], forward * Range(0.45f, 0.75f) + side * s, size * Range(0.88f, 1.12f), tile, large);
        }
        AddLeaflet(points[segments], points[segments] - points[segments - 1], length * 0.62f, tile);
    }

    // A scalloped leaf blade, creased along the middle, with a wavy edge and a curled tip.
    // "tile" picks a colour from the leaf texture: 0-3 greens from young to old, 4 petal, 5 sepal.
    void AddLeaflet(Vector3 start, Vector3 direction, float length, int tile, bool large = true)
    {
        int rows = large ? ByDetail(10, 6, 3) : ByDetail(4, 2, 0);
        int columns = ByDetail(large ? 4 : 2, 2, 1);
        const float veins = 5f, veinSlant = 0.28f; // Match the veins in the leaf texture.
        direction = (direction.normalized + Vector3.down * Range(0.02f, 0.2f)).normalized;
        Vector3 side = Vector3.Cross(Vector3.up, direction).normalized;
        side = Quaternion.AngleAxis(Range(-14f, 14f), direction) * side;
        Vector3 up = Vector3.Cross(direction, side);
        float width = length * Range(0.31f, 0.37f);
        float curl = Range(0.12f, 0.32f);
        float phase = Range(0f, 6.28f);
        float scallop = large && detail == 0 ? 0.13f : 0f;
        if (rows == 0) return; // Too small to see from far away.

        int first = vertices.Count;
        for (int r = 0; r <= rows; r++)
        {
            float t = (float)r / rows;
            float outline = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * Mathf.Pow(t, 0.72f))), 0.8f);
            outline *= 1f + scallop * Mathf.Cos(2f * Mathf.PI * veins * (t - veinSlant));
            for (int c = 0; c <= columns; c++)
            {
                float u = 2f * c / columns - 1f, edge = Mathf.Abs(u);
                float lift = 0.1f * outline * Mathf.Sin(Mathf.PI * Mathf.Pow(edge, 0.7f)) // Puffy halves.
                             + 0.05f * outline * edge                                     // Shallow V fold.
                             + 0.03f * edge * edge * Mathf.Sin(t * 11f + phase + u)        // Wavy edge.
                             - curl * t * t;
                AddVertex(start + direction * (length * t) + side * (u * outline * width) + up * (length * lift), LeafUV(tile, u, t));
            }
        }
        AddGrid(Leaf, first, rows, columns, columns + 1, false, _ => up);
    }

    void AddBunch(Vector3 start, float angle, float heightOnPlant)
    {
        int grown = random.Next(2, 5), young = random.Next(1, 3);
        int count = grown + young;
        bool green = random.Next(4) == 0; // Now and then a whole bunch is still unripe.
        Vector3 side = Quaternion.Euler(0f, angle, 0f) * Vector3.right;
        int segments = count + 2;
        Vector3[] points = Arc(start, angle, 0.2f + 0.055f * grown + 0.045f * young, 25f, -85f, segments);
        AddTube(Stem, points, Taper(0.0085f, 0.004f, segments), 8, 0.6f, 0.85f);

        // Tomatoes alternate left and right along the stalk. Those near the stem ripen first,
        // and the last one or two are still small and green.
        for (int i = 0; i < count; i++)
        {
            float ripeness = Mathf.Clamp01(1.45f - heightOnPlant * 0.6f - i * 0.17f + Range(-0.15f, 0.15f));
            float radius = Mathf.Lerp(0.036f, 0.062f, ripeness) * Range(0.92f, 1.08f);
            if (green)
            {
                ripeness *= 0.22f;
                radius *= 0.72f;
            }
            if (i >= grown)
            {
                ripeness = Range(0f, 0.12f);
                radius = Range(0.017f, 0.028f);
            }
            float sign = i % 2 == 0 ? 1f : -1f;
            float thickness = Mathf.Lerp(0.55f, 1f, radius / 0.05f);
            Vector3 stalk = points[i + 3];
            Vector3 top = stalk + side * (sign * radius * 1.05f) + Vector3.down * 0.022f;
            Vector3 knuckle = Vector3.Lerp(stalk, top, 0.6f) + Vector3.up * 0.012f;
            AddTube(Stem, new[] { stalk, Vector3.Lerp(stalk, knuckle, 0.7f), knuckle, top },
                new[] { 0.005f * thickness, 0.0045f * thickness, 0.0075f * thickness, 0.0055f * thickness }, 7, 0.7f, 0.9f);
            AddTomato(top, radius, ripeness);
        }
    }

    void AddTomato(Vector3 top, float radius, float ripeness)
    {
        int sides = ByDetail(15, 10, 6), rings = ByDetail(10, 7, 4);
        const float squash = 0.87f;
        float spin = Range(0f, 360f);
        float lobes = Range(0.02f, 0.05f) * ByDetail(1, 0, 0);
        Quaternion tilt = Quaternion.Euler(Range(-10f, 10f), 0f, Range(-10f, 10f));
        Vector3 center = top + Vector3.down * (radius * 0.7f);

        // Remember which part of the meshes this tomato is, so it can be picked.
        if (tomatoCount == shared.tomatoes.Count)
            shared.tomatoes.Add(new TomatoInfo { center = center, radius = radius, ripeness = ripeness });
        TomatoInfo info = shared.tomatoes[tomatoCount++];
        int firstLeaf = triangles[Leaf].Count, firstFruit = triangles[Fruit].Count;

        // A squashed ball with five soft lobes that deepen towards the dimple on top.
        int first = vertices.Count;
        for (int ring = 0; ring <= rings; ring++)
        {
            float v = (float)ring / rings, polar = Mathf.PI * v;
            float dimple = 0.24f * Mathf.Exp(-polar * polar * 4f) - 0.05f * Mathf.Exp(-(Mathf.PI - polar) * (Mathf.PI - polar) * 12f);
            for (int s = 0; s < sides; s++)
            {
                float turn = 360f * s / sides;
                float lobe = 1f + lobes * (1.4f - v) * Mathf.Cos(5f * turn * Mathf.Deg2Rad);
                Vector3 around = Quaternion.Euler(0f, spin + turn, 0f) * Vector3.forward;
                Vector3 offset = around * (Mathf.Sin(polar) * lobe) + Vector3.up * (Mathf.Cos(polar) * squash * lobe - dimple);
                AddVertex(center + tilt * offset * radius, new Vector2(Mathf.Lerp(0.02f, 0.98f, ripeness), Mathf.Lerp(0.02f, 0.98f, v)));
            }
        }
        AddGrid(Fruit, first, rings, sides, sides, true, p => p - center);

        // Green star with thin sepals that follow the fruit and flick up at the tips.
        Vector3 crown = center + tilt * Vector3.up * (radius * 0.72f);
        for (int i = 0; i < 6; i++)
        {
            float size = radius * Range(0.95f, 1.2f);
            AddPointedPetal(crown, tilt * Quaternion.Euler(0f, spin + 60f * i + Range(-8f, 8f), 0f),
                size, size * 0.17f, 0.2f, Range(-0.05f, 0.2f), 5);
        }

        if (detail == 0) info.vertices = new RangeInt(first, vertices.Count - first);
        info.triangles[detail, Leaf] = new RangeInt(firstLeaf, triangles[Leaf].Count - firstLeaf);
        info.triangles[detail, Fruit] = new RangeInt(firstFruit, triangles[Fruit].Count - firstFruit);
    }

    void AddFlowers(Vector3 start, float angle)
    {
        int count = random.Next(2, 4);
        Vector3 side = Quaternion.Euler(0f, angle, 0f) * Vector3.right;
        int segments = count + 2;
        Vector3[] points = Arc(start, angle, 0.05f + 0.025f * segments, 40f, -60f, segments);
        AddTube(Stem, points, Taper(0.0055f, 0.0035f, segments), 6, 0.75f, 0.95f);

        for (int i = 0; i < count; i++)
        {
            Vector3 stalk = points[i + 3];
            float sign = i % 2 == 0 ? 1f : -1f;
            Vector3 facing = (side * sign + Vector3.down * 0.35f + Quaternion.Euler(0f, angle, 0f) * Vector3.forward * 0.5f).normalized;
            Vector3 face = stalk + facing * 0.032f;
            AddTube(Stem, new[] { stalk, face }, new[] { 0.003f, 0.004f }, 6, 0.8f, 0.9f);

            Quaternion turn = Quaternion.FromToRotation(Vector3.up, facing);
            float size = Range(0.032f, 0.04f);
            for (int p = 0; p < 6; p++)
            {
                AddPointedPetal(face + facing * 0.002f, turn * Quaternion.Euler(0f, 60f * p, 0f), size, size * 0.25f, 0.12f, -0.35f, 4);
                AddPointedPetal(face, turn * Quaternion.Euler(0f, 60f * p + 30f, 0f), size * 0.75f, size * 0.12f, 0.05f, -0.2f, 5);
            }
            // Orange-yellow cone in the middle, coloured from the fruit texture.
            AddTube(Fruit, new[] { face, face + facing * 0.008f, face + facing * 0.018f, face + facing * 0.021f },
                new[] { 0.0055f, 0.006f, 0.0035f, 0.0005f }, 8, 0.5f, 0.5f, 0.42f);
        }
    }

    // A narrow petal lying in the local XZ plane of "turn". "arch" raises its middle, "flick" its tip.
    void AddPointedPetal(Vector3 start, Quaternion turn, float length, float width, float arch, float flick, int tile)
    {
        int rows = ByDetail(5, 3, 2), columns = ByDetail(2, 2, 1);
        if (detail == 2 && tile == 5) return; // Sepals are too small to see from far away.
        Vector3 up = turn * Vector3.up;
        int first = vertices.Count;
        for (int r = 0; r <= rows; r++)
        {
            float t = (float)r / rows;
            float outline = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * Mathf.Lerp(0.18f, 1f, Mathf.Pow(t, 0.9f)))), 0.9f);
            for (int c = 0; c <= columns; c++)
            {
                float u = 2f * c / columns - 1f;
                float lift = arch * Mathf.Sin(Mathf.PI * t) * 0.6f - 0.06f * Mathf.Abs(u) * outline + flick * t * t * t;
                AddVertex(start + turn * new Vector3(u * outline * width, lift * length, t * length), LeafUV(tile, u, t));
            }
        }
        AddGrid(Leaf, first, rows, columns, columns + 1, false, _ => up);
    }

    // Rounds off the bends between stem points, then adds ridges and a swelling at every node.
    void AddMainStem(Vector3[] points, float[] radii)
    {
        int steps = ByDetail(4, 2, 2);
        int last = points.Length - 1;
        var curve = new Vector3[last * steps + 1];
        var curveRadii = new float[curve.Length];
        for (int i = 0; i < curve.Length; i++)
        {
            int n = Mathf.Min(i / steps, last - 1);
            float t = (float)i / steps - n;
            Vector3 p0 = points[Mathf.Max(n - 1, 0)], p1 = points[n], p2 = points[n + 1], p3 = points[Mathf.Min(n + 2, last)];
            curve[i] = 0.5f * (2f * p1 + (p2 - p0) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * (t * t)
                               + (3f * p1 - p0 - 3f * p2 + p3) * (t * t * t));
            float toNode = Mathf.Min(t, 1f - t);
            float swelling = 1f + 0.22f * ByDetail(1, 0, 0) * Mathf.Exp(-toNode * toNode * 60f);
            float foot = 1f + 0.45f * Mathf.Exp(-i * 0.5f);
            curveRadii[i] = Mathf.Lerp(radii[n], radii[n + 1], t) * swelling * foot;
        }
        AddTube(Stem, curve, curveRadii, 15, 0f, 0.9f, 0.5f, detail == 0 ? 0.07f : 0f);
    }

    // A curved line that starts at "pitch" degrees above the horizon and bends by "bend" degrees.
    static Vector3[] Arc(Vector3 start, float angle, float length, float pitch, float bend, int segments)
    {
        var points = new Vector3[segments + 1];
        points[0] = start;
        for (int i = 1; i <= segments; i++)
        {
            float degrees = Mathf.Min(pitch + bend * i / segments, 85f);
            points[i] = points[i - 1] + Quaternion.Euler(-degrees, angle, 0f) * Vector3.forward * (length / segments);
        }
        return points;
    }

    static float[] Taper(float from, float to, int segments)
    {
        var radii = new float[segments + 1];
        for (int i = 0; i <= segments; i++)
            radii[i] = Mathf.Lerp(from, to, (float)i / segments) + (i == 0 ? from * 0.35f : 0f); // Flares where it joins.
        return radii;
    }

    void AddTube(int part, Vector3[] points, float[] radii, int sides, float v0, float v1, float u = 0.5f, float ridges = 0f)
    {
        sides = ByDetail(sides, Mathf.Max(4, sides / 2), Mathf.Max(3, sides / 3));
        if (detail == 2) (points, radii) = (Thin(points), Thin(radii));
        int last = points.Length - 1;
        Vector3 along = points[last] - points[0];
        Vector3 reference = Mathf.Abs(along.normalized.y) > 0.7f ? Vector3.forward : Vector3.up;

        int first = vertices.Count;
        for (int i = 0; i <= last; i++)
        {
            Vector3 tangent = points[Mathf.Min(i + 1, last)] - points[Mathf.Max(i - 1, 0)];
            Vector3 x = Vector3.Cross(reference, tangent).normalized;
            Vector3 y = Vector3.Cross(tangent, x).normalized;
            for (int s = 0; s < sides; s++)
            {
                float a = 2f * Mathf.PI * s / sides;
                float radius = radii[i] * (1f + ridges * Mathf.Cos(5f * a));
                AddVertex(points[i] + (x * Mathf.Cos(a) + y * Mathf.Sin(a)) * radius, new Vector2(u, Mathf.Lerp(v0, v1, (float)i / last)));
            }
        }

        for (int i = 0; i < last; i++)
        {
            Vector3 middle = (points[i] + points[i + 1]) / 2f;
            AddGrid(part, first + i * sides, 1, sides, sides, true, p => p - middle);
        }
    }

    // Keeps every third value plus the last one.
    static T[] Thin<T>(T[] values)
    {
        var kept = new List<T>();
        for (int i = 0; i < values.Length - 1; i += 3) kept.Add(values[i]);
        kept.Add(values[values.Length - 1]);
        return kept.ToArray();
    }

    // The leaf texture is 4 x 2 tiles. "u" runs -1 to 1 across the blade, "t" from base to tip.
    static Vector2 LeafUV(int tile, float u, float t) => new Vector2(
        (tile % 4 + Mathf.Lerp(0.03f, 0.97f, (u + 1f) / 2f)) / 4f,
        (tile / 4 + Mathf.Lerp(0.03f, 0.97f, t)) / 2f);

    void AddVertex(Vector3 position, Vector2 uv)
    {
        vertices.Add(position);
        uvs.Add(uv);
    }

    // Joins rows of already added vertices into a surface. Shared vertices give smooth shading.
    void AddGrid(int part, int first, int rows, int columns, int stride, bool wrap, System.Func<Vector3, Vector3> facing)
    {
        for (int r = 0; r < rows; r++)
        for (int c = 0; c < columns; c++)
        {
            int next = wrap ? (c + 1) % columns : c + 1;
            int a = first + r * stride + c, b = first + r * stride + next;
            int d = a + stride, e = b + stride;
            Vector3 outward = facing((vertices[a] + vertices[b] + vertices[d] + vertices[e]) / 4f);
            AddTriangle(part, a, b, e, outward);
            AddTriangle(part, a, e, d, outward);
        }
    }

    // Adds a triangle whose visible side faces roughly along "facing".
    void AddTriangle(int part, int a, int b, int c, Vector3 facing)
    {
        Vector3 normal = Vector3.Cross(vertices[b] - vertices[a], vertices[c] - vertices[a]);
        if (normal.sqrMagnitude < 1e-16f) return; // Collapsed at a rounded tip.
        if (Vector3.Dot(normal, facing) < 0f) (b, c) = (c, b);
        triangles[part].Add(a);
        triangles[part].Add(b);
        triangles[part].Add(c);
    }

    float Range(float min, float max) => Mathf.Lerp(min, max, (float)random.NextDouble());
}
