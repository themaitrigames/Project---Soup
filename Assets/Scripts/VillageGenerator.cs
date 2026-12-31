using System;
using System.Collections.Generic;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
#endif

/// <summary>
/// Editor tool that lays out a random valley on a terrain: cottages around a village square, hillsides cut
/// into terraces of different crops, a river that joins two lakes, and wooded hills rising to mountains all around.
/// The same seed always gives the same valley. Generating replaces everything it made before.
/// </summary>
public class VillageGenerator : MonoBehaviour
{
    [Serializable]
    class Crop
    {
        public string name;
        [Tooltip("One is picked at random for every plant.")]
        public GameObject[] prefabs;
        [Tooltip("Metres between plants in a row.")]
        public float spacing = 1.2f;
        [Tooltip("Metres between rows.")]
        public float rowSpacing = 1.3f;
        [Tooltip("Grows in shallow water, like rice. These crops are never mixed with others.")]
        public bool flooded;
    }

    [Serializable]
    class TreeCard
    {
        public Rect uv;
        [Tooltip("Width and height in metres.")]
        public float size = 10f;
        public bool pine;
    }

    [SerializeField] int seed = 1;
    [SerializeField] Terrain terrain;
    [Tooltip("Add an entry here for every new crop. Terraces pick from this list.")]
    [SerializeField] Crop[] crops;
    [SerializeField] GameObject cottage;
    [Header("Wild plants")]
    [SerializeField] GameObject[] broadleafTrees;
    [SerializeField] GameObject[] pines;
    [SerializeField] GameObject[] bamboos;
    [SerializeField] GameObject[] palms;
    [SerializeField] GameObject[] bananas;
    [SerializeField] GameObject[] bushes;
    [SerializeField] GameObject[] ferns;
    [SerializeField] GameObject[] rocks;
    [Tooltip("Flat pictures of the trees above, used for the forest on the far hills.")]
    [SerializeField] TreeCard[] treeCards;

    [Header("Built and filled by the generator")]
    [SerializeField] GameObject bridge;
    [Tooltip("The player's shop. Stands on the corner where the first farm track leaves the road.")]
    [SerializeField] GameObject shop;
    [SerializeField] GameObject chimneySmoke;
    [Tooltip("Gets the mesh for the river, the lakes and the flooded terraces.")]
    [SerializeField] MeshFilter water;
    [Tooltip("Gets the mesh for the mountains around the terrain.")]
    [SerializeField] MeshFilter mountains;
    [Tooltip("Gets the mesh for the far villages, which are only scenery.")]
    [SerializeField] MeshFilter hillVillages;
    [Tooltip("Gets the ways from the houses to the shop.")]
    [SerializeField] CustomerSpawner customers;
    [Tooltip("Gets an invisible wall around the village and the farmland, which the player cannot leave.")]
    [SerializeField] MeshCollider playArea;

#if UNITY_EDITOR
    const float Size = 240f;                        // Terrain width in metres, centred on this object.
    const float BaseHeight = 4f, MaxHeight = 90f;   // The valley floor sits at BaseHeight inside the terrain.
    const float StepDepth = 5.6f, StepHeight = 1.5f;
    const int Terraces = 7;                         // Farmed steps on each hillside, above the valley floor.
    const float TerraceEnd = (Terraces + 1) * StepDepth;
    const float FarmSouth = -78f, FarmNorth = 58f;
    const float BankStart = 0.86f;                  // Part of a step that is flat. The rest is the bank up to the next one.
    const float VillageZ = 38f;
    const float WaterLevel = -0.5f;                 // Height of the river and lakes.
    const float NorthLakeZ = 82f, SouthLakeZ = -99f;
    const int TomatoSeeds = 20;                     // Plants reuse this many shapes, so they share meshes.

    // Terrain layer order.
    const int Meadow = 0, Forest = 1, Soil = 2, Path = 3;

    // One stretch of one terrace. "second" is only set when two crops are mixed. Without any crop the field
    // is dug but empty, or left wild.
    class Field
    {
        public Crop first, second;
        public bool wild;
        public float from, to; // Along z.
        public float raised;   // Metres above or below the rest of its terrace.
        public bool Flooded => first != null && first.flooded;
        public float RowSpacing => first != null ? first.rowSpacing : 1.4f;
    }

    // Where a terrace starts and ends at some z: x of its outer edge and of the foot of its bank, and
    // how much longer a step along x is than a step straight across the terrace.
    struct Edges
    {
        public float outer, inner, stretch;
    }

    struct HillVillage
    {
        public Vector2 center;
        public float radius;
    }

    struct House
    {
        public Vector2 center;
        public float angle;
        public List<Vector2> path; // From the road or the square to the door.
    }

    System.Random random;
    Vector2 square, noiseOffset;
    float windingPhase, riverPhase;
    int riverSide; // -1 or 1: the side of the road the river runs on.
    readonly List<Field>[,] fields = new List<Field>[2, Terraces + 1];
    readonly float[,] levels = new float[2, Terraces + 2]; // Height of each terrace.
    Edges[,,] edges;
    const float EdgeSpacing = 0.5f;
    readonly List<House> houses = new List<House>();
    readonly List<HillVillage> farVillages = new List<HillVillage>();
    House shopSite;
    readonly List<(Vector2 a, Vector2 b, float width)> paths = new List<(Vector2, Vector2, float)>();
    readonly List<(Vector2 a, Vector2 b, float width)> ramps = new List<(Vector2, Vector2, float)>();

    // Distances measured once on a half-metre grid, because the ground asks for them millions of times.
    const int GridCells = 480;
    float[,] pathGrid, rampGrid, houseGrid, waterGrid;

    [ContextMenu("Generate")]
    public void Generate()
    {
        random = new System.Random(seed);
        for (int i = 0; i < 5; i++) random.Next(); // Neighbouring seeds start out alike.
        noiseOffset = new Vector2(Range(0f, 1000f), Range(0f, 1000f));

        PlanLayout();
        terrain.transform.localPosition = new Vector3(-Size / 2f, -BaseHeight, -Size / 2f);
        terrain.terrainData.size = new Vector3(Size, MaxHeight, Size);
        ShapeGround();
        PaintGround();
        PlantGrass();
        FillWater();
        ChooseHillVillages();
        RaiseMountains();

        Transform old = transform.Find("Generated");
        if (old != null) DestroyImmediate(old.gameObject);
        Transform root = Group("Generated", transform);
        PlaceHouses(Group("Houses", root));
        PlaceCrops(Group("Crops", root));
        PlaceBridges(Group("Bridges", root));
        PlaceNature(root);
        PlaceShop(root);
        PlanCustomerRoutes(root);
        BuildPlayArea();
        BuildHillVillages(Group("Hill Village Smoke", root));

        EditorUtility.SetDirty(terrain.terrainData);
        EditorSceneManager.MarkSceneDirty(gameObject.scene);
    }

    [ContextMenu("Generate With Random Seed")]
    void GenerateRandom()
    {
        seed = UnityEngine.Random.Range(0, 100000);
        Generate();
    }

    // ---------------------------------------------------------------- Layout

    void PlanLayout()
    {
        houses.Clear();
        paths.Clear();
        ramps.Clear();
        windingPhase = Range(0f, 6.28f);
        riverPhase = Range(0f, 6.28f);
        riverSide = random.Next(2) * 2 - 1;
        square = new Vector2(Center(VillageZ), VillageZ);

        // Six houses in a horseshoe around the square, open towards the road, and two along the road.
        for (int i = 0; i < 6; i++)
        {
            float angle = (Mathf.Lerp(-14f, 194f, i / 5f) + Range(-5f, 5f)) * Mathf.Deg2Rad;
            var outward = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            AddHouse(square + outward * Range(17.8f, 20f), Rotate(-outward, Range(-14f, 14f)), square + outward * 5f);
        }
        for (int side = -1; side <= 1; side += 2)
        {
            float z = VillageZ - 17f + Range(-1.5f, 1.5f);
            var road = new Vector2(RoadX(z), z);
            AddHouse(road + new Vector2(side * 10.5f, 0f), Rotate(new Vector2(-side, 0f), Range(-12f, 12f)), road);
        }

        for (float z = VillageZ; z > FarmSouth; z -= 2f)
            paths.Add((new Vector2(RoadX(z), z), new Vector2(RoadX(z - 2f), z - 2f), 2.8f));

        // A footpath to the lake behind the village.
        AddPath(square + Vector2.up * 5f, new Vector2(Center(NorthLakeZ) + Range(-6f, 6f), NorthLakeZ - 14f), 1.3f, Range(2.5f, 4f) * (random.Next(2) * 2 - 1), 14);

        // Two winding tracks climb each hillside through the terraces.
        for (int side = -1; side <= 1; side += 2)
        for (int i = 0; i < 2; i++)
        {
            float z = i == 0 ? Range(-64f, -46f) : Range(-20f, -4f);
            if (i == 1 && side == -riverSide) PlanShop(z);
            float start = Range(0f, 6.28f), swing = Range(5f, 8f), pace = Range(0.085f, 0.125f);
            float Bend(float d) => swing * Mathf.Sin(d * pace + start) + 1.6f * Mathf.Sin(d * pace * 2.7f + start * 2f);
            Vector2 Track(float d) => new Vector2(RoadX(z) + side * d, z + (Bend(d) - Bend(0f)) * Smooth(0f, 14f, d));
            float length = FloorHalf(z) + TerraceEnd + Range(4f, 16f);
            for (float d = 0f; d < length; d += 2f) ramps.Add((Track(d), Track(d + 2f), 1.8f));
        }
        paths.AddRange(ramps);

        MeasureDistances();
        MeasureTerraces();
        PlanFields();
    }

    // On the village side of the track, with its open front to the road.
    void PlanShop(float trackZ)
    {
        float z = trackZ + 6.6f;
        var along = new Vector2(RoadX(z + 3f) - RoadX(z - 3f), 6f).normalized;
        Vector2 facing = riverSide * new Vector2(along.y, -along.x);
        shopSite = new House { center = new Vector2(RoadX(z), z) - facing * 5.4f, angle = Mathf.Atan2(facing.x, facing.y) * Mathf.Rad2Deg };
    }

    // Distance to the yard around the shop, a rounded rectangle.
    float ShopDistance(Vector2 p)
    {
        Vector3 local = Quaternion.Euler(0f, -shopSite.angle, 0f) * new Vector3(p.x - shopSite.center.x, 0f, p.y - shopSite.center.y);
        float x = Mathf.Max(Mathf.Abs(local.x) - 5.4f, 0f), z = Mathf.Max(Mathf.Abs(local.z - 0.4f) - 3.4f, 0f);
        return Mathf.Sqrt(x * x + z * z) - 1f;
    }

    void AddHouse(Vector2 center, Vector2 facing, Vector2 pathStart)
    {

        Vector2 end = center + facing * 3f;
        int first = paths.Count;
        AddPath(pathStart, end, 1.5f, Range(0.7f, 1.5f) * (random.Next(2) * 2 - 1), 7);
        var path = new List<Vector2> { pathStart };
        for (int i = first; i < paths.Count; i++) path.Add(paths[i].b);
        houses.Add(new House { center = center, angle = Mathf.Atan2(facing.x, facing.y) * Mathf.Rad2Deg, path = path });
    }

    // A path that swings out to one side and back to the other.
    void AddPath(Vector2 from, Vector2 to, float width, float bend, int pieces)
    {
        Vector2 across = Vector2.Perpendicular(to - from).normalized, last = from;
        for (int i = 1; i <= pieces; i++)
        {
            float t = (float)i / pieces;
            Vector2 next = Vector2.Lerp(from, to, t) + across * (bend * Mathf.Sin(t * Mathf.PI * 1.7f) * (1f - t * t * t));
            paths.Add((last, next, width));
            last = next;
        }
    }

    static Vector2 Rotate(Vector2 v, float degrees) => Quaternion.Euler(0f, 0f, degrees) * v;

    // Cuts every terrace into fields of very different sizes. Crops are dealt out like cards, so every
    // valley has a bit of everything.
    void PlanFields()
    {
        List<Crop> dry = new List<Crop>(crops);
        dry.RemoveAll(crop => crop.flooded);
        var deck = new List<Func<Field>>();

        for (int side = 0; side < 2; side++)
        for (int step = 0; step <= Terraces; step++)
        {
            var row = fields[side, step] = new List<Field>();
            float z = FarmSouth + Range(0f, 9f), end = FarmNorth - Range(0f, 10f);
            while (z < end - 5f)
            {
                float size = Range(0f, 1f);
                float length = size < 0.4f ? Range(7f, 13f) : size < 0.78f ? Range(14f, 23f) : Range(26f, 40f);
                if (deck.Count == 0)
                {
                    foreach (Crop crop in crops)
                    {
                        deck.Add(() => new Field { first = crop });
                        deck.Add(() => new Field { first = crop });
                    }
                    for (int i = 0; i < 3; i++)
                        deck.Add(() =>
                        {
                            int a = random.Next(dry.Count), b = (a + 1 + random.Next(dry.Count - 1)) % dry.Count;
                            return new Field { first = dry[a], second = dry[b] };
                        });
                    deck.Add(() => new Field());
                    for (int i = 0; i < 2; i++) deck.Add(() => new Field { wild = true });
                }
                Field field;
                if (Range(0f, 1f) < (step - 4) * 0.13f) field = new Field { wild = true }; // Nature takes over higher up.
                else
                {
                    int card = random.Next(deck.Count);
                    field = deck[card]();
                    deck.RemoveAt(card);
                }
                field.from = z;
                field.to = Mathf.Min(z + length, end);
                field.raised = Range(-0.22f, 0.32f);
                row.Add(field);
                z = field.to + (random.Next(5) == 0 ? Range(2f, 7f) : 0f); // A rough patch here and there.
            }
        }
    }

    // ---------------------------------------------------------------- Shape of the valley

    // The valley floor winds from side to side, and widens around the village.
    float Center(float z) => 11f * Mathf.Sin(z * 0.026f + windingPhase);

    static float FloorHalf(float z) => 18f + 20f * Bump(z - VillageZ, 700f) + 11f * Bump(z - NorthLakeZ, 350f) + 8f * Bump(z - SouthLakeZ, 250f);

    // The road wanders along the side of the floor away from the river, and meets the square in the village.
    float RoadX(float z)
    {
        float wander = 3.6f * Mathf.Sin(z * 0.082f + riverPhase * 2f) + 1.5f * Mathf.Sin(z * 0.19f + windingPhase * 3f);
        return Center(z) + (wander - riverSide * 4f) * (1f - Bump(z - VillageZ, 420f));
    }

    // The river meanders on its side of the road and swings out around the village.
    float RiverX(float z)
    {
        float village = Bump(z - VillageZ, 700f);
        float wander = 3.5f * Mathf.Sin(z * 0.075f + riverPhase) + 1.4f * Mathf.Sin(z * 0.17f + riverPhase * 2.3f);
        return Center(z) + riverSide * (11f + 20.5f * village + wander * (1f - 0.6f * village));
    }

    static float Bump(float distance, float width) => Mathf.Exp(-distance * distance / width);

    // Distance to the river or a lake, negative in the water.
    float WaterDistance(Vector2 p)
    {
        float ragged = (Noise(p, 0.16f) - 0.5f) * 1.6f;
        float z = Mathf.Clamp(p.y, SouthLakeZ, NorthLakeZ);
        float slope = RiverX(z + 0.5f) - RiverX(z - 0.5f);
        float river = new Vector2((p.x - RiverX(z)) / Mathf.Sqrt(1f + slope * slope), p.y - z).magnitude - 2.2f - 1.3f * Noise(p, 0.05f);
        float north = Lake(new Vector2(Center(NorthLakeZ) + riverSide * 3f, NorthLakeZ), new Vector2(19f, 12.5f));
        float south = Lake(new Vector2(Center(SouthLakeZ) + riverSide * 3f, SouthLakeZ), new Vector2(15f, 11f));
        return Mathf.Min(river + ragged * 0.6f, Mathf.Min(north, south) + ragged * 2f);

        float Lake(Vector2 center, Vector2 radius)
        {
            Vector2 offset = p - center;
            return (new Vector2(offset.x / radius.x, offset.y / radius.y).magnitude - 1f) * radius.y;
        }
    }

    // How far up the hillside a point is, in metres measured flat. 0 or less is the valley floor.
    float Uphill(Vector2 p)
    {
        float across = Mathf.Abs(p.x - Center(p.y)) - FloorHalf(p.y) + 11f * (Noise(p, 0.017f) - 0.5f);
        float along = 1.3f * Mathf.Max(p.y - 99f, -114f - p.y); // Both ends of the valley close.
        // Bulges and narrows that make terraces wide in one place and thin in another.
        if (across > 0f) across += Smooth(0f, 9f, across) * (8f * (Noise(p, 0.041f) - 0.5f) + 1.6f * (Noise(p, 0.13f) - 0.5f));
        if (along <= 0f) return across;
        across = Mathf.Max(across, 0f);
        return Mathf.Sqrt(across * across + along * along);
    }

    // The field at a point, and how many metres inside its dug part the point is (negative outside).
    Field FieldAt(Vector2 p, float uphill, out float inside)
    {
        inside = -100f;
        int step = Mathf.FloorToInt(uphill / StepDepth);
        if (step < 0 || step > Terraces || p.y < FarmSouth - 4f || p.y > FarmNorth + 4f) return null;
        if (step == 0 && p.y > 6f) return null; // Keep the ground around the village open.

        int side = p.x < Center(p.y) ? 0 : 1;
        float z = p.y + 5f * (Noise(p, 0.085f) - 0.5f); // Crooked ends.
        Field field = null;
        foreach (Field candidate in fields[side, step])
            if (z >= candidate.from && z < candidate.to) field = candidate;
        if (field == null || field.wild) return field;

        Edges edge = EdgesAt(side, step, p.y);
        float across = Mathf.Min(Mathf.Abs(p.x - edge.outer), Mathf.Abs(edge.inner - p.x)) / edge.stretch;
        if (Mathf.Abs(p.x - Center(p.y)) < Mathf.Abs(edge.outer - Center(p.y)) || Mathf.Abs(p.x - Center(p.y)) > Mathf.Abs(edge.inner - Center(p.y))) across = -across;
        float along = Mathf.Min(z - field.from, field.to - z) - 0.55f;

        // Rounded corners and ragged edges.
        const float corner = 1.7f;
        inside = Mathf.Min(across, along);
        if (across < corner && along < corner) inside = corner - new Vector2(corner - across, corner - along).magnitude;
        inside += 0.5f * (Noise(p, 0.33f) - 0.5f);

        float clear = Mathf.Min(Sample(pathGrid, p) - 0.8f, Mathf.Min(Sample(houseGrid, p) - 2f, Sample(waterGrid, p) - 2.8f));
        inside = Mathf.Min(inside, clear);
        return field;
    }

    // Finds the edges of every terrace once, so that rows can follow them.
    void MeasureTerraces()
    {
        for (int side = 0; side < 2; side++)
        {
            float total = 0f;
            for (int step = 1; step <= Terraces + 1; step++) levels[side, step] = total += Range(0.6f, 1.7f);
            for (int step = 1; step <= Terraces + 1; step++) levels[side, step] *= StepHeight * (Terraces + 1) / total;
        }

        int count = Mathf.CeilToInt((FarmNorth - FarmSouth + 12f) / EdgeSpacing) + 1;
        edges = new Edges[2, Terraces + 1, count];
        for (int side = 0; side < 2; side++)
        for (int step = 0; step <= Terraces; step++)
        for (int k = 0; k < count; k++)
        {
            float z = FarmSouth - 6f + k * EdgeSpacing;
            float outer = OnHillside(side, Mathf.Max(step * StepDepth, 0.1f), z).x, inner = OnHillside(side, (step + BankStart) * StepDepth, z).x;
            float slope = (OnHillside(side, (step + 0.4f) * StepDepth, z + 0.5f).x - OnHillside(side, (step + 0.4f) * StepDepth, z - 0.5f).x);
            float stretch = Mathf.Sqrt(1f + slope * slope), sign = side == 0 ? -1f : 1f;
            edges[side, step, k] = new Edges { outer = outer + sign * 0.6f * stretch, inner = inner - sign * 0.35f * stretch, stretch = stretch };
        }
    }

    Edges EdgesAt(int side, int step, float z)
    {
        float k = Mathf.Clamp((z - FarmSouth + 6f) / EdgeSpacing, 0f, edges.GetLength(2) - 1.001f);
        int i = (int)k;
        Edges a = edges[side, step, i], b = edges[side, step, i + 1];
        return new Edges { outer = Mathf.Lerp(a.outer, b.outer, k - i), inner = Mathf.Lerp(a.inner, b.inner, k - i), stretch = Mathf.Lerp(a.stretch, b.stretch, k - i) };
    }

    float GroundHeight(Vector2 p)
    {
        float height = DryHeight(p, Uphill(p)) * Smooth(0f, 2f, ShopDistance(p));
        float shore = Sample(waterGrid, p);
        if (shore > 2.6f) return height;
        height = Mathf.Lerp(height, 0f, Smooth(2.6f, 0.8f, shore)); // Banks come down to the level of the valley floor.
        return height - 0.95f * Smooth(2.6f, -0.4f, shore) - 1.3f * Smooth(0f, -4.5f, shore);
    }

    float DryHeight(Vector2 p, float uphill)
    {
        float height = 0.12f * (Noise(p, 0.12f) - 0.5f) * Smooth(0f, 3f, Mathf.Min(Sample(pathGrid, p), Sample(houseGrid, p)));
        if (uphill <= 0f) return height;
        height *= 0.3f; // Terraces are level.

        if (uphill < TerraceEnd)
        {
            int side = p.x < Center(p.y) ? 0 : 1, step = Mathf.Min((int)(uphill / StepDepth), Terraces);
            float onStep = uphill / StepDepth - step, even = uphill / StepDepth * StepHeight;
            float slope = Mathf.Lerp(levels[side, step], levels[side, step + 1], onStep);
            float stepped = Mathf.Lerp(levels[side, step], levels[side, step + 1], Smooth(BankStart, 1f, onStep));
            float natural = even + Smooth(0f, 8f, uphill) * Smooth(TerraceEnd, TerraceEnd - 8f, uphill) * 1.6f * (Noise(p, 0.07f) - 0.5f);
            // Farmland is stepped, the tracks through it stay smooth, and the rest is plain hillside.
            height += Mathf.Lerp(natural, Mathf.Lerp(slope, stepped, Smooth(0f, 1.5f, Sample(rampGrid, p))), Farmland(p.y));
        }
        else
        {
            float beyond = uphill - TerraceEnd;
            height += StepHeight * (Terraces + 1) + beyond * 0.25f
                    + Smooth(0f, 28f, beyond) * (2.5f * (Noise(p, 0.06f) - 0.4f) + 10f * Noise(p, 0.024f));
        }

        Field field = FieldAt(p, uphill, out float inside);
        if (field == null || field.wild) return height;
        height += field.raised * Smooth(-0.55f, 0.05f, inside);
        if (inside <= 0f) return height;
        if (field.Flooded) return height - 0.34f * Smooth(0f, 0.4f, inside);
        int bank = p.x < Center(p.y) ? 0 : 1;
        Edges edge = EdgesAt(bank, Mathf.FloorToInt(uphill / StepDepth), p.y);
        float row = Mathf.Abs(p.x - edge.outer) / edge.stretch / field.RowSpacing;
        return height + 0.2f * Smooth(0f, 0.5f, inside) * (0.5f - 0.5f * Mathf.Cos(row * 2f * Mathf.PI)); // Ridges to plant on.
    }

    // 1 along the farmed stretch of the valley, fading to 0 at both ends.
    static float Farmland(float z) => Smooth(FarmSouth - 7f, FarmSouth, z) * Smooth(FarmNorth + 7f, FarmNorth, z);

    void MeasureDistances()
    {
        pathGrid = new float[GridCells + 1, GridCells + 1];
        rampGrid = new float[GridCells + 1, GridCells + 1];
        houseGrid = new float[GridCells + 1, GridCells + 1];
        waterGrid = new float[GridCells + 1, GridCells + 1];
        for (int j = 0; j <= GridCells; j++)
        for (int i = 0; i <= GridCells; i++)
        {
            Vector2 p = ToWorld(i, j, GridCells);
            pathGrid[j, i] = Mathf.Min((p - square).magnitude - 6.5f, Nearest(paths, p)) + 1.1f * (Noise(p, 0.14f) - 0.5f); // Uneven widths.
            rampGrid[j, i] = Nearest(ramps, p);
            float nearest = float.MaxValue;
            foreach (House house in houses) nearest = Mathf.Min(nearest, HouseDistance(p, house));
            houseGrid[j, i] = nearest;
            waterGrid[j, i] = Mathf.Max(WaterDistance(p), 2.6f - 1.3f * nearest); // The banks give way to house yards.
        }

        static float Nearest(List<(Vector2 a, Vector2 b, float width)> lines, Vector2 p)
        {
            float nearest = float.MaxValue;
            foreach (var (a, b, width) in lines)
            {
                Vector2 line = b - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, line) / line.sqrMagnitude);
                nearest = Mathf.Min(nearest, (p - a - line * t).magnitude - width / 2f);
            }
            return nearest;
        }
    }

    // Distance to the yard around a house, a rounded rectangle.
    static float HouseDistance(Vector2 p, House house)
    {
        Vector3 local = Quaternion.Euler(0f, -house.angle, 0f) * new Vector3(p.x - house.center.x, 0f, p.y - house.center.y);
        float x = Mathf.Max(Mathf.Abs(local.x) - 3.6f, 0f), z = Mathf.Max(Mathf.Abs(local.z) - 2.6f, 0f);
        return Mathf.Sqrt(x * x + z * z) - 1.2f;
    }

    static float Sample(float[,] grid, Vector2 p)
    {
        float x = Mathf.Clamp((p.x / Size + 0.5f) * GridCells, 0f, GridCells - 0.001f), y = Mathf.Clamp((p.y / Size + 0.5f) * GridCells, 0f, GridCells - 0.001f);
        int i = (int)x, j = (int)y;
        return Mathf.Lerp(Mathf.Lerp(grid[j, i], grid[j, i + 1], x - i), Mathf.Lerp(grid[j + 1, i], grid[j + 1, i + 1], x - i), y - j);
    }

    // ---------------------------------------------------------------- Ground

    void ShapeGround()
    {
        TerrainData data = terrain.terrainData;
        int resolution = data.heightmapResolution;
        var heights = new float[resolution, resolution];
        for (int j = 0; j < resolution; j++)
        for (int i = 0; i < resolution; i++)
            heights[j, i] = (BaseHeight + GroundHeight(ToWorld(i, j, resolution - 1))) / MaxHeight;
        data.SetHeights(0, 0, heights);
    }

    void PaintGround()
    {
        TerrainData data = terrain.terrainData;
        int resolution = data.alphamapResolution;
        var weights = new float[resolution, resolution, 4];
        for (int j = 0; j < resolution; j++)
        for (int i = 0; i < resolution; i++)
        {
            Vector2 p = ToWorld(i, j, resolution - 1);
            float uphill = Uphill(p), ragged = (Noise(p, 0.8f) - 0.5f) * 0.9f;
            FieldAt(p, uphill, out float inside);
            float onStep = uphill / StepDepth - Mathf.Floor(uphill / StepDepth);
            float soil = Smooth(-0.15f, 0.3f, inside + ragged * 0.3f);
            float path = 1f - Smooth(-0.45f, 0.35f, Sample(pathGrid, p) + ragged);
            path = Mathf.Max(path, 0.8f * (1f - Smooth(-0.8f, 0.5f, Sample(houseGrid, p) + ragged * 1.5f))) * (1f - soil);
            path = Mathf.Max(path, 1f - Smooth(-0.6f, 0.5f, ShopDistance(p) + ragged));
            path = Mathf.Max(path, 1f - Smooth(0.2f, 1.7f, Sample(waterGrid, p) + ragged)); // Pebbly banks and river bed.
            float green = 1f - soil - path;

            // Darker ground in the woods and on the banks between terraces.
            float bank = uphill > 0f && uphill < TerraceEnd ? Smooth(0.8f, 0.9f, onStep) * 0.75f * Farmland(p.y) : 0f;
            float forest = Mathf.Clamp01(Mathf.Max(bank, Woodland(p, uphill) * 0.9f + 0.7f * (Noise(p, 0.09f) - 0.45f)));
            weights[j, i, Meadow] = green * (1f - forest);
            weights[j, i, Forest] = green * forest;
            weights[j, i, Soil] = soil;
            weights[j, i, Path] = path;
        }
        data.SetAlphamaps(0, 0, weights);
    }

    // The terrain's first two details are grass, the rest are flowers.
    void PlantGrass()
    {
        TerrainData data = terrain.terrainData;
        int resolution = data.detailResolution, kinds = data.detailPrototypes.Length;
        var layers = new int[kinds][,];
        for (int k = 0; k < kinds; k++) layers[k] = new int[resolution, resolution];
        for (int j = 0; j < resolution; j++)
        for (int i = 0; i < resolution; i++)
        {
            float roll = Range(0f, 1f), pick = Range(0f, 1f);
            if (roll > 0.5f) continue;
            Vector2 p = ToWorld(i, j, resolution);
            float uphill = Uphill(p);
            FieldAt(p, uphill, out float inside);
            float shore = Sample(waterGrid, p);
            float open = Smooth(0.1f, 1.4f, Mathf.Min(Mathf.Min(Sample(pathGrid, p), Sample(houseGrid, p)), ShopDistance(p))) * (1f - Smooth(-0.35f, -0.1f, inside)) * Smooth(0.7f, 1.7f, shore);
            if (roll > open * Mathf.Lerp(0.5f, 0.3f, Woodland(p, uphill))) continue;

            float flowers = Smooth(0.58f, 0.75f, Noise(p + Vector2.one * 300f, 0.11f)) * 0.3f + 0.012f;
            if (pick < flowers)
            {
                // Each patch is mostly one kind of flower.
                int kind = (int)(Noise(p + Vector2.one * 700f, 0.05f) * 2.99f * (kinds - 2) + pick * 40f) % (kinds - 2);
                layers[2 + kind][j, i] = 1;
            }
            else layers[Noise(p, 0.15f) + (pick - 0.5f) * 0.6f > 0.68f || shore < 2.6f ? 1 : 0][j, i] = 1; // Tall grass by the water.
        }
        for (int k = 0; k < kinds; k++) data.SetDetailLayer(0, 0, k, layers[k]);
    }

    // 0 in the open, 1 deep in the woods: above the terraces, and lower down where there is no farmland.
    float Woodland(Vector2 p, float uphill) =>
        Mathf.Lerp(Smooth(2f, 14f, uphill), Mathf.Max(Smooth(TerraceEnd - 2f, TerraceEnd + 12f, uphill), IsWild(p, uphill) ? 0.4f : 0f), Farmland(p.y));

    bool IsWild(Vector2 p, float uphill)
    {
        Field field = FieldAt(p, uphill, out _);
        return field != null && field.wild;
    }

    // One mesh for the river, the lakes and the flooded terraces. For the water shader, the red vertex
    // colour is the depth in metres, blue marks still paddy water, and the second UV is the current.
    void FillWater()
    {
        var vertices = new List<Vector3>();
        var colors = new List<Color>();
        var currents = new List<Vector2>();
        var triangles = new List<int>();

        const int cells = 300; // 0.8 m
        var corners = new Dictionary<int, int>();
        for (int j = 0; j < cells; j++)
        for (int i = 0; i < cells; i++)
        {
            if (Sample(waterGrid, ToWorld(i, j, cells) + Vector2.one * 0.4f) > 2.1f) continue;
            int a = Corner(i, j), b = Corner(i, j + 1), c = Corner(i + 1, j + 1), d = Corner(i + 1, j);
            triangles.AddRange(new[] { a, b, c, a, c, d });
        }

        const int paddyCells = 600; // 0.4 m
        for (int j = 0; j < paddyCells; j++)
        for (int i = 0; i < paddyCells; i++)
        {
            Vector2 p = ToWorld(i, j, paddyCells) + Vector2.one * 0.2f;
            float uphill = Uphill(p);
            Field field = FieldAt(p, uphill, out float inside);
            if (field == null || !field.Flooded || inside < -0.12f) continue;
            float y = levels[p.x < Center(p.y) ? 0 : 1, Mathf.FloorToInt(uphill / StepDepth)] + field.raised - 0.14f;
            int first = vertices.Count;
            foreach (var corner in new[] { new Vector2(-0.2f, -0.2f), new Vector2(-0.2f, 0.2f), new Vector2(0.2f, 0.2f), new Vector2(0.2f, -0.2f) })
            {
                vertices.Add(new Vector3(p.x + corner.x, y, p.y + corner.y));
                colors.Add(new Color(0.22f, 0f, 1f));
                currents.Add(Vector2.zero);
            }
            triangles.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
        }
        SaveMesh(water.sharedMesh, vertices, triangles, mesh =>
        {
            mesh.SetColors(colors);
            mesh.SetUVs(1, currents);
        });

        int Corner(int i, int j)
        {
            int key = j * (cells + 1) + i;
            if (corners.TryGetValue(key, out int index)) return index;
            Vector2 p = ToWorld(i, j, cells);
            corners.Add(key, index = vertices.Count);
            vertices.Add(new Vector3(p.x, WaterLevel, p.y));
            colors.Add(new Color(Mathf.Max(0f, WaterLevel - GroundHeight(p)), 0f, 0f));

            // The river runs south. It slows down in the lakes.
            var downstream = new Vector2(RiverX(p.y - 1f) - RiverX(p.y), -1f).normalized;
            float inRiver = Smooth(NorthLakeZ - 9f, NorthLakeZ - 17f, p.y) * Smooth(SouthLakeZ + 8f, SouthLakeZ + 16f, p.y);
            currents.Add(downstream * Mathf.Lerp(0.12f, 1f, inRiver));
            return index;
        }
    }

    // A ring of land from the edge of the terrain out to the horizon, covered in forest.
    void RaiseMountains()
    {
        const int around = 480, outward = 96;
        const float horizon = 1050f;
        var vertices = new List<Vector3>();
        var normals = new List<Vector3>();
        var uvs = new List<Vector2>();
        var triangles = new List<int>();

        for (int ring = 0; ring <= outward; ring++)
        for (int i = 0; i < around; i++)
        {
            float angle = 2f * Mathf.PI * i / around;
            var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            Vector2 edge = direction * ((Size / 2f - 1.5f) / Mathf.Max(Mathf.Abs(direction.x), Mathf.Abs(direction.y)));
            Vector2 p = Vector2.Lerp(edge, direction * horizon, Mathf.Pow((float)ring / outward, 1.7f));
            vertices.Add(new Vector3(p.x, MountainHeight(p) - (ring == 0 ? 0.6f : 0f), p.y)); // Tucked under the terrain's edge.
        }
        for (int ring = 0; ring < outward; ring++)
        for (int i = 0; i < around; i++)
        {
            int a = ring * around + i, b = ring * around + (i + 1) % around;
            triangles.AddRange(new[] { a, b, b + around, a, b + around, a + around });
        }
        var slopes = new Vector3[vertices.Count];
        for (int t = 0; t < triangles.Count; t += 3)
        {
            Vector3 normal = Vector3.Cross(vertices[triangles[t + 1]] - vertices[triangles[t]], vertices[triangles[t + 2]] - vertices[triangles[t]]);
            for (int k = 0; k < 3; k++) slopes[triangles[t + k]] += normal;
        }
        foreach (Vector3 slope in slopes) normals.Add(slope.normalized);
        foreach (Vector3 v in vertices) uvs.Add(new Vector2(v.x, v.z) / 48f);

        // The forest: two crossed pictures of a tree for each one. Thicker close to the valley.
        var colors = new List<Color>();
        foreach (Vector3 _ in vertices) colors.Add(Color.white);
        var forest = new List<int>();
        for (int tree = 0; tree < 21000; tree++)
        {
            float angle = Range(0f, 2f * Mathf.PI);
            var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            float edge = Size / 2f / Mathf.Max(Mathf.Abs(direction.x), Mathf.Abs(direction.y)), outside = 330f * Mathf.Pow(Range(0f, 1f), 1.25f);
            Vector2 p = direction * (edge + 1f + outside);
            if (Range(0f, 1f) > 0.45f + 0.55f * Smooth(0.25f, 0.5f, Noise(p, 0.05f))) continue;
            AddTree(p, 1f + 0.5f * Smooth(120f, 330f, outside));
        }
        SaveMesh(mountains.sharedMesh, vertices, triangles, mesh =>
        {
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(colors);
            mesh.subMeshCount = 2;
            mesh.SetTriangles(forest, 1);
            mesh.RecalculateTangents();
        });

        void AddTree(Vector2 p, float scale)
        {
            // Pines grow in patches of their own.
            bool pine = Noise(p, 0.022f) + Range(-0.15f, 0.15f) > 0.55f;
            TreeCard card;
            do card = treeCards[random.Next(treeCards.Length)];
            while (card.pine != pine);

            float size = card.size * scale * Range(0.75f, 1.25f), turn = Range(0f, Mathf.PI);
            var foot = new Vector3(p.x, MountainHeight(p) - 0.5f, p.y);
            bool cleared = InHillVillage(p, 0f);
            for (int plane = 0; plane < 2; plane++)
            {
                var side = new Vector3(Mathf.Cos(turn + plane * Mathf.PI / 2f), 0f, Mathf.Sin(turn + plane * Mathf.PI / 2f)) * (size / 2f);
                int first = vertices.Count;
                for (int corner = 0; corner < 4; corner++)
                {
                    float x = corner == 0 || corner == 3 ? -1f : 1f, y = corner < 2 ? 0f : 1f;
                    float tint = Range(0f, 1f);
                    if (cleared) continue;
                    vertices.Add(foot + side * x + Vector3.up * (y * size));
                    normals.Add((side.normalized * x * 0.7f + Vector3.up * (0.35f + y)).normalized); // Lit like a round tree.
                    uvs.Add(new Vector2(x < 0f ? card.uv.xMin : card.uv.xMax, y < 0.5f ? card.uv.yMin : card.uv.yMax));
                    colors.Add(new Color(0.35f + 0.65f * y, 0f, tint));
                }
                if (cleared) continue;
                forest.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
            }
        }
    }

    // Ridge after ridge, higher the further out they are.
    float MountainHeight(Vector2 p)
    {
        float outside = Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.y)) - Size / 2f;
        float ground = outside < 70f ? GroundHeight(p) : 0f;
        if (outside <= 0f) return ground;
        float broad = Ridge(0.0036f), detail = Smooth(800f, 150f, outside); // Far ridges are plain, soft shapes.
        float tallest = 26f + 0.4f * Mathf.Min(outside, 520f) - 0.55f * Mathf.Max(outside - 640f, 0f); // Falls away behind the last ridges.
        float height = tallest * (0.35f + 0.75f * broad * broad + 0.2f * Mathf.Lerp(Ridge(0.0075f), Ridge(0.0125f), detail)) + 7f * detail * Noise(p, 0.035f);
        return Mathf.Lerp(ground, height, Smooth(0f, 70f, outside));

        // High along winding lines, with rounded crests.
        float Ridge(float frequency)
        {
            float n = 2f * Noise(p, frequency) - 1f;
            return 1f - Mathf.Sqrt(n * n + 0.012f);
        }
    }

    static void SaveMesh(Mesh mesh, List<Vector3> vertices, List<int> triangles, Action<Mesh> addRest)
    {
        mesh.Clear();
        mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.SetVertices(vertices);
        mesh.SetTriangles(triangles, 0);
        addRest(mesh);
        EditorUtility.SetDirty(mesh);
    }

    // ---------------------------------------------------------------- Objects

    void PlaceHouses(Transform parent)
    {
        foreach (House house in houses)
        {
            GameObject item = Spawn(cottage, parent, house.center, house.angle, 1f);
            item.name = "Cottage " + parent.childCount;
            var design = item.GetComponent<Cottage>();
            design.Generate(random.Next(100000));
            PrefabUtility.RecordPrefabInstancePropertyModifications(design);
        }
    }

    void PlaceCrops(Transform parent)
    {
        for (int side = 0; side < 2; side++)
        for (int step = 0; step <= Terraces; step++)
        foreach (Field field in fields[side, step])
        {
            if (field.first == null) continue;
            string name = field.second == null ? field.first.name : field.first.name + " and " + field.second.name;
            Transform group = Group($"{name} ({(side == 0 ? "west" : "east")} terrace {step + 1})", parent);
            bool mixRows = random.Next(2) == 0; // Mixed fields alternate by row or by plant.

            // Rows follow the outer edge of the terrace. There are more of them where it is wider.
            for (int row = 0; row < 40; row++)
            {
                bool any = false;
                float z = field.from - 3f + Range(0f, 0.6f);
                for (int i = 0; z < field.to + 3f; i++)
                {
                    Crop crop = field.second != null && (mixRows ? row : i) % 2 == 1 ? field.second : field.first;
                    Edges edge = EdgesAt(side, step, z);
                    float x = edge.outer + (side == 0 ? -1f : 1f) * (row + 0.5f) * field.RowSpacing * edge.stretch;
                    z += (field.second == null ? crop.spacing : (field.first.spacing + field.second.spacing) / 2f) / edge.stretch;
                    if (Mathf.Abs(x - edge.outer) > Mathf.Abs(edge.inner - edge.outer)) continue;
                    any = true;

                    Vector2 p = new Vector2(x, z) + new Vector2(Range(-0.09f, 0.09f), Range(-0.12f, 0.12f)) * crop.spacing;
                    if (FieldAt(p, Uphill(p), out float inside) != field || inside < 0.4f || Range(0f, 1f) < 0.03f) continue; // The odd gap.
                    GameObject plant = Spawn(crop.prefabs[random.Next(crop.prefabs.Length)], group, p, Range(0f, 360f), Range(0.82f, 1.15f));
                    if (plant.TryGetComponent(out TomatoPlant tomato))
                    {
                        tomato.Generate(random.Next(TomatoSeeds));
                        PrefabUtility.RecordPrefabInstancePropertyModifications(tomato);
                    }
                }
                if (!any) break;
            }
            if (group.childCount == 0) DestroyImmediate(group.gameObject);
        }
    }

    // A bridge wherever a track crosses the river.
    void PlaceBridges(Transform parent)
    {
        float nearest = 0f;
        Vector2 middle = Vector2.zero, along = Vector2.zero;
        foreach (var (a, b, _) in ramps)
        for (int i = 0; i < 6; i++)
        {
            Vector2 p = Vector2.Lerp(a, b, i / 6f);
            float shore = Sample(waterGrid, p);
            if (shore < nearest)
            {
                nearest = shore;
                middle = p;
                along = b - a;
            }
            else if (shore > 2f && nearest < 0f)
            {
                Transform item = Create(bridge, parent).transform;
                item.localPosition = new Vector3(middle.x, 0f, middle.y);
                item.localRotation = Quaternion.Euler(0f, -Mathf.Atan2(along.y, along.x) * Mathf.Rad2Deg, 0f); // Runs along its x axis.
                nearest = 0f;
            }
        }
    }

    // Finds the point on a hillside at a given distance uphill.
    Vector2 OnHillside(int side, float uphill, float z)
    {
        float near = Mathf.Max(FloorHalf(z) - 9f, 0f), far = near + TerraceEnd + 25f;
        for (int i = 0; i < 16; i++)
        {
            float middle = (near + far) / 2f;
            if (Uphill(new Vector2(Center(z) + (side == 0 ? -middle : middle), z)) < uphill) near = middle;
            else far = middle;
        }
        return new Vector2(Center(z) + (side == 0 ? -near : near), z);
    }

    void PlaceNature(Transform root)
    {
        var taken = new List<(Vector2 position, float radius)>();

        // Trees gather in groves with clearings between them. Pines take over higher up.
        float Grove(Vector2 p) => Smooth(0.3f, 0.55f, Noise(p, 0.05f));
        float High(Vector2 p, float uphill) => Smooth(TerraceEnd + 6f, TerraceEnd + 34f, uphill + 26f * (Noise(p, 0.03f) - 0.5f));
        float Shore(Vector2 p) => Smooth(9f, 4f, Sample(waterGrid, p));
        float NearVillage(Vector2 p) => Smooth(36f, 26f, (p - square).magnitude);

        Scatter(bamboos, "Bamboo", 55, 1.9f, 3f, 0.8f, 1.2f, (p, up) => Smooth(0.52f, 0.62f, Noise(p, 0.038f)) * Mathf.Max(Shore(p), Woodland(p, up) * (1f - High(p, up))));
        Scatter(broadleafTrees, "Broadleaf Trees", 470, 2.3f, 3.4f, 0.75f, 1.25f, (p, up) => Woodland(p, up) * Grove(p) * (1f - 0.8f * High(p, up)) + 0.03f);
        Scatter(pines, "Pines", 330, 1.7f, 3f, 0.7f, 1.2f, (p, up) => Woodland(p, up) * Grove(p) * (0.12f + High(p, up)));
        Scatter(palms, "Palms", 34, 1.3f, 1.6f, 0.8f, 1.15f, (p, up) => up > 6f ? 0f : 0.7f * NearVillage(p) + 0.25f * Shore(p));
        Scatter(bananas, "Banana Plants", 48, 1.1f, 1.3f, 0.75f, 1.15f, (p, up) => up > 9f ? 0f : 0.8f * NearVillage(p) + 0.35f * Shore(p));
        Scatter(bushes, "Bushes", 330, 0.9f, 1f, 0.6f, 1.35f, (p, up) => 0.7f * Woodland(p, up) + 0.14f);
        Scatter(ferns, "Ferns", 520, 0.55f, 0.8f, 0.7f, 1.5f, (p, up) => Woodland(p, up) * Smooth(0.35f, 0.6f, Noise(p, 0.12f)) + 0.35f * Shore(p));
        Scatter(rocks, "Rocks", 190, 0.8f, 0.9f, 0.4f, 1.8f, (p, up) => 0.5f * Woodland(p, up) + 0.12f);

        // Stones along the banks.
        Transform banks = Group("River Rocks", root);
        for (int attempt = 0; attempt < 6000 && banks.childCount < 130; attempt++)
        {
            Vector2 p = Anywhere();
            float shore = Sample(waterGrid, p);
            if (shore < -1.2f || shore > 1.5f || Sample(rampGrid, p) < 1.5f) continue;
            Spawn(rocks[random.Next(rocks.Length)], banks, p, Range(0f, 360f), Range(0.25f, 0.95f));
        }

        Vector2 Anywhere() => new Vector2(Range(-0.495f, 0.495f), Range(-0.495f, 0.495f)) * Size;

        void Scatter(GameObject[] prefabs, string name, int count, float radius, float clearance, float minScale, float maxScale, Func<Vector2, float, float> chance)
        {
            Transform parent = Group(name, root);
            for (int attempt = 0; attempt < count * 60 && parent.childCount < count; attempt++)
            {
                Vector2 p = Anywhere();
                float uphill = Uphill(p);
                if (Range(0f, 1f) > chance(p, uphill)) continue;
                if (Mathf.Min(Mathf.Min(Sample(pathGrid, p), Sample(houseGrid, p)), Sample(waterGrid, p) - 0.6f) < clearance) continue;

                // On the terraces only wild plots and small plants on the banks are allowed.
                Field field = FieldAt(p, uphill, out float inside);
                if (field != null && !field.wild && (inside > -radius || radius > 1f)) continue;
                if (taken.Exists(other => (other.position - p).magnitude < other.radius + radius)) continue;
                taken.Add((p, radius));
                Transform item = Spawn(prefabs[random.Next(prefabs.Length)], parent, p, Range(0f, 360f), Range(minScale, maxScale)).transform;
                item.position += Vector3.down * 0.08f;
                item.rotation = Quaternion.Euler(Range(-3f, 3f), item.eulerAngles.y, Range(-3f, 3f));
            }
        }
    }

    // ---------------------------------------------------------------- Shop and far villages

    void PlaceShop(Transform root)
    {
        Transform item = Create(shop, root).transform;
        Vector3 position = OnGround(shopSite.center);
        item.SetPositionAndRotation(position, transform.rotation * Quaternion.Euler(0f, shopSite.angle, 0f));
        foreach (Transform group in root)
        {
            if (group.name == "Crops") foreach (Transform field in group) Clear(field, 0.8f);
            else if (group != item) Clear(group, IsTall(group.name) ? 2.2f : 0.6f);
        }

        void Clear(Transform group, float margin)
        {
            for (int i = group.childCount - 1; i >= 0; i--)
            {
                Vector3 local = transform.InverseTransformPoint(group.GetChild(i).position);
                if (ShopDistance(new Vector2(local.x, local.z)) < margin) DestroyImmediate(group.GetChild(i).gameObject);
            }
        }
    }

    // Customers come from every house, and from both ends of the road.
    void PlanCustomerRoutes(Transform root)
    {
        Transform item = root.Find(shop.name);
        Vector3 front = transform.InverseTransformPoint(item.TransformPoint(new Vector3(-1.6f, 0f, 4.7f)));
        var routes = new List<CustomerSpawner.Route>();
        foreach (House house in houses)
        {
            var points = new List<Vector2>(house.path);
            points.Reverse();
            Vector2 start = house.path[0];
            if ((start - square).magnitude < 6f) points.Add(Vector2.Lerp(start, square, 0.6f)); // Cut across the square.
            AlongRoad(points, Mathf.Min(start.y, VillageZ - 7f), front.z);
            Save(points);
        }
        var south = new List<Vector2>();
        AlongRoad(south, FarmSouth + 6f, front.z);
        Save(south);
        customers.SetPlaces(routes.ToArray(), Array.FindAll(item.GetComponentsInChildren<Transform>(), t => t.name.StartsWith("Window Spot ")));
        EditorUtility.SetDirty(customers);

        void AlongRoad(List<Vector2> points, float from, float to)
        {
            int steps = Mathf.Max(1, Mathf.CeilToInt(Mathf.Abs(to - from) / 2.5f));
            for (int i = 0; i < steps; i++)
            {
                float z = Mathf.Lerp(from, to, (float)i / steps);
                points.Add(new Vector2(RoadX(z), z));
            }
        }

        void Save(List<Vector2> points)
        {
            points.Add(new Vector2(front.x, front.z));
            routes.Add(new CustomerSpawner.Route { points = points.ConvertAll(p => OnGround(p)).ToArray() });
        }
    }

    // Follows the top of the farmland on both sides, and closes the valley before the lakes.
    void BuildPlayArea()
    {
        const float south = FarmSouth - 5f, north = NorthLakeZ - 15f, step = 4f;
        var line = new List<Vector2>();
        for (int side = 0; side < 2; side++)
        for (float t = 0f; t <= 1f; t += step / (north - south))
        {
            float z = side == 0 ? Mathf.Lerp(south, north, t) : Mathf.Lerp(north, south, t);
            line.Add(OnHillside(side, TerraceEnd + 3f, z));
        }
        var vertices = new List<Vector3>();
        var triangles = new List<int>();
        for (int i = 0; i < line.Count; i++)
        {
            Vector3 ground = transform.InverseTransformPoint(OnGround(line[i]));
            vertices.Add(new Vector3(ground.x, -8f, ground.z));
            vertices.Add(new Vector3(ground.x, ground.y + 14f, ground.z));
            int a = i * 2, b = (i + 1) % line.Count * 2;
            triangles.AddRange(new[] { a, a + 1, b + 1, a, b + 1, b, a, b + 1, a + 1, a, b, b + 1 }); // Solid from both sides.
        }
        Mesh mesh = playArea.sharedMesh;
        mesh.Clear();
        mesh.SetVertices(vertices);
        mesh.SetTriangles(triangles, 0);
        EditorUtility.SetDirty(mesh);
        playArea.sharedMesh = null; // Makes the collider notice the change.
        playArea.sharedMesh = mesh;
    }

    static bool IsTall(string group) => group == "Broadleaf Trees" || group == "Pines" || group == "Bamboo" || group == "Palms";

    bool InHillVillage(Vector2 p, float margin)
    {
        foreach (HillVillage village in farVillages)
            if ((p - village.center).magnitude < village.radius * Mathf.Lerp(0.82f, 1.12f, Noise(p, 0.09f)) + margin) return true;
        return false;
    }

    // Looks for spots on the slopes that can be seen from the valley floor. This has its own random numbers,
    // so changing it never changes the valley itself.
    void ChooseHillVillages()
    {
        farVillages.Clear();
        var dice = new System.Random(seed * 31 + 7);
        float Roll(float min, float max) => Mathf.Lerp(min, max, (float)dice.NextDouble());
        var eyes = new[] { new Vector2(RoadX(-35f), -35f), new Vector2(RoadX(8f), 8f), square };
        for (int attempt = 0; attempt < 12000 && farVillages.Count < 26; attempt++)
        {
            float angle = Roll(0f, 2f * Mathf.PI), distance = Roll(88f, 390f);
            Vector2 p = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * distance + new Vector2(0f, 5f);
            float uphill = Uphill(p);
            if (uphill < TerraceEnd + 14f || BuiltDistance(p) < 30f) continue;
            float height = MountainHeight(p);
            var slope = new Vector2(MountainHeight(p + Vector2.right * 8f) - MountainHeight(p - Vector2.right * 8f), MountainHeight(p + Vector2.up * 8f) - MountainHeight(p - Vector2.up * 8f)) / 16f;
            if (slope.magnitude > 0.55f || slope.magnitude < 0.06f) continue;
            if (farVillages.Exists(other => (other.center - p).magnitude < 42f + distance * 0.09f)) continue;

            int seen = 0;
            foreach (Vector2 eye in eyes) if (CanSee(eye, p, height + 6f)) seen++;
            if (seen < 2) continue;
            farVillages.Add(new HillVillage { center = p, radius = Roll(17f, 24f) + distance * 0.025f });
        }

        bool CanSee(Vector2 eye, Vector2 target, float height)
        {
            for (int i = 1; i < 24; i++)
            {
                float t = i / 24f;
                if (MountainHeight(Vector2.Lerp(eye, target, t)) > Mathf.Lerp(3f, height, t)) return false;
            }
            return true;
        }
    }

    float BuiltDistance(Vector2 p) => Mathf.Min(Sample(pathGrid, p), Sample(houseGrid, p));

    // All far villages are one mesh: simple houses with painted fronts, on patches of cleared ground.
    void BuildHillVillages(Transform smokeParent)
    {
        var dice = new System.Random(seed * 17 + 3);
        float Roll(float min, float max) => Mathf.Lerp(min, max, (float)dice.NextDouble());
        var vertices = new List<Vector3>();
        var normals = new List<Vector3>();
        var uvs = new List<Vector2>();
        var houseTriangles = new List<int>();
        var groundTriangles = new List<int>();

        // Measure the real ground, terrain and mountain mesh alike.
        var probe = mountains.gameObject.AddComponent<MeshCollider>();
        probe.sharedMesh = mountains.sharedMesh;
        Physics.SyncTransforms();
        var surfaces = new Collider[] { terrain.GetComponent<TerrainCollider>(), probe };

        // Trees on the terrain make room too.
        Transform root = smokeParent.parent;
        foreach (Transform group in root)
        {
            if (!IsTall(group.name) && group.name != "Bushes" && group.name != "Rocks") continue;
            for (int i = group.childCount - 1; i >= 0; i--)
            {
                Vector3 local = transform.InverseTransformPoint(group.GetChild(i).position);
                if (InHillVillage(new Vector2(local.x, local.z), 0f)) DestroyImmediate(group.GetChild(i).gameObject);
            }
        }

        foreach (HillVillage village in farVillages)
        {
            AddGround(village);
            Vector2 downhill = -village.center.normalized;
            var taken = new List<Vector2>();
            int wanted = Mathf.RoundToInt(village.radius * 0.85f);
            for (int attempt = 0; attempt < 400 && taken.Count < wanted; attempt++)
            {
                float angle = Roll(0f, 2f * Mathf.PI), distance = village.radius * 0.8f * Mathf.Sqrt(Roll(0f, 1f));
                Vector2 p = village.center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * distance;
                if (taken.Exists(other => (other - p).magnitude < 7.6f)) continue;
                taken.Add(p);
                AddFarHouse(p, Mathf.Atan2(downhill.x, downhill.y) * Mathf.Rad2Deg + Roll(-35f, 35f), taken.Count % 13 == 1);
            }
        }
        DestroyImmediate(probe);

        Mesh mesh = hillVillages.sharedMesh;
        mesh.Clear();
        mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uvs);
        mesh.subMeshCount = 2;
        mesh.SetTriangles(houseTriangles, 0);
        mesh.SetTriangles(groundTriangles, 1);
        mesh.RecalculateTangents();
        EditorUtility.SetDirty(mesh);

        float Ground(Vector2 p)
        {
            Vector3 top = transform.TransformPoint(new Vector3(p.x, 900f, p.y));
            float height = float.MinValue;
            foreach (Collider surface in surfaces)
                if (surface.Raycast(new Ray(top, Vector3.down), out RaycastHit hit, 2000f)) height = Mathf.Max(height, hit.point.y - transform.position.y);
            return height == float.MinValue ? MountainHeight(p) : height;
        }

        void AddGround(HillVillage village)
        {
            const int around = 40, rings = 14;
            int first = vertices.Count;
            for (int r = 0; r <= rings; r++)
            for (int a = 0; a < around; a++)
            {
                float angle = 2f * Mathf.PI * a / around, t = (float)r / rings;
                var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                float reach = village.radius * Mathf.Lerp(0.95f, 1.2f, Noise(village.center + direction * 30f, 0.06f));
                Vector2 p = village.center + direction * (reach * t);
                vertices.Add(new Vector3(p.x, Ground(p) + (r == rings ? -0.4f : 0.35f), p.y));
                uvs.Add(Vector2.one * 0.5f + direction * (0.49f * t));
                normals.Add(Vector3.zero);
            }
            for (int r = 0; r < rings; r++)
            for (int a = 0; a < around; a++)
            {
                int i = first + r * around + a, j = first + r * around + (a + 1) % around;
                groundTriangles.AddRange(new[] { i, j, j + around, i, j + around, i + around });
                Vector3 normal = Vector3.Cross(vertices[j + around] - vertices[i + around], vertices[i] - vertices[i + around]).normalized;
                if (normal.y < 0f) normal = -normal;
                foreach (int k in new[] { i, j, i + around, j + around }) normals[k] += normal;
            }
            for (int i = first; i < vertices.Count; i++) normals[i] = (normals[i] + Vector3.up * 0.01f).normalized;
        }

        // The texture has 4 x 4 tiles. From the bottom: fronts, sides and roofs in four styles, then stone and wood.
        void AddFarHouse(Vector2 p, float turn, bool smoke)
        {
            float width = Roll(5f, 7.4f), depth = Roll(4.4f, 5.4f), wall = Roll(2.5f, 3.3f) * (Roll(0f, 1f) < 0.22f ? 1.6f : 1f), rise = depth * Roll(0.5f, 0.68f);
            int style = dice.Next(4), roof = dice.Next(4);
            Quaternion rotation = Quaternion.Euler(0f, turn, 0f);
            float low = float.MaxValue, high = float.MinValue;
            for (int c = 0; c < 4; c++)
            {
                Vector3 corner = rotation * new Vector3((c % 2 - 0.5f) * width, 0f, (c / 2 - 0.5f) * depth);
                float g = Ground(p + new Vector2(corner.x, corner.z));
                low = Mathf.Min(low, g);
                high = Mathf.Max(high, g);
            }
            var origin = new Vector3(p.x, Mathf.Lerp(low, high, 0.7f) + 0.3f, p.y);
            Vector3 At(float x, float y, float z) => origin + rotation * new Vector3(x, y, z);
            float w = width / 2f, d = depth / 2f, foot = low - origin.y - 0.8f;
            Vector3 inside = origin; // Walls face away from here.

            for (int side = -1; side <= 1; side += 2)
            {
                Face(0, 3, At(-w * side, foot, d * side), At(w * side, foot, d * side), At(w * side, 0f, d * side), At(-w * side, 0f, d * side)); // Stone base.
                Face(0, 3, At(w * side, foot, d * side), At(w * side, foot, -d * side), At(w * side, 0f, -d * side), At(w * side, 0f, d * side));
                Face(style, side > 0 ? 0 : 1, At(-w * side, 0f, d * side), At(w * side, 0f, d * side), At(w * side, wall, d * side), At(-w * side, wall, d * side));
                Face(style, 1, At(w * side, 0f, d * side), At(w * side, 0f, -d * side), At(w * side, wall, -d * side), At(w * side, wall, d * side));
                Gable(At(w * side, wall, d * side), At(w * side, wall, -d * side), At(w * side, wall + rise, 0f));
                float eave = 0.6f, over = 0.45f, drop = rise / d * eave;
                Face(roof, 2, At(-(w + over) * side, wall - drop, (d + eave) * side), At((w + over) * side, wall - drop, (d + eave) * side), At((w + over) * side, wall + rise + 0.05f, 0f), At(-(w + over) * side, wall + rise + 0.05f, 0f));
                Face(1, 3, At((w + over) * side, wall - drop - 0.12f, (d + eave) * side), At(-(w + over) * side, wall - drop - 0.12f, (d + eave) * side), At(-(w + over) * side, wall + rise - 0.1f, 0f), At((w + over) * side, wall + rise - 0.1f, 0f));
            }

            // Chimney.
            float cx = w * 0.5f, top = wall + rise + 0.7f;
            inside = At(cx, 0f, -d * 0.3f);
            for (int i = 0; i < 4; i++)
            {
                Quaternion q = Quaternion.Euler(0f, 90f * i, 0f);
                Vector3 a = q * new Vector3(-0.38f, 0f, 0.38f), b = q * new Vector3(0.38f, 0f, 0.38f);
                Face(0, 3, At(cx + a.x, wall, -d * 0.3f + a.z), At(cx + b.x, wall, -d * 0.3f + b.z), At(cx + b.x, top, -d * 0.3f + b.z), At(cx + a.x, top, -d * 0.3f + a.z));
            }
            if (smoke) Create(chimneySmoke, smokeParent).transform.position = transform.TransformPoint(At(cx, top + 0.1f, -d * 0.3f));

            void Gable(Vector3 a, Vector3 b, Vector3 c)
            {
                int first = vertices.Count;
                Vector3 normal = Vector3.Cross(c - a, b - a).normalized;
                if (Vector3.Dot(normal, a - At(0f, wall, 0f)) < 0f) normal = -normal;
                float left = style * 0.25f + 0.03f, bottom = 0.25f + 0.17f;
                Add(a, normal, new Vector2(left, bottom));
                Add(b, normal, new Vector2(left + 0.06f, bottom));
                Add(c, normal, new Vector2(left + 0.03f, bottom + 0.05f));
                Triangle(first, first + 1, first + 2, normal);
            }

            void Face(int column, int row, Vector3 a, Vector3 b, Vector3 c, Vector3 e)
            {
                int first = vertices.Count;
                Vector3 normal = Vector3.Cross(e - a, b - a).normalized;
                Vector3 middle = (a + b + c + e) / 4f;
                bool under = row == 3 && column == 1;
                if (under ? normal.y > 0f : row == 2 ? normal.y < 0f : Vector3.Dot(normal, middle - inside) < 0f) normal = -normal;
                float x0 = column * 0.25f + 0.004f, x1 = x0 + 0.242f, y0 = row * 0.25f + 0.004f, y1 = y0 + 0.242f;
                Add(a, normal, new Vector2(x0, y0));
                Add(b, normal, new Vector2(x1, y0));
                Add(c, normal, new Vector2(x1, y1));
                Add(e, normal, new Vector2(x0, y1));
                Triangle(first, first + 1, first + 2, normal);
                Triangle(first, first + 2, first + 3, normal);
            }

            void Add(Vector3 position, Vector3 normal, Vector2 uv)
            {
                vertices.Add(position);
                normals.Add(normal);
                uvs.Add(uv);
            }

            void Triangle(int a, int b, int c, Vector3 facing)
            {
                if (Vector3.Dot(Vector3.Cross(vertices[b] - vertices[a], vertices[c] - vertices[a]), facing) < 0f) (b, c) = (c, b);
                houseTriangles.AddRange(new[] { a, b, c });
            }
        }
    }

    // ---------------------------------------------------------------- Helpers

    static Transform Group(string name, Transform parent)
    {
        var group = new GameObject(name).transform;
        group.SetParent(parent, false);
        return group;
    }

    static GameObject Create(GameObject prefab, Transform parent) => (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);

    GameObject Spawn(GameObject prefab, Transform parent, Vector2 position, float turn, float scale)
    {
        GameObject item = Create(prefab, parent);
        item.transform.position = OnGround(position);
        item.transform.rotation = Quaternion.Euler(0f, turn, 0f);
        item.transform.localScale = Vector3.one * scale;
        return item;
    }

    Vector3 OnGround(Vector2 p)
    {
        Vector3 position = transform.position + new Vector3(p.x, 0f, p.y);
        position.y = terrain.SampleHeight(position) + terrain.transform.position.y;
        return position;
    }

    static Vector2 ToWorld(int i, int j, int cells) => new Vector2((float)i / cells - 0.5f, (float)j / cells - 0.5f) * Size;

    float Noise(Vector2 p, float frequency) =>
        Mathf.Clamp01(Mathf.PerlinNoise((p.x + 500f) * frequency + noiseOffset.x, (p.y + 500f) * frequency + noiseOffset.y));

    static float Smooth(float from, float to, float value)
    {
        float t = Mathf.Clamp01((value - from) / (to - from));
        return t * t * (3f - 2f * t);
    }

    float Range(float min, float max) => Mathf.Lerp(min, max, (float)random.NextDouble());
#endif
}
