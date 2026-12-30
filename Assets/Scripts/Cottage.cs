using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

/// <summary>
/// Builds a random cottage: walls with timber framing, a tiled roof, a door, windows and a chimney.
/// The front faces +Z. The same seed always gives the same cottage. Only the outside is modelled.
/// </summary>
[ExecuteAlways]
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class Cottage : MonoBehaviour
{
    // Submesh order, which is also the material order on the MeshRenderer.
    const int Wall = 0, Wood = 1, Roof = 2, Stone = 3, Glass = 4, Accent = 5, Plants = 6;

    [SerializeField] int seed = 1;
    [Tooltip("One of each is picked at random. Accents colour the door and shutters.")]
    [SerializeField] Material[] walls, roofs, accents;
    [SerializeField] Material wood, stone, glass, plants;
    [SerializeField] BoxCollider mainCollider, wingCollider;

    readonly List<Vector3> vertices = new List<Vector3>();
    readonly List<Vector3> normals = new List<Vector3>();
    readonly List<Vector2> uvs = new List<Vector2>();
    readonly List<int>[] triangles = new List<int>[7];
    System.Random random;
    Mesh mesh;

    /// <summary>Rebuilds this cottage from the given seed.</summary>
    public void Generate(int newSeed)
    {
        seed = newSeed;
        if (isActiveAndEnabled) Build(); // Otherwise it builds when enabled.
    }

    void OnEnable() => Build();

    void OnDisable()
    {
        if (Application.isPlaying) Destroy(mesh);
        else DestroyImmediate(mesh);
        mesh = null;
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
        UnityEditor.Undo.RecordObject(this, "Randomize Cottage");
        Generate(Random.Range(0, 100000));
        UnityEditor.EditorUtility.SetDirty(this);
    }
#endif

    void Build()
    {
#if UNITY_EDITOR
        seedChanged = false;
#endif
        random = new System.Random(seed);
        vertices.Clear();
        normals.Clear();
        uvs.Clear();
        for (int i = 0; i < triangles.Length; i++) triangles[i] = new List<int>();

        AddCottage();

        if (mesh == null) mesh = new Mesh { hideFlags = HideFlags.DontSave };
        mesh.name = "Cottage " + seed;
        mesh.Clear();
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uvs);
        mesh.subMeshCount = triangles.Length;
        for (int i = 0; i < triangles.Length; i++) mesh.SetTriangles(triangles[i], i);
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        GetComponent<MeshFilter>().sharedMesh = mesh;
        GetComponent<MeshRenderer>().sharedMaterials = new[] { Pick(walls), wood, Pick(roofs), stone, glass, Pick(accents), plants };
    }

    // ---------------------------------------------------------------- Design

    // One block of the house: a box of walls with a gabled roof whose ridge runs along X.
    struct Block
    {
        public Vector3 center; // On the ground.
        public float width, depth, eave, ridge, overhang;

        // A point on the roof. "t" runs from 0 at the ridge to 1 at the eave. The slope flares out
        // towards the eave and the ridge sags a little, for a soft, old look.
        public Vector3 RoofPoint(float x, float t, int side)
        {
            float half = width / 2f + overhang * 0.8f;
            float sag = 0.13f * (1f - x * x / (half * half)) * (1f - 0.6f * t);
            float y = Mathf.Lerp(ridge, eave, 1f - Mathf.Pow(1f - t, 1.3f)) - sag;
            return center + new Vector3(x, y, side * t * (depth / 2f + overhang));
        }

        // Height of the roof's underside above a point |z| from the ridge.
        public float RoofHeight(float x, float z) => RoofPoint(x, Mathf.Abs(z) / (depth / 2f + overhang), 1).y - center.y - 0.1f;

        public float WallTop => RoofHeight(width / 2f, depth / 2f);
    }

    void AddCottage()
    {
        var house = new Block { width = Range(5f, 6.4f), depth = Range(4.3f, 5.1f), eave = Range(2.15f, 2.5f), overhang = Range(0.45f, 0.65f) };
        house.ridge = house.eave + (house.depth / 2f + house.overhang) * Range(1.0f, 1.25f);
        AddBlock(house, true, true);

        // About two thirds of the cottages get a lower wing on one side.
        int wingSide = random.Next(2) * 2 - 1;
        bool hasWing = random.Next(3) > 0;
        var wing = new Block { width = Range(2.3f, 2.9f), depth = house.depth * Range(0.62f, 0.76f), eave = house.eave - 0.35f, overhang = 0.4f };
        wing.ridge = wing.eave + (wing.depth / 2f + wing.overhang) * Range(0.85f, 1f);
        wing.center = new Vector3(wingSide * (house.width + wing.width) / 2f, 0f, Range(-0.35f, 0.35f));
        if (hasWing)
        {
            AddBlock(wing, wingSide < 0, wingSide > 0);
            AddWindow(wing.center + new Vector3(0f, 1.25f, wing.depth / 2f), Vector3.forward, 0.8f, 0.85f, true, random.Next(2) == 0);
        }

        // The door sits left, right or in the middle, with windows filling the rest of the front.
        float front = house.depth / 2f;
        int doorSpot = random.Next(3) - 1;
        float doorX = doorSpot * house.width * 0.27f;
        AddDoor(new Vector3(doorX, 0f, front), random.Next(5) > 1);
        bool flowerBoxes = random.Next(4) > 0;
        float windowWidth = Range(0.85f, 1.05f);
        foreach (int spot in new[] { -1, 0, 1 })
        {
            if (spot == doorSpot || doorSpot != 0 && spot == 0 && house.width < 5.7f) continue;
            AddWindow(new Vector3(spot * house.width * (doorSpot == 0 ? 0.32f : 0.29f), 1.35f, front), Vector3.forward, windowWidth, 0.95f, doorSpot == 0 || house.width > 6.2f, flowerBoxes);
        }

        // Back and sides.
        AddWindow(new Vector3(-house.width * 0.22f, 1.35f, -front), Vector3.back, 0.85f, 0.9f, true, false);
        AddWindow(new Vector3(house.width * 0.22f, 1.35f, -front), Vector3.back, 0.85f, 0.9f, true, false);
        for (int side = -1; side <= 1; side += 2)
        {
            var outward = new Vector3(side, 0f, 0f);
            AddRoundWindow(new Vector3(side * house.width / 2f, Mathf.Lerp(house.WallTop, house.ridge, 0.36f) + 0.08f, 0f), outward, 0.3f);
            if (!hasWing || side != wingSide) AddWindow(new Vector3(side * house.width / 2f, 1.35f, 0f), outward, 0.9f, 0.95f, true, false);
        }

        float chimneyX = (hasWing ? -wingSide : random.Next(2) * 2 - 1) * house.width * Range(0.24f, 0.32f);
        AddChimney(new Vector3(chimneyX, 0f, -house.depth * 0.17f), house.eave, house.ridge + Range(0.45f, 0.75f));

        mainCollider.center = new Vector3(0f, house.eave / 2f, 0f);
        mainCollider.size = new Vector3(house.width + 0.2f, house.eave, house.depth + 0.2f);
        wingCollider.enabled = hasWing;
        wingCollider.center = wing.center + Vector3.up * (wing.eave / 2f);
        wingCollider.size = new Vector3(wing.width + 0.2f, wing.eave, wing.depth + 0.2f);
    }

    void AddBlock(Block b, bool leftGable, bool rightGable)
    {
        Vector3 c = b.center;
        float x = b.width / 2f, z = b.depth / 2f, top = b.WallTop;

        // Stone footing, sunk into the ground for uneven terrain.
        AddBeam(Stone, c + new Vector3(-x - 0.09f, -0.05f, 0f), c + new Vector3(x + 0.09f, -0.05f, 0f), b.depth + 0.18f, 0.9f, Vector3.up, 0.05f);

        // Walls, and gables that follow the curve of the roof.
        for (int side = -1; side <= 1; side += 2)
        {
            var outward = new Vector3(0f, 0f, side);
            AddQuad(Wall, c + new Vector3(-x, 0.3f, side * z), c + new Vector3(x, 0.3f, side * z), c + new Vector3(x, top, side * z), c + new Vector3(-x, top, side * z), outward, 0.4f);
            const int strips = 12;
            for (int i = 0; i < strips; i++)
            {
                float z0 = Mathf.Lerp(-z, z, (float)i / strips), z1 = Mathf.Lerp(-z, z, (i + 1f) / strips);
                AddQuad(Wall, c + new Vector3(side * x, 0.3f, z0), c + new Vector3(side * x, 0.3f, z1),
                    c + new Vector3(side * x, b.RoofHeight(x, z1), z1), c + new Vector3(side * x, b.RoofHeight(x, z0), z0), new Vector3(side, 0f, 0f), 0.4f);
            }
        }

        // Timber frame.
        for (int sx = -1; sx <= 1; sx += 2)
        {
            for (int sz = -1; sz <= 1; sz += 2)
                AddBeam(Wood, c + new Vector3(sx * x, 0.36f, sz * z), c + new Vector3(sx * x, top + 0.02f, sz * z), 0.24f, 0.24f, Vector3.forward);
            if (sx < 0 ? !leftGable : !rightGable) continue;
            AddBeam(Wood, c + new Vector3(sx * x, top - 0.02f, -z), c + new Vector3(sx * x, top - 0.02f, z), 0.2f, 0.18f, Vector3.up);
            for (int sz = -1; sz <= 1; sz += 2)
                AddBeam(Wood, c + new Vector3(sx * x, top, sz * z * 0.52f), c + new Vector3(sx * x, b.RoofHeight(x, z * 0.16f) - 0.1f, sz * z * 0.16f), 0.13f, 0.13f, Vector3.right);
        }
        for (int sz = -1; sz <= 1; sz += 2)
            AddBeam(Wood, c + new Vector3(-x, top - 0.08f, sz * z), c + new Vector3(x, top - 0.08f, sz * z), 0.18f, 0.18f, Vector3.up);

        // Roof: boards underneath, a trim along the edges, then rows of tiles.
        float half = x + b.overhang * 0.8f;
        const int steps = 8;
        for (int side = -1; side <= 1; side += 2)
        {
            int s = side;
            for (int i = 0; i < steps; i++)
            {
                float t0 = (float)i / steps, t1 = (i + 1f) / steps;
                Vector3 up = (Vector3.up + new Vector3(0f, 0f, s * 0.9f)).normalized, down = Vector3.down * 0.07f;
                for (int j = 0; j < 6; j++)
                {
                    float x0 = Mathf.Lerp(-half, half, j / 6f), x1 = Mathf.Lerp(-half, half, (j + 1f) / 6f);
                    AddQuad(Roof, b.RoofPoint(x0, t0, s), b.RoofPoint(x1, t0, s), b.RoofPoint(x1, t1, s), b.RoofPoint(x0, t1, s), up, 0.5f);
                    AddQuad(Wood, b.RoofPoint(x0, t0, s) + down, b.RoofPoint(x1, t0, s) + down, b.RoofPoint(x1, t1, s) + down, b.RoofPoint(x0, t1, s) + down, -up, 0.6f);
                }
                for (int e = -1; e <= 1; e += 2)
                    AddBeam(Wood, b.RoofPoint(e * half, t0, s) + down * 0.6f, b.RoofPoint(e * half, t1, s) + down * 0.6f, 0.09f, 0.2f, up);
            }
            AddTiles((px, t) => b.RoofPoint(px, t, s), half, Mathf.RoundToInt((b.depth / 2f + b.overhang) * 3.1f));
        }

        // Rounded ridge tiles.
        int caps = Mathf.RoundToInt(half * 2f / 0.42f);
        for (int i = 0; i < caps; i++)
        {
            float x0 = Mathf.Lerp(-half - 0.03f, half + 0.03f, (float)i / caps), x1 = Mathf.Lerp(-half - 0.03f, half + 0.03f, (i + 1.12f) / caps);
            AddTube(Roof, new[] { b.RoofPoint(x0, 0f, 1), b.RoofPoint(x1, 0f, 1) + Vector3.up * 0.012f }, new[] { 0.115f, 0.135f }, 10);
        }
    }

    // Overlapping, round-ended tiles laid on a surface given as (x, t), where t = 1 is the lower edge.
    void AddTiles(Func<float, float, Vector3> surface, float half, int rows)
    {
        int columns = Mathf.RoundToInt(half * 2f / 0.36f);
        for (int row = 0; row < rows; row++)
        for (int column = 0; column <= columns; column++)
        {
            float x0 = Mathf.Lerp(-half, half, (column - (row % 2) * 0.5f) / columns), x1 = Mathf.Lerp(-half, half, (column + 1f - (row % 2) * 0.5f) / columns);
            x0 = Mathf.Max(x0, -half);
            x1 = Mathf.Min(x1, half);
            if (x1 - x0 < 0.05f) continue;
            float low = (row + 1f) / rows + Range(0f, 0.012f), high = Mathf.Max(0f, (row - 0.35f) / rows);
            float middle = (x0 + x1) / 2f, gap = 0.012f;
            Vector3 along = (surface(x1, low) - surface(x0, low)).normalized, slope = (surface(middle, low) - surface(middle, high)).normalized;
            Vector3 up = Vector3.Cross(along, slope);
            if (up.y < 0f) up = -up;
            float lift = 0.055f + Range(0f, 0.018f);
            Vector3 tilt = (up + along * Range(-0.07f, 0.07f) + slope * Range(-0.05f, 0.05f)).normalized;
            var patch = new Vector2(Range(0f, 1f), Range(0f, 1f)); // Each tile gets its own bit of the texture, so tones vary.

            // Outline: two top corners, then a rounded lower edge.
            const int round = 5;
            var outline = new Vector3[round + 3];
            outline[0] = surface(x0 + gap, high) + up * 0.012f;
            for (int i = 0; i <= round; i++)
            {
                float a = (float)i / round, drop = 0.075f * (1f - Mathf.Pow(Mathf.Abs(2f * a - 1f), 2.4f));
                outline[i + 1] = Vector3.Lerp(surface(x0 + gap, low), surface(x1 - gap, low), a) + slope * (drop - 0.05f) + up * lift;
            }
            outline[round + 2] = surface(x1 - gap, high) + up * 0.012f;

            int first = vertices.Count;
            foreach (Vector3 p in outline) AddVertex(p, tilt, patch + new Vector2(Vector3.Dot(p - outline[0], along), -Vector3.Dot(p - outline[0], slope)) * 0.35f);
            for (int i = 1; i < outline.Length - 1; i++) AddTriangle(Roof, first, first + i, first + i + 1, up);

            // The thickness you see from below.
            for (int i = 1; i <= round; i++)
                AddQuad(Roof, outline[i], outline[i + 1], outline[i + 1] - up * 0.05f, outline[i] - up * 0.05f, slope, 0.35f);
        }
    }

    void AddDoor(Vector3 foot, bool porch)
    {
        const float width = 1.06f, height = 2.02f;
        Vector3 z = Vector3.forward;
        float Arch(float x) => height - 0.42f + 0.42f * Mathf.Sqrt(Mathf.Max(0f, 1f - 4f * x * x / (width * width)));

        // Planks cut to a round top.
        const int planks = 6;
        for (int i = 0; i < planks; i++)
        {
            float x = Mathf.Lerp(-width / 2f, width / 2f, (i + 0.5f) / planks);
            AddBeam(Accent, foot + new Vector3(x, 0.38f, 0.05f), foot + new Vector3(x, Arch(x) - 0.02f, 0.05f), width / planks - 0.008f, 0.07f, z);
        }
        AddBeam(Wood, foot + new Vector3(-width * 0.42f, 0.75f, 0.1f), foot + new Vector3(width * 0.42f, 0.75f, 0.1f), 0.03f, 0.1f, Vector3.up);
        AddBeam(Wood, foot + new Vector3(-width * 0.42f, 1.45f, 0.1f), foot + new Vector3(width * 0.42f, 1.45f, 0.1f), 0.03f, 0.1f, Vector3.up);
        AddBall(Stone, foot + new Vector3(width * 0.34f, 1.12f, 0.14f), 0.045f, Vector2.zero);

        // Frame around it.
        const int steps = 10;
        Vector3 last = foot + new Vector3(-width / 2f - 0.05f, 0.36f, 0.06f);
        for (int i = 0; i <= steps; i++)
        {
            float x = -Mathf.Cos(Mathf.PI * i / steps) * (width / 2f + 0.05f);
            Vector3 next = foot + new Vector3(x, Arch(x * width / (width + 0.1f)) + 0.05f, 0.06f);
            AddBeam(Wood, last, next, 0.14f, 0.18f, z);
            last = next;
        }
        AddBeam(Wood, last, foot + new Vector3(width / 2f + 0.05f, 0.36f, 0.06f), 0.14f, 0.18f, z);

        // Two steps.
        AddBeam(Stone, foot + new Vector3(-0.72f, 0.12f, 0.36f), foot + new Vector3(0.72f, 0.12f, 0.36f), 0.62f, 0.44f, Vector3.up, 0.05f);
        AddBeam(Stone, foot + new Vector3(-0.9f, -0.06f, 0.72f), foot + new Vector3(0.9f, -0.06f, 0.72f), 0.66f, 0.42f, Vector3.up, 0.05f);

        if (!porch) return;
        Vector3 Cover(float x, float t) => foot + new Vector3(x, 2.62f - 0.42f * t + 0.05f * t * t, 0.02f + 1.05f * t);
        const float half = 0.95f;
        AddQuad(Wood, Cover(-half, 0f), Cover(half, 0f), Cover(half, 1f), Cover(-half, 1f), Vector3.down, 0.6f);
        AddQuad(Roof, Cover(-half, 0f), Cover(half, 0f), Cover(half, 1f), Cover(-half, 1f), Vector3.up, 0.5f);
        AddTiles(Cover, half, 4);
        for (int side = -1; side <= 1; side += 2)
        {
            AddBeam(Wood, Cover(side * half, 0f) + Vector3.down * 0.04f, Cover(side * half, 1f) + Vector3.down * 0.04f, 0.08f, 0.14f, Vector3.up);
            Vector3 post = foot + new Vector3(side * (half - 0.12f), 0f, 0.92f);
            AddBeam(Wood, post + Vector3.down * 0.2f, post + Vector3.up * 2.2f, 0.12f, 0.12f, z);
            AddBeam(Wood, post + new Vector3(0f, 1.85f, 0f), post + new Vector3(-side * 0.3f, 2.17f, 0f), 0.08f, 0.08f, z);
        }
        AddBeam(Wood, foot + new Vector3(-half, 2.2f, 0.92f), foot + new Vector3(half, 2.2f, 0.92f), 0.12f, 0.12f, Vector3.up);
    }

    void AddWindow(Vector3 center, Vector3 facing, float width, float height, bool shutters, bool flowers)
    {
        Vector3 up = Vector3.up, right = Vector3.Cross(up, facing);
        Vector3 At(float x, float y, float z) => center + right * x + up * y + facing * z;
        float w = width / 2f, h = height / 2f;

        AddQuad(Glass, At(-w, -h, 0.02f), At(w, -h, 0.02f), At(w, h, 0.02f), At(-w, h, 0.02f), facing, 1f);
        AddBeam(Wood, At(-w - 0.05f, h + 0.03f, 0.05f), At(w + 0.05f, h + 0.03f, 0.05f), 0.14f, 0.1f, up);
        AddBeam(Wood, At(-w, -h, 0.05f), At(-w, h, 0.05f), 0.09f, 0.11f, facing);
        AddBeam(Wood, At(w, -h, 0.05f), At(w, h, 0.05f), 0.09f, 0.11f, facing);
        AddBeam(Wood, At(0f, -h, 0.035f), At(0f, h, 0.035f), 0.045f, 0.06f, facing);
        AddBeam(Wood, At(-w, h * 0.12f, 0.035f), At(w, h * 0.12f, 0.035f), 0.06f, 0.045f, up);
        AddBeam(Wood, At(-w - 0.1f, -h - 0.04f, 0.08f), At(w + 0.1f, -h - 0.04f, 0.08f), 0.22f, 0.08f, up);

        for (int side = -1; shutters && side <= 1; side += 2)
        {
            float x = side * (w + 0.27f);
            for (int i = -1; i <= 1; i++) AddBeam(Accent, At(x + i * 0.125f, -h, 0.045f), At(x + i * 0.125f, h, 0.045f), 0.118f, 0.05f, facing);
            AddBeam(Accent, At(x - 0.17f, h * 0.6f, 0.085f), At(x + 0.17f, h * 0.6f, 0.085f), 0.03f, 0.08f, up);
            AddBeam(Accent, At(x - 0.17f, -h * 0.6f, 0.085f), At(x + 0.17f, -h * 0.6f, 0.085f), 0.03f, 0.08f, up);
        }

        if (!flowers) return;
        AddBeam(Wood, At(-w - 0.02f, -h - 0.17f, 0.2f), At(w + 0.02f, -h - 0.17f, 0.2f), 0.24f, 0.2f, up);
        int colour = 2 + random.Next(4); // Column of the small plants texture.
        int count = Mathf.RoundToInt(width / 0.085f);
        for (int i = 0; i < count; i++)
        {
            float x = Mathf.Lerp(-w + 0.05f, w - 0.05f, (i + 0.5f) / count);
            AddBall(Plants, At(x + Range(-0.03f, 0.03f), -h - 0.05f + Range(-0.03f, 0.03f), 0.2f + Range(-0.06f, 0.08f)), Range(0.06f, 0.09f), new Vector2(0.5f / 8f, Range(0.1f, 0.6f)));
            AddBall(Plants, At(x + Range(-0.04f, 0.04f), -h + Range(0f, 0.09f), 0.2f + Range(-0.05f, 0.1f)), Range(0.03f, 0.05f), new Vector2((colour + 0.5f) / 8f, Range(0.3f, 0.9f)));
        }
    }

    void AddRoundWindow(Vector3 center, Vector3 facing, float radius)
    {
        Vector3 right = Vector3.Cross(Vector3.up, facing);
        const int sides = 14;
        var ring = new Vector3[sides + 1];
        for (int i = 0; i <= sides; i++)
        {
            float a = 2f * Mathf.PI * i / sides;
            ring[i] = center + (right * Mathf.Cos(a) + Vector3.up * Mathf.Sin(a)) * radius + facing * 0.03f;
        }
        int first = AddVertex(center + facing * 0.03f, facing, Vector2.one * 0.5f);
        foreach (Vector3 p in ring) AddVertex(p, facing, new Vector2(Vector3.Dot(p - center, right), p.y - center.y) + Vector2.one * 0.5f);
        for (int i = 0; i < sides; i++)
        {
            AddTriangle(Glass, first, first + 1 + i, first + 2 + i, facing);
            AddBeam(Wood, ring[i], ring[i + 1], 0.11f, 0.12f, facing);
        }
        AddBeam(Wood, center - right * radius + facing * 0.045f, center + right * radius + facing * 0.045f, 0.04f, 0.04f, facing);
        AddBeam(Wood, center - Vector3.up * radius + facing * 0.045f, center + Vector3.up * radius + facing * 0.045f, 0.04f, 0.04f, facing);
    }

    void AddChimney(Vector3 foot, float from, float to)
    {
        Vector3 z = Vector3.forward;
        AddBeam(Stone, foot + Vector3.up * from, foot + Vector3.up * to, 0.72f, 0.62f, z, 0.05f);
        AddBeam(Stone, foot + Vector3.up * to, foot + Vector3.up * (to + 0.14f), 0.88f, 0.78f, z, 0.05f);
        for (int side = -1; side <= 1; side += 2)
        {
            Vector3 pot = foot + new Vector3(side * 0.17f, to + 0.12f, 0f);
            AddTube(Roof, new[] { pot, pot + Vector3.up * 0.24f, pot + Vector3.up * 0.25f, pot + Vector3.up * 0.32f }, new[] { 0.12f, 0.1f, 0.13f, 0.13f }, 10);
        }
    }

    // ---------------------------------------------------------------- Shapes

    // A bar from a to b with softened long edges. "up" is the direction of its height.
    void AddBeam(int part, Vector3 a, Vector3 b, float width, float height, Vector3 up, float bevel = 0f)
    {
        Vector3 along = (b - a).normalized;
        Vector3 side = Vector3.Cross(up, along).normalized;
        up = Vector3.Cross(along, side);
        float cut = bevel > 0f ? bevel : Mathf.Min(width, height) * 0.2f;
        float x = width / 2f, y = height / 2f;
        var profile = new[]
        {
            new Vector2(x, -y + cut), new Vector2(x, y - cut), new Vector2(x - cut, y), new Vector2(-x + cut, y),
            new Vector2(-x, y - cut), new Vector2(-x, -y + cut), new Vector2(-x + cut, -y), new Vector2(x - cut, -y)
        };
        float scale = part == Stone ? 0.55f : 1.1f, length = (b - a).magnitude;
        var offset = new Vector2(Range(0f, 1f), Range(0f, 1f));
        for (int i = 0; i < 8; i++)
        {
            Vector2 p = profile[i], q = profile[(i + 1) % 8], middle = (p + q) / 2f;
            Vector3 p3 = side * p.x + up * p.y, q3 = side * q.x + up * q.y;
            // Flat faces are square to an axis, the cut corners are halfway between.
            Vector3 sideways = side * Mathf.Sign(middle.x), upwards = up * Mathf.Sign(middle.y);
            Vector3 normal = i % 2 == 1 ? (sideways + upwards).normalized : i % 4 == 0 ? sideways : upwards;
            float around = i * 0.13f, wide = (q - p).magnitude * scale;
            int first = AddVertex(a + p3, normal, offset + new Vector2(around, 0f));
            AddVertex(a + q3, normal, offset + new Vector2(around + wide, 0f));
            AddVertex(b + q3, normal, offset + new Vector2(around + wide, length * scale));
            AddVertex(b + p3, normal, offset + new Vector2(around, length * scale));
            AddTriangle(part, first, first + 1, first + 2, normal);
            AddTriangle(part, first, first + 2, first + 3, normal);
        }
        for (int end = 0; end < 2; end++)
        {
            Vector3 normal = end == 0 ? -along : along, center = end == 0 ? a : b;
            int first = AddVertex(center, normal, offset);
            foreach (Vector2 p in profile) AddVertex(center + side * p.x + up * p.y, normal, offset + p * scale);
            for (int i = 0; i < 8; i++) AddTriangle(part, first, first + 1 + i, first + 1 + (i + 1) % 8, normal);
        }
    }

    void AddTube(int part, Vector3[] points, float[] radii, int sides)
    {
        Vector3 along = (points[points.Length - 1] - points[0]).normalized;
        Vector3 x = Vector3.Cross(Mathf.Abs(along.y) > 0.7f ? Vector3.forward : Vector3.up, along).normalized, y = Vector3.Cross(along, x);
        var offset = new Vector2(Range(0f, 1f), Range(0f, 1f));
        int first = vertices.Count, stride = sides + 1;
        for (int i = 0; i < points.Length; i++)
        for (int s = 0; s <= sides; s++)
        {
            float a = 2f * Mathf.PI * s / sides;
            Vector3 outward = x * Mathf.Cos(a) + y * Mathf.Sin(a);
            AddVertex(points[i] + outward * radii[i], outward, offset + new Vector2((float)s / sides * 0.3f, i * 0.1f));
        }
        for (int i = 0; i < points.Length - 1; i++)
        for (int s = 0; s < sides; s++)
        {
            int a = first + i * stride + s;
            Vector3 outward = normals[a] + normals[a + 1];
            AddTriangle(part, a, a + 1, a + stride + 1, outward);
            AddTriangle(part, a, a + stride + 1, a + stride, outward);
        }
        // Close both ends.
        for (int end = 0; end < 2; end++)
        {
            int ring = first + (end == 0 ? 0 : (points.Length - 1) * stride);
            Vector3 normal = end == 0 ? -along : along;
            int center = AddVertex(points[end == 0 ? 0 : points.Length - 1], normal, offset);
            for (int s = 0; s <= sides; s++) AddVertex(vertices[ring + s], normal, offset);
            for (int s = 0; s < sides; s++) AddTriangle(part, center, center + 1 + s, center + 2 + s, normal);
        }
    }

    // A small round ball in a single colour of the texture.
    void AddBall(int part, Vector3 center, float radius, Vector2 uv)
    {
        const int rings = 4, sides = 7;
        int first = vertices.Count;
        for (int r = 0; r <= rings; r++)
        for (int s = 0; s <= sides; s++)
        {
            float polar = Mathf.PI * r / rings, a = 2f * Mathf.PI * s / sides;
            var outward = new Vector3(Mathf.Sin(polar) * Mathf.Cos(a), Mathf.Cos(polar), Mathf.Sin(polar) * Mathf.Sin(a));
            AddVertex(center + outward * radius, outward, uv);
        }
        for (int r = 0; r < rings; r++)
        for (int s = 0; s < sides; s++)
        {
            int a = first + r * (sides + 1) + s, b = a + sides + 1;
            Vector3 outward = normals[a] + normals[b + 1];
            if (r > 0) AddTriangle(part, a, a + 1, b + 1, outward);
            if (r < rings - 1) AddTriangle(part, a, b + 1, b, outward);
        }
    }

    void AddQuad(int part, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 facing, float scale)
    {
        Vector3 normal = Vector3.Cross(b - a, d - a).normalized;
        if (normal == Vector3.zero) return;
        if (Vector3.Dot(normal, facing) < 0f) normal = -normal;
        Vector3 u = Mathf.Abs(normal.y) > 0.9f ? Vector3.right : Vector3.Cross(Vector3.up, normal).normalized, v = Vector3.Cross(normal, u);
        int first = vertices.Count;
        foreach (Vector3 p in new[] { a, b, c, d }) AddVertex(p, normal, part == Glass ? Vector2.zero : new Vector2(Vector3.Dot(p, u), Vector3.Dot(p, v)) * scale);
        AddTriangle(part, first, first + 1, first + 2, normal);
        AddTriangle(part, first, first + 2, first + 3, normal);
    }

    int AddVertex(Vector3 position, Vector3 normal, Vector2 uv)
    {
        vertices.Add(position);
        normals.Add(normal);
        uvs.Add(uv);
        return vertices.Count - 1;
    }

    // Adds a triangle whose visible side faces roughly along "facing".
    void AddTriangle(int part, int a, int b, int c, Vector3 facing)
    {
        if (Vector3.Dot(Vector3.Cross(vertices[b] - vertices[a], vertices[c] - vertices[a]), facing) < 0f) (b, c) = (c, b);
        triangles[part].Add(a);
        triangles[part].Add(b);
        triangles[part].Add(c);
    }

    Material Pick(Material[] options) => options[random.Next(options.Length)];

    float Range(float min, float max) => Mathf.Lerp(min, max, (float)random.NextDouble());
}
