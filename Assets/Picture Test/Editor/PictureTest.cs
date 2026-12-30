using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Random = System.Random;

/// <summary>Builds the "Picture Test" scene: a small area in the style of the reference picture.</summary>
public static class PictureTest
{
    const string Folder = "Assets/Picture Test/";
    const float Area = 160f, AreaX = -80f, AreaZ = -30f, Eye = 2.3f, Focal = 1008f; // Focal length in pixels of the 1672 x 941 picture.
    static readonly string[] Kinds = { "Plaster", "Wood", "Stone", "Roof", "Paint", "Cliff", "Leaves", "Bush", "Far" };
    const int Plaster = 0, Wood = 1, Stone = 2, Roof = 3, Paint = 4, Cliff = 5, Leaves = 6, Bush = 7, Far = 8;
    static Dictionary<string, Material> materials;
    static Transform world;

    static Color C(int r, int g, int b) => new Color(r / 255f, g / 255f, b / 255f);
    static readonly Color Cream = C(253, 232, 202), Timber = C(228, 144, 82), StoneGrey = C(190, 178, 178), Glass = C(48, 120, 160);
    static readonly Color Green = C(125, 192, 98), Red = C(248, 100, 70), Brown = C(178, 106, 74), Blue = C(64, 128, 214), Yellow = C(250, 200, 62), Orange = C(238, 142, 52);

    // ---------------------------------------------------------------- mesh building

    class Shape
    {
        public readonly List<Vector3> points = new(), normals = new(), grow = new();
        public readonly List<Vector2> uvs = new();
        public readonly List<Vector4> edges = new(); // Place on a face and the size of the face, for lines drawn along its edges.
        public readonly List<Color> colors = new();
        public readonly List<int>[] triangles = Kinds.Select(_ => new List<int>()).ToArray();
        int start;

        public void Begin() => start = points.Count;

        // The line around a part grows along the average of the faces that meet in each corner.
        public void End(Color color, float line = 1f)
        {
            Color c = color.linear;
            c.a = line;
            var sums = new Dictionary<Vector3Int, Vector3>();
            Vector3Int Key(Vector3 p) => Vector3Int.RoundToInt(p * 2000f);
            var seen = new HashSet<(Vector3Int, Vector3Int)>();
            for (int i = start; i < points.Count; i++)
                if (seen.Add((Key(points[i]), Vector3Int.RoundToInt(normals[i] * 50f))))
                    sums[Key(points[i])] = sums.GetValueOrDefault(Key(points[i])) + normals[i];
            for (int i = start; i < points.Count; i++)
            {
                grow.Add(sums[Key(points[i])].normalized);
                colors.Add(c);
            }
            Pad();
        }

        void Pad() { while (edges.Count < points.Count) edges.Add(Vector4.zero); }

        // The last face with four corners gets lines along its edges, or only along its length.
        public void DrawEdges(bool lengthOnly)
        {
            int f = points.Count - 4;
            float a = Vector3.Distance(points[f], points[f + 1]), b = Vector3.Distance(points[f + 1], points[f + 2]);
            while (edges.Count < f) edges.Add(Vector4.zero);
            for (int i = 0; i < 4; i++)
            {
                float x = i == 1 || i == 2 ? a : 0f, y = i > 1 ? b : 0f;
                edges.Add(lengthOnly ? new Vector4(50f, y, 100f, b) : new Vector4(x, y, a, b));
            }
        }

        public void Face(int kind, Vector3 outward, Vector2 shift, float scale, params Vector3[] corners)
        {
            Vector3 normal = Vector3.zero;
            for (int i = 1; i < corners.Length - 1; i++) normal += Vector3.Cross(corners[i] - corners[0], corners[i + 1] - corners[0]);
            normal.Normalize();
            if (Vector3.Dot(normal, outward) < 0f) { Array.Reverse(corners); normal = -normal; }
            int first = points.Count;
            // Texture runs along the longest edge for wood, and along the ground for everything else.
            Vector3 along = corners[1] - corners[0];
            if (kind == Wood) { for (int i = 0; i < corners.Length; i++) { Vector3 e = corners[(i + 1) % corners.Length] - corners[i]; if (e.sqrMagnitude > along.sqrMagnitude) along = e; } }
            else along = Mathf.Abs(normal.y) > 0.9f ? Vector3.right : Vector3.Cross(Vector3.up, normal);
            along.Normalize();
            Vector3 up = Vector3.Cross(normal, along);
            foreach (Vector3 p in corners)
            {
                points.Add(p);
                normals.Add(normal);
                uvs.Add(shift + new Vector2(Vector3.Dot(p, along), Vector3.Dot(p, up) * (kind == Stone ? 2f : 1f)) * scale);
            }
            for (int i = 1; i < corners.Length - 1; i++) triangles[kind].AddRange(new[] { first, first + i, first + i + 1 });
        }

        public void Quad(int kind, Vector3 outward, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
        {
            Vector3 normal = Vector3.Cross(b - a, c - a) + Vector3.Cross(c - a, d - a);
            normal.Normalize();
            int f = points.Count;
            points.AddRange(new[] { a, b, c, d });
            uvs.AddRange(new[] { ua, ub, uc, ud });
            bool flip = Vector3.Dot(normal, outward) < 0f;
            for (int i = 0; i < 4; i++) normals.Add(flip ? -normal : normal);
            triangles[kind].AddRange(flip ? new[] { f, f + 2, f + 1, f, f + 3, f + 2 } : new[] { f, f + 1, f + 2, f, f + 2, f + 3 });
        }

        public GameObject Build(string name, Vector3 position, float yaw = 0f, bool solid = false)
        {
            var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(points); mesh.SetNormals(normals); mesh.SetUVs(0, uvs); mesh.SetUVs(1, grow); mesh.SetUVs(2, edges); mesh.SetColors(colors);
            int[] used = Enumerable.Range(0, Kinds.Length).Where(k => triangles[k].Count > 0).ToArray();
            mesh.subMeshCount = used.Length;
            for (int i = 0; i < used.Length; i++) mesh.SetTriangles(triangles[used[i]], i);
            mesh.RecalculateBounds();
            return Place(name, mesh, used.Select(k => materials[Kinds[k]]).ToArray(), position, yaw, solid);
        }
    }

    static GameObject Place(string name, Mesh mesh, Material[] with, Vector3 position, float yaw, bool solid)
    {
        if (!AssetDatabase.Contains(mesh)) AssetDatabase.CreateAsset(mesh, AssetDatabase.GenerateUniqueAssetPath(Folder + "Meshes/" + name + ".asset"));
        var made = new GameObject(name);
        made.transform.SetParent(world, false);
        made.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
        made.AddComponent<MeshFilter>().sharedMesh = mesh;
        made.AddComponent<MeshRenderer>().sharedMaterials = with;
        if (solid) made.AddComponent<MeshCollider>().sharedMesh = mesh;
        return made;
    }

    // Maps along, up and outward on a wall to a place in the house.
    delegate Vector3 Wall(float along, float up, float outward);

    static Random dice = new Random(1);
    static float R(float a, float b) => a + (b - a) * (float)dice.NextDouble();
    static Vector2 Anywhere => new Vector2(R(0, 1), R(0, 1));

    static void Box(Shape s, int kind, Color color, Wall w, float a, float u, float o, float sizeA, float sizeU, float sizeO, float line = 1f)
    {
        var c = new Vector3[8];
        for (int i = 0; i < 8; i++) c[i] = w(a + ((i & 1) == 0 ? -0.5f : 0.5f) * sizeA, u + ((i & 2) == 0 ? -0.5f : 0.5f) * sizeU, o + ((i & 4) == 0 ? -0.5f : 0.5f) * sizeO);
        Vector3 middle = w(a, u, o);
        s.Begin();
        foreach (int[] f in new[] { new[] { 0, 1, 3, 2 }, new[] { 4, 5, 7, 6 }, new[] { 0, 1, 5, 4 }, new[] { 2, 3, 7, 6 }, new[] { 0, 2, 6, 4 }, new[] { 1, 3, 7, 5 } })
        {
            Vector3[] q = f.Select(i => c[i]).ToArray();
            s.Face(kind, (q[0] + q[2]) / 2f - middle, Anywhere, kind == Stone ? 1f / 2.4f : 1f, q);
            if (line >= 0.9f && kind != Stone) s.DrawEdges(false);
        }
        s.End(color, line);
    }

    // A bar with a rectangular cross-section along a path. "across" says where its height points at every step.
    static void Bar(Shape s, int kind, Color color, IList<Vector3> path, IList<Vector3> across, Vector3 side, float low, float high, float width, float line = 1f, float scale = 1f)
    {
        s.Begin();
        float length = 0f;
        Vector2 shift = Anywhere;
        Vector3 P(int i, int k) => path[i] + across[i] * ((k & 1) == 0 ? low : high) + side * ((k & 2) == 0 ? -width / 2f : width / 2f);
        for (int i = 0; i < path.Count - 1; i++)
        {
            float next = length + Vector3.Distance(path[i], path[i + 1]);
            Vector3 middle = (P(i, 0) + P(i, 3) + P(i + 1, 0) + P(i + 1, 3)) / 4f;
            foreach (var (k, m, wide) in new[] { (0, 1, high - low), (2, 3, high - low), (0, 2, width), (1, 3, width) })
            {
                Vector3 a = P(i, k), b = P(i + 1, k), c = P(i + 1, m), d = P(i, m);
                s.Quad(kind, (a + b + c + d) / 4f - middle, a, b, c, d,
                    shift + new Vector2(length, 0) * scale, shift + new Vector2(next, 0) * scale, shift + new Vector2(next, wide) * scale, shift + new Vector2(length, wide) * scale);
                if (line >= 0.9f) s.DrawEdges(true);
            }
            length = next;
        }
        int n = path.Count - 1;
        s.Face(kind, path[0] - path[1], shift, scale, P(0, 0), P(0, 1), P(0, 3), P(0, 2));
        s.Face(kind, path[n] - path[n - 1], shift, scale, P(n, 0), P(n, 1), P(n, 3), P(n, 2));
        s.End(color, line);
    }

    static void Tube(Shape s, int kind, Color color, Vector3 from, Vector3 to, float r0, float r1, int sides = 8, float line = 1f)
    {
        s.Begin();
        Vector3 up = (to - from).normalized, x = Vector3.Cross(up, Mathf.Abs(up.y) > 0.8f ? Vector3.forward : Vector3.up).normalized, z = Vector3.Cross(up, x);
        int first = s.points.Count;
        for (int i = 0; i <= sides; i++)
        {
            float t = i * Mathf.PI * 2f / sides;
            Vector3 d = x * Mathf.Cos(t) + z * Mathf.Sin(t);
            s.points.Add(from + d * r0); s.points.Add(to + d * r1);
            s.normals.Add(d); s.normals.Add(d);
            s.uvs.Add(new Vector2(0, i * 0.12f)); s.uvs.Add(new Vector2((to - from).magnitude, i * 0.12f));
            if (i < sides) { int a = first + i * 2; s.triangles[kind].AddRange(new[] { a, a + 2, a + 1, a + 1, a + 2, a + 3 }); }
        }
        Vector3 check = Vector3.Cross(s.points[first + 2] - s.points[first], s.points[first + 1] - s.points[first]);
        if (Vector3.Dot(check, s.normals[first]) < 0f) { var t = s.triangles[kind]; for (int i = t.Count - sides * 6; i < t.Count; i += 3) (t[i + 1], t[i + 2]) = (t[i + 2], t[i + 1]); }
        s.Face(kind, up, Vector2.zero, 1f, Enumerable.Range(0, sides).Select(i => s.points[first + i * 2 + 1]).ToArray());
        s.End(color, line);
    }

    static Mesh ball;

    // A leafy ball with scalloped bumps. "top" and "bottom" are the whole crown's height, for its shading.
    static void Blob(Shape s, int kind, Vector3 middle, Vector3 size, float bottom, float top, float bumps = 0.2f, float line = 1f)
    {
        ball ??= Icosphere(3);
        Vector3[] spots = Enumerable.Range(0, 30).Select(_ => new Vector3(R(-1, 1), R(-1, 1), R(-1, 1)).normalized).ToArray();
        s.Begin();
        int first = s.points.Count;
        Vector3[] b = ball.vertices;
        int[] tris = ball.triangles;
        var p = new Vector3[b.Length];
        for (int i = 0; i < b.Length; i++)
        {
            float near = 9f;
            Vector3 v = b[i];
            for (int k = 0; k < spots.Length; k++) { float x = spots[k].x - v.x, y = spots[k].y - v.y, z = spots[k].z - v.z; near = Mathf.Min(near, x * x + y * y + z * z); }
            p[i] = middle + Vector3.Scale(v, size) * (1f + bumps * (Mathf.Sqrt(Mathf.Max(0f, 1f - near / 0.42f)) - 0.6f));
        }
        var n = new Vector3[b.Length];
        for (int i = 0; i < tris.Length; i += 3)
        {
            Vector3 f = Vector3.Cross(p[tris[i + 1]] - p[tris[i]], p[tris[i + 2]] - p[tris[i]]);
            for (int k = 0; k < 3; k++) n[tris[i + k]] += f;
        }
        for (int i = 0; i < b.Length; i++)
        {
            s.points.Add(p[i]);
            s.normals.Add((n[i].normalized * 0.5f + Vector3.Scale(b[i], new Vector3(1f / size.x, 1f / size.y, 1f / size.z)).normalized * 0.5f).normalized);
            s.uvs.Add(new Vector2(0f, Mathf.InverseLerp(bottom, top, p[i].y)));
        }
        for (int i = 0; i < tris.Length; i++) s.triangles[kind].Add(first + tris[i]);
        for (int i = first; i < s.points.Count; i++) { s.grow.Add(s.normals[i]); s.colors.Add(new Color(1f, 1f, 1f, line)); s.edges.Add(Vector4.zero); }
    }

    static Mesh Icosphere(int steps)
    {
        float t = (1f + Mathf.Sqrt(5f)) / 2f;
        var v = new List<Vector3> { new(-1, t, 0), new(1, t, 0), new(-1, -t, 0), new(1, -t, 0), new(0, -1, t), new(0, 1, t), new(0, -1, -t), new(0, 1, -t), new(t, 0, -1), new(t, 0, 1), new(-t, 0, -1), new(-t, 0, 1) };
        for (int i = 0; i < 12; i++) v[i] = v[i].normalized;
        var f = new List<int> { 0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11, 1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8, 3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9, 4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1 };
        for (int step = 0; step < steps; step++)
        {
            var halves = new Dictionary<(int, int), int>();
            int Half(int a, int b)
            {
                var key = (Mathf.Min(a, b), Mathf.Max(a, b));
                if (!halves.TryGetValue(key, out int m)) { halves[key] = m = v.Count; v.Add((v[a] + v[b]).normalized); }
                return m;
            }
            var g = new List<int>();
            for (int i = 0; i < f.Count; i += 3)
            {
                int a = Half(f[i], f[i + 1]), b = Half(f[i + 1], f[i + 2]), c = Half(f[i + 2], f[i]);
                g.AddRange(new[] { f[i], a, c, f[i + 1], b, a, f[i + 2], c, b, a, b, c });
            }
            f = g;
        }
        if (Vector3.Dot(Vector3.Cross(v[f[1]] - v[f[0]], v[f[2]] - v[f[0]]), v[f[0]]) < 0f) f.Reverse();
        var mesh = new Mesh();
        mesh.SetVertices(v); mesh.SetTriangles(f, 0);
        return mesh;
    }

    // ---------------------------------------------------------------- houses

    class HouseSpec
    {
        public float half = 2.3f, length = 5.6f, wall = 2.35f, rise = 2.75f;
        public Color roof = Green, shutters = Blue, door = C(24, 88, 190);
        public bool porch, roundWindow = true, frontWindow = true, chimney = true;
        public float chimneyAt = 0.7f;
        public Action<Shape, Wall, Wall> extra; // Gets the left and right walls.
    }

    static void Window(Shape s, Wall w, float a, float u, float width, float height, Color? shutters, bool flowers = false)
    {
        Box(s, Paint, Glass, w, a, u, 0.03f, width, height, 0.04f, 0f);
        s.Begin(); // A lighter slanted shine.
        s.Face(Paint, w(a, u, 1f) - w(a, u, 0f), Vector2.zero, 1f, w(a - width * 0.42f, u - height * 0.45f, 0.054f), w(a - width * 0.15f, u - height * 0.45f, 0.054f), w(a + width * 0.42f, u + height * 0.42f, 0.054f), w(a + width * 0.12f, u + height * 0.42f, 0.054f));
        s.End(C(70, 146, 180), 0f);
        float bar = 0.085f;
        Color dark = Color.Lerp(Timber, C(150, 84, 48), 0.35f);
        Box(s, Wood, dark, w, a, u, 0.07f, bar * 0.8f, height, 0.05f, 0.7f);
        Box(s, Wood, dark, w, a, u, 0.07f, width, bar * 0.8f, 0.05f, 0.7f);
        foreach (int side in new[] { -1, 1 }) Box(s, Wood, dark, w, a + side * (width + bar) / 2f, u, 0.08f, bar, height + bar * 2f, 0.12f, 0.8f);
        Box(s, Wood, Timber, w, a, u + height / 2f + bar, 0.10f, width + 0.34f, bar * 1.5f, 0.18f);
        Box(s, Wood, Timber, w, a, u - height / 2f - bar * 1.1f, 0.13f, width + 0.42f, bar * 1.9f, 0.26f);
        if (shutters is Color paint)
            foreach (int side in new[] { -1, 1 })
            {
                float wide = width * 0.52f, at = a + side * (width / 2f + bar + 0.03f + wide / 2f);
                Box(s, Wood, paint, w, at, u, 0.05f, wide, height + 0.10f, 0.07f);
                foreach (float g in new[] { -0.17f, 0.17f }) Box(s, Paint, C(14, 22, 44), w, at + g * wide, u, 0.087f, 0.012f, height * 0.94f, 0.006f, 0f);
                foreach (int e in new[] { -1, 1 }) Box(s, Wood, Color.Lerp(paint, Color.white, 0.08f), w, at, u + e * height * 0.33f, 0.10f, wide * 0.84f, 0.10f, 0.04f, 0.7f);
            }
        if (flowers) FlowerBox(s, w, a, u - height / 2f - 0.30f, width + 0.2f);
    }

    static void FlowerBox(Shape s, Wall w, float a, float u, float width)
    {
        Box(s, Wood, C(196, 108, 62), w, a, u, 0.24f, width, 0.24f, 0.28f);
        for (int i = 0; i < 7; i++) Blob(s, Leaves, w(a + (i / 6f - 0.5f) * width * 0.95f, u + R(0.14f, 0.24f), 0.24f + R(-0.08f, 0.1f)), Vector3.one * R(0.10f, 0.15f), u, u + 0.6f, 0.2f, 0.5f);
        Color[] petals = { C(255, 150, 170), C(255, 250, 240), C(255, 206, 96), C(246, 92, 92) };
        for (int i = 0; i < 15; i++) Box(s, Paint, petals[dice.Next(4)], w, a + (i / 14f - 0.5f) * width, u + R(0.2f, 0.38f), 0.26f + R(0f, 0.16f), R(0.07f, 0.11f), R(0.07f, 0.11f), 0.07f, 0.45f);
    }

    static void Door(Shape s, Wall w, float a, float floor, Color paint, float size = 1f)
    {
        float half = 0.46f * size, straight = 1.35f * size;
        var arch = new List<Vector2> { new(-half, 0f), new(-half, straight) };
        for (int i = 1; i < 8; i++) { float t = Mathf.PI * (1f - i / 8f); arch.Add(new Vector2(Mathf.Cos(t) * half, straight + Mathf.Sin(t) * half * 1.15f)); }
        arch.Add(new Vector2(half, straight)); arch.Add(new Vector2(half, 0f));
        Vector3 outward = w(0f, 0f, 1f) - w(0f, 0f, 0f);
        s.Begin();
        s.Face(Wood, outward, Anywhere, 1f, arch.Select(p => w(a + p.x, floor + p.y, 0.04f)).ToArray());
        s.End(paint, 0f);
        foreach (float g in new[] { -0.24f * size, 0f, 0.24f * size }) Box(s, Paint, C(10, 16, 40), w, a + g, floor + 0.88f * size, 0.043f, 0.014f, 1.72f * size - Mathf.Abs(g) * 0.5f, 0.006f, 0f);
        foreach (float h in new[] { 0.42f * size, 1.32f * size }) Box(s, Wood, Color.Lerp(paint, Color.white, 0.07f), w, a, floor + h, 0.06f, half * 1.9f, 0.13f, 0.04f, 0.7f);
        Box(s, Paint, C(240, 190, 70), w, a - 0.33f * size, floor + 0.85f * size, 0.09f, 0.06f, 0.13f, 0.06f, 0.6f);
        var path = arch.Select(p => w(a + p.x, floor + p.y, 0.07f)).ToList();
        var away = arch.Select(p => (w(p.x, Mathf.Max(0f, p.y - straight) * 0.9f, 0f) - w(0f, 0f, 0f)).normalized).ToList();
        Bar(s, Wood, Timber, path, away, outward, 0f, 0.15f, 0.16f);
    }

    static GameObject House(string name, HouseSpec h, Vector3 position, float yaw, float scale = 1f)
    {
        dice = new Random(name.GetHashCode() & 0xffff);
        var s = new Shape();
        const float over = 0.55f, foot = 0.44f;
        float W = h.half, L = h.length, eaveX = W + 0.5f, eaveY = h.wall - 0.12f, ridge = h.wall + h.rise;
        Wall front = (a, u, o) => new Vector3(a, u, -o), back = (a, u, o) => new Vector3(a, u, L + o);
        Wall left = (a, u, o) => new Vector3(-W - o, u, a), right = (a, u, o) => new Vector3(W + o, u, a);

        // The roof falls steeply from the ridge and flattens out at the eaves.
        const int N = 12;
        float Fall(float t) => 0.55f * (1f - Mathf.Pow(1f - t, 2f)) + 0.45f * t;
        Vector2 Slope(float t) => new Vector2(eaveX * t, Mathf.Lerp(ridge, eaveY, Fall(t)));
        float End(float t) => over + 0.30f * (1f - t) * (1f - t); // The peak leans forward.
        float RoofAt(float x) { float t = Mathf.Abs(x) / eaveX; return Slope(t).y; }

        // Walls and gables.
        s.Begin();
        foreach (Wall w in new[] { front, back })
        {
            Vector3 o = w(0, 0, 1) - w(0, 0, 0);
            s.Face(Plaster, o, Vector2.zero, 0.3f, w(-W, 0, 0), w(-W, h.wall, 0), w(W, h.wall, 0), w(W, 0, 0));
            for (int i = 0; i < 12; i++)
            {
                float x0 = Mathf.Lerp(-W, W, i / 12f), x1 = Mathf.Lerp(-W, W, (i + 1) / 12f);
                s.Face(Plaster, o, Vector2.zero, 0.3f, w(x0, h.wall, 0), w(x0, RoofAt(x0) - 0.05f, 0), w(x1, RoofAt(x1) - 0.05f, 0), w(x1, h.wall, 0));
            }
        }
        foreach (Wall w in new[] { left, right }) s.Face(Plaster, w(0, 0, 1) - w(0, 0, 0), Vector2.zero, 0.3f, w(0, 0, 0), w(0, h.wall + 0.2f, 0), w(L, h.wall + 0.2f, 0), w(L, 0, 0));
        s.End(Cream, 0f);

        // Stone foot with big corner stones, and corner posts on top.
        Box(s, Stone, StoneGrey, (a, u, o) => new Vector3(a, u, o), 0f, foot / 2f - 0.35f, L / 2f, W * 2f + 0.16f, foot + 0.7f, L + 0.16f);
        foreach (int x in new[] { -1, 1 })
            foreach (float z in new[] { 0f, L })
            {
                Box(s, Paint, StoneGrey, (a, u, o) => new Vector3(a, u, o), x * (W - 0.10f), foot / 2f - 0.33f, z + (z > 0 ? -0.1f : 0.1f), 0.46f, foot + 0.68f, 0.46f);
                Box(s, Wood, Timber, (a, u, o) => new Vector3(a, u, o), x * (W - 0.09f), (h.wall + foot) / 2f, z + (z > 0 ? -0.09f : 0.09f), 0.30f, h.wall - foot, 0.30f);
            }

        // Timber on the gables.
        foreach (Wall w in new[] { front, back })
        {
            Box(s, Wood, Timber, w, 0f, h.wall + 0.02f, 0.04f, W * 2f + 0.12f, 0.24f, 0.16f);
            foreach (int x in new[] { -1, 1 })
            {
                float low = W * 0.52f, high = W * 0.24f;
                Vector3 a = w(x * low, h.wall + 0.12f, 0.03f), b = w(x * high, RoofAt(high) - 0.12f, 0.03f), across = (w(x, 0.3f, 0) - w(0, 0, 0)).normalized;
                Bar(s, Wood, Timber, new[] { a, b }, new[] { across, across }, w(0, 0, 1) - w(0, 0, 0), -0.08f, 0.08f, 0.10f, 0.9f);
            }
            if (h.roundWindow)
            {
                float u = h.wall + h.rise * 0.40f, r = W * 0.135f;
                Vector3 o = w(0, 0, 1) - w(0, 0, 0);
                Vector3[] ring = Enumerable.Range(0, 21).Select(i => i * Mathf.PI / 10f).Select(t => w(Mathf.Cos(t) * r, u + Mathf.Sin(t) * r, 0.05f)).ToArray();
                s.Begin(); s.Face(Paint, o, Vector2.zero, 1f, ring.Take(20).ToArray()); s.End(Glass, 0f);
                Box(s, Wood, Timber, w, 0f, u, 0.07f, 0.05f, r * 2f, 0.04f, 0.7f);
                Box(s, Wood, Timber, w, 0f, u, 0.07f, r * 2f, 0.05f, 0.04f, 0.7f);
                Bar(s, Wood, Timber, ring, ring.Select(p => (p - w(0, u, 0.05f)).normalized).ToArray(), o, 0f, 0.09f, 0.14f);
            }
        }
        if (h.frontWindow) Window(s, front, 0f, 1.42f, W * 0.40f, 0.86f, h.shutters);

        // Roof: tiles on top, wood below, and a curved board at both ends.
        foreach (int x in new[] { -1, 1 })
        {
            Vector3 P(float t, float along, float lift) { Vector2 q = Slope(t); return new Vector3(x * q.x, q.y + lift, Mathf.Lerp(-End(t), L + End(t), along)); }
            s.Begin();
            float arc = 0f;
            Vector2 shift = Anywhere;
            for (int i = 0; i < N; i++)
            {
                float t0 = i / (float)N, t1 = (i + 1f) / N, step = Vector2.Distance(Slope(t0), Slope(t1));
                Vector2 U(float t, float along, float d) => shift + new Vector2(P(t, along, 0).z, -d) / 2.6f;
                s.Quad(Roof, Vector3.up, P(t0, 0, 0.1f), P(t0, 1, 0.1f), P(t1, 1, 0.1f), P(t1, 0, 0.1f), U(t0, 0, arc), U(t0, 1, arc), U(t1, 1, arc + step), U(t1, 0, arc + step));
                arc += step;
            }
            s.Face(Paint, Vector3.right * x, shift, 1f, P(1, 0, 0.1f), P(1, 1, 0.1f), P(1, 1, 0f), P(1, 0, 0f));
            s.End(h.roof);
            s.Begin();
            for (int i = 0; i < N; i++) s.Face(Wood, Vector3.down, shift, 1f, P(i / (float)N, 0, 0f), P(i / (float)N, 1, 0f), P((i + 1f) / N, 1, 0f), P((i + 1f) / N, 0, 0f));
            s.End(C(170, 100, 58), 0f);
            Bar(s, Wood, Timber, new[] { P(1, 0.01f, -0.06f), P(1, 0.99f, -0.06f) }, new[] { Vector3.up, Vector3.up }, Vector3.right, -0.07f, 0.07f, 0.08f);

            foreach (int end in new[] { 0, 1 })
            {
                var path = new List<Vector3>();
                var up = new List<Vector3>();
                for (int i = 0; i <= N; i++)
                {
                    float t = i == N ? 1.03f : i / (float)N;
                    path.Add(P(t, end, 0f) + new Vector3(0, 0, end == 0 ? -0.03f : 0.03f));
                    Vector2 d = Slope(Mathf.Min(1f, t + 0.02f)) - Slope(Mathf.Clamp(t - 0.02f, 0f, 0.96f));
                    up.Add(i == 0 ? Vector3.up : new Vector3(-d.y * x, d.x, 0f).normalized);
                }
                Bar(s, Wood, Timber, path, up, Vector3.forward, -0.16f, 0.13f, 0.13f);
            }
        }
        Bar(s, Paint, h.roof, new[] { new Vector3(0, ridge + 0.1f, -End(0) + 0.05f), new Vector3(0, ridge + 0.03f, L / 2f), new Vector3(0, ridge + 0.1f, L + End(0) - 0.05f) }, new[] { Vector3.up, Vector3.up, Vector3.up }, Vector3.right, -0.05f, 0.09f, 0.26f);

        if (h.chimney)
        {
            Wall plain = (a, u, o) => new Vector3(a, u, o);
            float x = Mathf.Max(0.52f, W * 0.3f), z = L * h.chimneyAt, top = ridge + 0.40f;
            Box(s, Plaster, C(236, 228, 226), plain, x, top - 0.9f, z, 0.62f, 1.8f, 0.62f);
            Box(s, Plaster, C(244, 238, 234), plain, x, top, z, 0.80f, 0.20f, 0.80f);
            Tube(s, Paint, C(176, 92, 62), new Vector3(x, top + 0.1f, z), new Vector3(x, top + 0.42f, z), 0.17f, 0.15f, 10);
        }

        if (h.porch) Porch(s, h, left, eaveX, eaveY, foot);
        h.extra?.Invoke(s, left, right);
        position.y = Ground(position.x, position.z);
        GameObject made = s.Build(name, position, yaw, true);
        made.transform.localScale = Vector3.one * scale;
        return made;
    }

    // A lower roof on two posts over the door, on the left side of the house.
    static void Porch(Shape s, HouseSpec h, Wall left, float eaveX, float eaveY, float foot)
    {
        Wall plain = (a, u, o) => new Vector3(a, u, o);
        float z0 = 0.75f, z1 = h.length + 0.4f, reach = 1.0f;
        Vector3 P(float t, float z, float lift) => new Vector3(-eaveX - reach * t + 0.12f, eaveY + 0.06f - 0.34f * (1f - Mathf.Pow(Mathf.Max(0f, 1f - t), 1.5f)) + lift, z);
        const int N = 5;
        s.Begin();
        for (int i = 0; i < N; i++)
        {
            float a = i / (float)N, b = (i + 1f) / N;
            s.Quad(Roof, Vector3.up, P(a, z0, 0.1f), P(a, z1, 0.1f), P(b, z1, 0.1f), P(b, z0, 0.1f), new Vector2(z0, -a) / 2.6f, new Vector2(z1, -a) / 2.6f, new Vector2(z1, -b) / 2.6f, new Vector2(z0, -b) / 2.6f);
        }
        s.Face(Paint, Vector3.left, Vector2.zero, 1f, P(1, z0, 0.1f), P(1, z1, 0.1f), P(1, z1, 0), P(1, z0, 0));
        s.End(h.roof);
        s.Begin();
        s.Face(Wood, Vector3.down, Vector2.zero, 1f, P(0, z0, 0), P(0, z1, 0), P(1, z1, -0.02f), P(1, z0, -0.02f));
        s.End(C(170, 100, 58), 0f);
        foreach (float z in new[] { z0, z1 })
            Bar(s, Wood, Timber, Enumerable.Range(0, N + 1).Select(i => P(i / (float)N * 1.04f, z, 0.02f)).ToList(), Enumerable.Repeat(Vector3.up, N + 1).ToList(), Vector3.forward, -0.13f, 0.12f, 0.13f);
        Bar(s, Wood, Timber, new[] { P(1, z0, -0.1f), P(1, z1, -0.1f) }, new[] { Vector3.up, Vector3.up }, Vector3.right, -0.08f, 0.09f, 0.10f);

        float postX = -eaveX - reach + 0.32f;
        foreach (float z in new[] { z0 + 0.25f, 3.35f })
        {
            Box(s, Paint, StoneGrey, plain, postX, 0.12f, z, 0.44f, 0.52f, 0.44f);
            Box(s, Wood, Timber, plain, postX, 1.12f, z, 0.24f, 1.6f, 0.24f);
            Vector3 a = new Vector3(postX, 1.55f, z + 0.1f), b = new Vector3(postX, 1.86f, z + 0.42f);
            Bar(s, Wood, Timber, new[] { a, b }, new[] { Vector3.up, Vector3.up }, Vector3.right, -0.05f, 0.06f, 0.09f, 0.8f);
        }
        // Stone floor and steps.
        Box(s, Paint, StoneGrey, plain, -h.half - 0.5f, 0.15f, 2.2f, 1.1f, 0.5f, 2.2f);
        Box(s, Paint, StoneGrey, plain, -h.half - 0.62f, 0.05f, 2.2f, 1.32f, 0.34f, 2.62f);
        Door(s, left, 1.75f, 0.40f, h.door);
        Window(s, left, 4.35f, 1.45f, 0.62f, 0.86f, null);
    }

    // ---------------------------------------------------------------- nature

    static GameObject Tree(string name, int seed)
    {
        dice = new Random(seed);
        var s = new Shape();
        Color bark = C(134, 88, 72);
        Tube(s, Wood, bark, new Vector3(0, -0.4f, 0), new Vector3(0.05f, 1.5f, 0), 0.34f, 0.21f, 9);
        for (int i = 0; i < 4; i++)
        {
            float t = i * Mathf.PI / 2f + R(-0.3f, 0.3f);
            Tube(s, Wood, bark, new Vector3(0.05f, 1.15f + i * 0.09f, 0), new Vector3(Mathf.Cos(t) * 1.25f, 2.5f, Mathf.Sin(t) * 1.25f), 0.15f, 0.07f, 6);
        }
        const float bottom = 1.7f, top = 4.9f;
        for (int i = 0; i < 6; i++)
        {
            float t = i * Mathf.PI / 3f + R(-0.25f, 0.25f);
            Blob(s, Leaves, new Vector3(Mathf.Cos(t) * 1.15f, 2.80f + R(-0.1f, 0.25f), Mathf.Sin(t) * 1.15f), new Vector3(1.0f, 0.86f, 1.0f) * R(0.88f, 1.08f), bottom, top);
        }
        for (int i = 0; i < 4; i++)
        {
            float t = i * Mathf.PI / 2f + R(-0.4f, 0.4f);
            Blob(s, Leaves, new Vector3(Mathf.Cos(t) * 0.8f, 3.55f + R(-0.1f, 0.2f), Mathf.Sin(t) * 0.68f), new Vector3(1.05f, 0.85f, 1.05f) * R(0.9f, 1.1f), bottom, top);
        }
        Blob(s, Leaves, new Vector3(R(-0.2f, 0.2f), 4.05f, 0), new Vector3(1.15f, 0.9f, 1.15f), bottom, top);
        return s.Build(name, Vector3.zero);
    }

    // The tree outside the picture that throws leafy shadows on the big house.
    static void ShadowTree(Vector3 foot, float size, int seed)
    {
        dice = new Random(seed);
        var s = new Shape();
        Color bark = C(134, 88, 72);
        Tube(s, Wood, bark, new Vector3(0, -0.4f, 0), new Vector3(0.1f, size * 0.6f, 0), size * 0.055f, size * 0.04f, 10);
        var tips = new List<Vector3>();
        for (int i = 0; i < 17; i++)
        {
            float t = i * 2.4f, r = Mathf.Sqrt((i + 0.6f) / 17f) * size * 0.46f;
            var tip = new Vector3(Mathf.Cos(t) * r, size * (0.98f - 0.30f * r * r / (size * size * 0.21f)) + R(-0.4f, 0.4f), Mathf.Sin(t) * r);
            tips.Add(tip);
            Tube(s, Wood, bark, new Vector3(0.1f, size * R(0.42f, 0.6f), 0), tip, 0.13f, 0.05f, 6);
            Blob(s, Leaves, tip, new Vector3(0.62f, 0.40f, 0.62f) * R(0.7f, 1.2f), size * 0.55f, size * 1.1f, 0.3f);
        }
        // Loose leaves around every clump cut the shadow into leafy shapes.
        foreach (Vector3 tip in tips)
            for (int i = 0; i < 46; i++)
            {
                Vector3 d = new Vector3(R(-1, 1), R(-0.6f, 0.6f), R(-1, 1)).normalized, at = tip + Vector3.Scale(d, new Vector3(1.0f, 0.62f, 1.0f)) * R(0.6f, 1.25f);
                Vector3 along = (d + new Vector3(R(-1, 1), R(-0.7f, 0.2f), R(-1, 1)) * 0.6f).normalized, wide = Vector3.Cross(along, new Vector3(R(-1, 1), 2f, R(-1, 1))).normalized;
                float l = R(0.22f, 0.36f), wd = l * 0.24f;
                foreach (int side in new[] { -1, 1 })
                {
                    s.Begin();
                    s.Face(Leaves, Vector3.up * side, Vector2.up * 0.5f, 0f, at, at + along * l * 0.5f + wide * wd, at + along * l, at + along * l * 0.5f - wide * wd);
                    s.End(Color.white, 0f);
                }
            }
        s.Build("Shade Tree", foot);
    }

    static void Bushes(string name, Vector3 at, float width, float height, int count, int seed)
    {
        dice = new Random(seed);
        var s = new Shape();
        for (int i = 0; i < count; i++)
        {
            float t = count == 1 ? 0f : i / (count - 1f) * 2f - 1f, r = height * R(0.5f, 0.75f) * (1f - 0.35f * t * t);
            Blob(s, Far, new Vector3(t * width / 2f, r * 0.55f + R(0f, height * 0.25f), R(-1f, 1f) * height * 0.3f), new Vector3(r * 1.25f, r, r), 0f, height * 1.25f);
        }
        s.Build(name, at);
    }

    // A tall rock pillar: flat upright faces, stepping inwards at green ledges.
    static void Pillar(string name, Vector3 foot, float height, float bottomRadius, float topRadius, int ledges, int seed)
    {
        dice = new Random(seed);
        var s = new Shape();
        const int Sides = 26;
        float[] angle = new float[Sides + 1];
        for (int i = 0; i <= Sides; i++) angle[i] = (i + (i == 0 || i == Sides ? 0f : R(-0.32f, 0.32f))) * Mathf.PI * 2f / Sides;
        float[] groove = Enumerable.Range(0, Sides).Select(i => (i % 2 == 0 ? 1 : -1) * R(0.01f, 0.13f)).ToArray();
        var levels = new List<float> { 0f };
        for (int i = 1; i < ledges; i++) levels.Add((i + R(-0.22f, 0.22f)) / ledges);
        levels.Add(1f);
        // Every face breaks at its own height, so the pillar never looks like stacked drums.
        float[,] uneven = new float[levels.Count, Sides];
        for (int k = 1; k < levels.Count; k++) for (int i = 0; i < Sides; i++) uneven[k, i] = R(-1f, 1f) * (k == levels.Count - 1 ? 0.008f : 0.045f);
                for (int k = 0; k < levels.Count - 1; k++)
        {
            float a = levels[k], b = levels[k + 1];
            float[] own = groove.Select(g => g * R(0.7f, 1.4f) + R(-0.05f, 0.05f)).ToArray();
            Vector3[] Ring(int level, float shrink)
            {
                                var ring = new Vector3[Sides + 1];
                for (int i = 0; i <= Sides; i++) { float t = levels[level] + uneven[level, i % Sides], q = Mathf.Lerp(bottomRadius, topRadius, Mathf.Pow(t, 0.75f)) * shrink * (1f + own[i % Sides]); ring[i] = new Vector3(Mathf.Cos(angle[i]) * q * 1.12f, t * height, Mathf.Sin(angle[i]) * q); }
                return ring;
            }
            Vector3[] low = Ring(k, 1f), high = Ring(k + 1, 0.99f);
            s.Begin();
            for (int i = 0; i < Sides; i++)
            {
                Vector3 o = (low[i] + low[i + 1]) / 2f; o.y = 0f;
                float u0 = angle[i] * bottomRadius / 48f, u1 = angle[i + 1] * bottomRadius / 48f;
                float shift = i * 0.37f;
                s.Quad(Cliff, o, low[i], low[i + 1], high[i + 1], high[i], new Vector2(u0 + shift, low[i].y / 60f), new Vector2(u1 + shift, low[i].y / 60f), new Vector2(u1 + shift, high[i].y / 60f), new Vector2(u0 + shift, high[i].y / 60f));
                s.Face(Cliff, Vector3.up, Vector2.zero, 0.03f, high[i], high[i + 1], new Vector3(0, Mathf.Min(high[i].y, high[i + 1].y), 0));
            }
            s.End(C(246, 222, 204), 1f);
            // Green hanging over the ledge, in a few long tufts.
            int tufts = k == levels.Count - 2 ? 9 : 5;
            for (int j = 0; j < tufts; j++)
            {
                bool cap = k == levels.Count - 2;
                if (!cap && R(0, 1) < 0.05f) continue;
                float t = (j + R(-0.3f, 0.3f)) * Mathf.PI * 2f / tufts, r = high[Mathf.Clamp((int)(Mathf.Repeat(t, 6.283f) / 6.283f * Sides), 0, Sides - 1)].magnitude;
                r = new Vector2(high[0].x / 1.12f, 0).magnitude;
                float drop = cap ? 0f : R(0f, 0.55f) * (b - a), y = (b - drop) * height, size = bottomRadius * R(0.12f, 0.21f), tilt = cap ? 0f : R(-0.45f, 0.45f);
                r *= Mathf.Lerp(1f, Mathf.Pow(bottomRadius / topRadius, 0.6f), drop);
                for (int m = -2; m <= 2; m++)
                {
                    float q = t + m * size * 1.05f / r, fall = 1f - Mathf.Abs(m) * 0.2f;
                    var at = new Vector3(Mathf.Cos(q) * r * 1.12f, y - Mathf.Abs(m) * size * 0.28f + m * tilt * size + R(-0.1f, 0.1f) * size, Mathf.Sin(q) * r);
                    Blob(s, Bush, at, new Vector3(size, size * 0.62f, size) * fall, y - size * 0.8f, y + size, 0.26f);
                }
            }
            if (k == levels.Count - 2) Blob(s, Bush, new Vector3(0, height, 0), new Vector3(topRadius * 1.1f, topRadius * 0.34f, topRadius), height - topRadius * 0.3f, height + topRadius * 0.4f, 0.22f);
        }
        s.Build(name, foot);
    }

    // ---------------------------------------------------------------- ground

    static float Smooth(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }

    static float Ground(float x, float z)
    {
        float crest = 6.2f + 15.5f * Mathf.Pow(Mathf.Clamp01(-x / 66f), 1.2f) + 1.2f * Mathf.Clamp01(x / 40f);
        float rise = crest * Mathf.Pow(Mathf.Clamp01((z - 35f) / 47f), 1.05f) - Smooth((z - 10f) / 22f);
        return rise + (Mathf.PerlinNoise(x * 0.05f + 40f, z * 0.05f + 40f) - 0.5f) * 1.6f * Smooth((z - 36f) / 20f);
    }

    static Vector3 OnGround(float x, float z) => new Vector3(x, Ground(x, z), z);

    // The place on the ground that a pixel of the reference picture shows.
    static Vector3 Under(float px, float py)
    {
        for (float z = 4f; z < 120f; z += 0.1f)
        {
            float x = (px - 836f) / Focal * z, y = Eye - (py - 480f) / Focal * z;
            if (y <= Ground(x, z)) return OnGround(x, z);
        }
        return OnGround((px - 836f) / Focal * 78f, 78f);
    }

    static Texture2D PathMap()
    {
        const int N = 768;
        // Traced from the picture, as islands of grass and strips of path.
        Vector2[] Trace(params float[] p) => Enumerable.Range(0, p.Length / 2).Select(i => { Vector3 w = Under(p[i * 2], p[i * 2 + 1]); return new Vector2(w.x, w.z); }).ToArray();
        var paths = new List<Vector2[]>
        {
            Trace(0, 738, 200, 732, 390, 715, 560, 682, 680, 650, 752, 622, 700, 604, 610, 596, 625, 586, 760, 590, 1075, 597, 1200, 600, 1200, 610, 1075, 608, 880, 626, 760, 664, 636, 712, 660, 735, 560, 752, 480, 776, 330, 836, 230, 882, 100, 941, 0, 941),
            Trace(620, 712, 700, 727, 800, 738, 950, 747, 1085, 742, 1100, 700, 1290, 745, 1290, 815, 1672, 818, 1672, 890, 1500, 868, 1350, 832, 1130, 818, 1000, 790, 850, 765, 700, 752, 560, 770),
        };
        paths.Add(new[] { new Vector2(-4.2f, 5.6f), new Vector2(-3.1f, 5f), new Vector2(-1.5f, -6f), new Vector2(3f, -29f), new Vector2(-1f, -29f), new Vector2(-6f, -6f), new Vector2(-9f, 4f) });
        paths.Add(new[] { new Vector2(6.8f, 6.9f), new Vector2(6.8f, 5.5f), new Vector2(16f, 3f), new Vector2(34f, 4f), new Vector2(34f, 6.4f), new Vector2(16f, 6.2f) });
        var grass = new List<Vector2[]> { Trace(0, 762, 120, 766, 205, 778, 60, 812, 0, 838) };

        static float Distance(Vector2[] shape, Vector2 p) // Negative inside.
        {
            float best = 1e9f; bool inside = false;
            for (int i = 0, j = shape.Length - 1; i < shape.Length; j = i++)
            {
                Vector2 a = shape[i], b = shape[j], e = b - a, w = p - a;
                best = Mathf.Min(best, (w - e * Mathf.Clamp01(Vector2.Dot(w, e) / Mathf.Max(1e-6f, e.sqrMagnitude))).sqrMagnitude);
                if (a.y > p.y != b.y > p.y && p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y) + a.x) inside = !inside;
            }
            return Mathf.Sqrt(best) * (inside ? -1f : 1f);
        }
        var pixels = new Color[N * N];
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                var p = new Vector2(AreaX + (x + 0.5f) / N * Area, AreaZ + (y + 0.5f) / N * Area);
                if (p.y > 52f || Mathf.Abs(p.x) > 45f) { pixels[y * N + x] = Color.black; continue; }
                float d = Mathf.Max(paths.Min(q => Distance(q, p)), -grass.Min(q => Distance(q, p)));
                pixels[y * N + x] = new Color(Mathf.Clamp01(0.5f - d / 1.6f), 0, 0, 1);
            }
        return Save("PathMap", N, TextureFormat.RHalf, pixels);
    }

    static Texture2D HeightMap()
    {
        const int N = 512;
        var pixels = new Color[N * N];
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++) pixels[y * N + x] = new Color(Ground(AreaX + (x + 0.5f) / N * Area, AreaZ + (y + 0.5f) / N * Area), 0, 0, 1);
        return Save("HeightMap", N, TextureFormat.RHalf, pixels);
    }

    static Texture2D Save(string name, int size, TextureFormat format, Color[] pixels)
    {
        var map = new Texture2D(size, size, format, false, true) { name = name, wrapMode = TextureWrapMode.Clamp };
        map.SetPixels(pixels);
        map.Apply();
        AssetDatabase.CreateAsset(map, Folder + "Meshes/" + name + ".asset");
        return map;
    }

    static void BuildGround()
    {
        const int N = 200;
        var points = new Vector3[(N + 1) * (N + 1)];
        for (int z = 0; z <= N; z++) for (int x = 0; x <= N; x++) points[z * (N + 1) + x] = OnGround(AreaX + Area * x / N, AreaZ + Area * z / N);
        var triangles = new List<int>();
        for (int z = 0; z < N; z++) for (int x = 0; x < N; x++) { int a = z * (N + 1) + x; triangles.AddRange(new[] { a, a + N + 1, a + 1, a + 1, a + N + 1, a + N + 2 }); }
        var mesh = new Mesh { name = "Ground", indexFormat = IndexFormat.UInt32, vertices = points, uv = new Vector2[points.Length], uv2 = new Vector2[points.Length] };
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        GameObject ground = Place("Ground", mesh, new[] { materials["Ground"] }, Vector3.zero, 0f, true);
        ground.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

        // One 4 x 4 m patch of blades, used everywhere. The shader puts it on the ground and keeps paths clear.
        const float Patch = 4f;
        dice = new Random(7);
        var p = new List<Vector3>(); var uv = new List<Vector2>(); var root = new List<Vector2>(); var t = new List<int>();
        for (int i = 0; i < 1100; i++)
        {
            float cx = R(0, Patch), cz = R(0, Patch), pick = R(0, 1);
            int blades = dice.Next(3, 6);
            for (int b = 0; b < blades; b++)
            {
                float lean = (b - (blades - 1) / 2f) * R(0.03f, 0.075f), h = R(0.10f, 0.19f), w = R(0.014f, 0.024f), dx = (b - (blades - 1) / 2f) * 0.022f, turn = R(-0.6f, 0.6f);
                foreach (var (ox, y, up) in new[] { (dx - w, -0.02f, 0f), (dx + w, -0.02f, 0f), (dx + lean, h, 1f) })
                {
                    var r = new Vector2(ox * Mathf.Cos(turn), ox * Mathf.Sin(turn));
                    t.Add(p.Count); p.Add(new Vector3(cx + r.x, y, cz + r.y)); root.Add(r); uv.Add(new Vector2(up, pick));
                }
            }
        }
        var patch = new Mesh { name = "Grass Patch", indexFormat = IndexFormat.UInt32 };
        patch.SetVertices(p); patch.SetUVs(0, uv); patch.SetUVs(1, root); patch.SetTriangles(t, 0);
        patch.bounds = new Bounds(new Vector3(2f, 6f, 2f), new Vector3(5f, 16f, 5f));
        var parent = new GameObject("Grass").transform;
        parent.SetParent(world, false);
        for (float z = -10f; z < 42f; z += Patch)
            for (float x = -32f; x < 32f; x += Patch)
            {
                if (Mathf.Abs(x + 2f) > z * 0.95f + 14f) continue;
                GameObject one = Place("Grass Patch", patch, new[] { materials["Grass"] }, new Vector3(x, 0, z), 0f, false);
                one.transform.SetParent(parent, true);
                one.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
    }

    // Big outlined grass at the bottom of the picture, and small flowers.
    static void Plants()
    {
        dice = new Random(12);
        var s = new Shape();
        void Tuft(Vector3 at, float size, int count, Color a, Color b)
        {
            for (int i = 0; i < count; i++)
            {
                float t = (i + 0.5f) / count * 2f - 1f + R(-0.15f, 0.15f), h = size * R(0.6f, 1.1f) * (1.1f - 0.45f * t * t), w = size * R(0.05f, 0.075f), z = R(-0.12f, 0.12f) * size;
                Color color = Color.Lerp(a, b, R(0, 1));
                s.Begin();
                Vector3 P(float k, float side) => at + new Vector3(t * size * (0.18f + 0.75f * k * k) + side * w * (1f - k * k), h * (k - 0.22f * k * k * Mathf.Abs(t)), z);
                for (int k = 0; k < 4; k++) s.Face(Paint, new Vector3(0, 0.75f, -0.5f), Vector2.zero, 1f, P(k / 4f, -1), P((k + 1) / 4f, -1), P((k + 1) / 4f, 1), P(k / 4f, 1));
                s.End(color, 0f);
            }
        }
        Color dark = C(52, 128, 62), light = C(120, 184, 66), bright = C(196, 224, 88);
        foreach (var (px, py, size) in new[] { (350f, 960f, 0.40f), (420f, 975f, 0.50f), (560f, 985f, 0.62f), (250f, 965f, 0.30f), (700f, 975f, 0.40f), (980f, 990f, 0.42f), (1060f, 975f, 0.30f), (1250f, 985f, 0.35f) })
        {
            float z = Eye * Focal / (py - 480f);
            Tuft(OnGround((px - 836f) / Focal * z, z), size, 13, dark, light);
        }
        foreach (var (px, py, size) in new[] { (540f, 925f, 0.38f), (760f, 890f, 0.20f), (960f, 925f, 0.28f), (380f, 700f, 0.22f), (420f, 690f, 0.2f), (1130f, 880f, 0.2f), (300f, 885f, 0.22f) }) Tuft(Under(px, py), size, 9, light, bright);

        void Flowers(float px, float py, float spread, int count, float size, Color petal)
        {
            Vector3 middle = Under(px, py);
            for (int i = 0; i < count; i++)
            {
                Vector3 at = OnGround(middle.x + R(-1f, 1f) * spread, middle.z + R(-1f, 1f) * spread * 0.7f) + Vector3.up * R(0.16f, 0.26f);
                Vector3 face = new Vector3(R(-0.3f, 0.3f), 0.8f, -0.75f).normalized, x = Vector3.Cross(face, Vector3.up).normalized, y = Vector3.Cross(x, face);
                Tube(s, Paint, light, at, at - Vector3.up * 0.26f, 0.008f, 0.008f, 4, 0f);
                for (int k = 0; k < 5; k++)
                {
                    float a = k * Mathf.PI * 0.4f;
                    Vector3 d = x * Mathf.Cos(a) + y * Mathf.Sin(a), e = x * -Mathf.Sin(a) + y * Mathf.Cos(a);
                    s.Begin();
                    s.Face(Paint, face, Vector2.zero, 1f, at, at + (d * 0.55f + e * 0.36f) * size, at + d * size, at + (d * 0.55f - e * 0.36f) * size);
                    s.End(petal, 0f);
                }
                Box(s, Paint, C(252, 200, 60), (p, u, o) => at + x * p + y * u + face * o, 0, 0, 0.01f, size * 0.42f, size * 0.42f, 0.015f, 0f);
            }
        }
        Color white = C(255, 252, 244), pink = C(250, 196, 190);
        Flowers(872, 838, 0.36f, 9, 0.066f, white);
        Flowers(280, 688, 0.55f, 16, 0.066f, white);
        Flowers(855, 695, 0.60f, 18, 0.062f, pink);
        Flowers(672, 797, 0.35f, 8, 0.051f, white);
        Flowers(440, 655, 0.7f, 14, 0.058f, white);
        GameObject plants = s.Build("Plants", Vector3.zero);
        plants.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
    }

    // ---------------------------------------------------------------- scene

    static Material Make(string name, string shader, Action<Material> set)
    {
        string path = Folder + "Materials/" + name + ".mat";
        var made = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (made == null) { made = new Material(Shader.Find(shader)); AssetDatabase.CreateAsset(made, path); }
        made.shader = Shader.Find(shader);
        set(made);
        EditorUtility.SetDirty(made);
        return materials[name] = made;
    }

    static Texture2D Texture(string name)
    {
        string path = Folder + "Textures/" + name + ".png";
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        if (importer.anisoLevel != 8) { importer.anisoLevel = 8; importer.alphaIsTransparency = name == "Clouds"; importer.textureCompression = TextureImporterCompression.CompressedHQ; importer.SaveAndReimport(); }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static void Materials()
    {
        materials = new Dictionary<string, Material>();
        void Solid(string name, string texture, Color shade, float edge = 0.12f, float width = 2.6f) => Make(name, "Picture/Solid", m => { m.SetTexture("_BaseMap", texture == null ? null : Texture(texture)); m.SetColor("_Shade", shade); m.SetFloat("_Edge", edge); m.SetFloat("_Width", width); });
        Solid("Plaster", null, new Color(0.70f, 0.73f, 0.92f));
        Solid("Wood", "Wood", new Color(0.44f, 0.42f, 0.58f));
        Solid("Stone", "Stone", new Color(0.53f, 0.62f, 0.90f));
        Solid("Roof", "Roof", new Color(0.32f, 0.56f, 0.78f), 0.05f);
        Solid("Paint", null, new Color(0.48f, 0.60f, 0.82f));
        Solid("Cliff", "Cliff", new Color(0.62f, 0.72f, 0.95f), 0.44f, 2.4f);
        Make("Leaves", "Picture/Leaves", m => m.SetFloat("_Scallop", 3.2f));
        Make("Bush", "Picture/Leaves", m => { m.SetFloat("_Scallop", 0.55f); m.SetColor("_Light", C(150, 214, 92)); m.SetColor("_Middle", C(92, 188, 98)); m.SetColor("_Dark", C(34, 122, 104)); });
        Make("Far", "Picture/Leaves", m => { m.SetFloat("_Scallop", 0.55f); m.SetColor("_Light", C(98, 190, 122)); m.SetColor("_Middle", C(56, 158, 122)); m.SetColor("_Dark", C(28, 116, 122)); });
        Make("Clouds", "Picture/Cloud", m => m.SetTexture("_BaseMap", Texture("Clouds")));
        Texture2D path = PathMap(), height = HeightMap();
        foreach (string name in new[] { "Ground", "Grass" })
            Make(name, "Picture/Ground", m => { m.SetTexture("_PathMap", path); m.SetTexture("_HeightMap", height); m.SetVector("_Area", new Vector4(AreaX, AreaZ, Area)); m.SetFloat("_Blades", name == "Grass" ? 1f : 0f); });
        Make("Sky", "Valley/Sky", m => { m.SetColor("_Zenith", C(14, 92, 205)); m.SetColor("_Middle", C(28, 126, 232)); m.SetColor("_Horizon", C(126, 208, 250)); m.SetTexture("_Clouds", Texture2D.blackTexture); });
    }

    static void Clouds()
    {
        // Cell of the texture, middle in the picture, width, in pixels.
        foreach (var (cell, px, py, width) in new[] { (0, 290f, 2f, 330f), (1, 100f, 78f, 290f), (3, 1475f, 42f, 270f), (1, 830f, 232f, 230f), (2, 760f, 98f, 200f), (2, 310f, 190f, 200f), (0, 800f, 345f, 130f), (3, 1700f, 150f, 260f), (2, 640f, 250f, 140f), (0, -260f, 160f, 420f), (3, 2150f, 90f, 460f) })
        {
            const float z = 420f;
            float w = width * 1.15f / Focal * z, x = (px - 836f) / Focal * z, y = Eye - (py - 480f) / Focal * z;
            float u = cell % 2 * 0.5f, v = cell < 2 ? 0.5f : 0f;
            var mesh = new Mesh
            {
                name = "Cloud",
                vertices = new[] { new Vector3(-w / 2, -w / 4, 0), new Vector3(w / 2, -w / 4, 0), new Vector3(w / 2, w / 4, 0), new Vector3(-w / 2, w / 4, 0) },
                uv = new[] { new Vector2(u, v), new Vector2(u + 0.5f, v), new Vector2(u + 0.5f, v + 0.5f), new Vector2(u, v + 0.5f) },
                triangles = new[] { 0, 2, 1, 0, 3, 2 }
            };
            mesh.RecalculateBounds();
            GameObject cloud = Place("Cloud", mesh, new[] { materials["Clouds"] }, new Vector3(x, y + w * 0.09f, z), 0f, false);
            cloud.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }
    }

    public static string Build()
    {
        if (EditorSceneManager.GetActiveScene().isDirty) return "The open scene has unsaved changes. Save it first.";
        foreach (string f in new[] { "Meshes", "Materials" })
        {
            if (f == "Meshes") AssetDatabase.DeleteAsset(Folder + f);
            if (!AssetDatabase.IsValidFolder(Folder + f)) AssetDatabase.CreateFolder(Folder.TrimEnd('/'), f);
        }
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        AssetDatabase.StartAssetEditing();
        AssetDatabase.StopAssetEditing();
        Materials();
        world = new GameObject("Picture").transform;
        BuildGround();
        Plants();

        House("Big House", new HouseSpec { porch = true, chimneyAt = 0.72f, half = 1.95f, length = 5.8f, rise = 2.95f, frontWindow = false, extra = (s, l, r) => Window(s, (a, u, o) => new Vector3(a, u, -o), 0.05f, 1.44f, 0.80f, 0.92f, Blue) }, new Vector3(5.24f, 0, 7.2f), 0f);
        House("Brown House", new HouseSpec { half = 1.72f, length = 4.2f, wall = 2.3f, rise = 2.3f, roof = Brown, shutters = Yellow, chimneyAt = 0.45f, extra = (s, l, r) => { Window(s, r, 1.2f, 1.4f, 0.55f, 0.8f, null, true); Window(s, r, 2.9f, 1.4f, 0.55f, 0.8f, null, true); } }, new Vector3(-10.9f, 0, 18.4f), -12f, 0.95f);
        Action<Shape, Wall, Wall> cottage(Color shutters, Color door, float length, bool flowers) => (s, l, r) =>
        {
            Window(s, l, length * 0.17f, 1.36f, 0.44f, 0.58f, shutters, flowers);
            Window(s, l, length * 0.83f, 1.36f, 0.44f, 0.58f, shutters, flowers);
            Door(s, l, length * 0.5f, 0.35f, door, 0.82f);
            Box(s, Paint, StoneGrey, (a, u, o) => new Vector3(a, u, o), -s_half - 0.35f, 0.1f, length * 0.5f, 0.7f, 0.42f, 1.5f);
            Box(s, Paint, StoneGrey, (a, u, o) => new Vector3(a, u, o), -s_half - 0.6f, 0.02f, length * 0.5f, 1.0f, 0.26f, 1.7f);
        };
        s_half = 1.6f;
        House("Red House", new HouseSpec { half = 1.6f, length = 3.9f, wall = 2.45f, rise = 2.3f, roof = Red, shutters = Orange, frontWindow = false, roundWindow = false, chimneyAt = 0.45f, extra = cottage(Orange, C(176, 98, 52), 3.9f, true) }, new Vector3(-5.5f, 0, 26.4f), -84f, 0.86f);
        House("Red Wing", new HouseSpec { half = 1.2f, length = 2.6f, wall = 2.25f, rise = 1.55f, roof = Red, shutters = Orange, frontWindow = false, roundWindow = false, chimney = false, extra = (s, l, r) => Window(s, l, 1.3f, 1.3f, 0.6f, 0.7f, Orange, true) }, new Vector3(-8.7f, 0, 26.2f), -84f, 0.86f);
        House("Green House", new HouseSpec { half = 1.6f, length = 3.6f, wall = 2.35f, rise = 1.75f, shutters = Blue, frontWindow = false, roundWindow = false, chimneyAt = 0.45f, extra = cottage(Blue, C(40, 110, 220), 3.6f, false) }, new Vector3(-1f, 0, 35f), -88f, 1.05f);
        House("Far House", new HouseSpec { half = 1.6f, length = 2.8f, wall = 2.35f, rise = 1.75f, shutters = Red, frontWindow = false, roundWindow = false, chimneyAt = 0.4f, extra = cottage(Red, C(226, 52, 48), 2.8f, false) }, new Vector3(6f, 0, 35f), -94f, 1.05f);
        House("Far Wing", new HouseSpec { half = 1.3f, length = 1.6f, wall = 2.1f, rise = 1.3f, shutters = Red, frontWindow = false, roundWindow = false, chimney = false, extra = (s, l, r) => Window(s, l, 0.8f, 1.25f, 0.5f, 0.65f, Red) }, new Vector3(2.9f, 0, 34.9f), -94f, 1.05f);
        House("Left House", new HouseSpec { half = 2.2f, length = 5f, wall = 2.35f, rise = 2.9f, shutters = Yellow, chimney = false }, new Vector3(-9.75f, 0, 8.9f), -40f);

        // Trees, where the picture has them: pixel of the foot, and height in pixels.
        GameObject[] trees = Enumerable.Range(0, 4).Select(i => Tree("Tree " + i, 30 + i)).ToArray();
        int count = 0;
        void Plant(float px, float py, float high)
        {
            Vector3 at = Under(px, py);
            GameObject tree = UnityEngine.Object.Instantiate(trees[count % 4], at, Quaternion.Euler(0, count * 77f, 0), world);
            tree.name = "Tree";
            tree.transform.localScale = Vector3.one * (high * at.z / Focal / 4.95f);
            count++;
        }
        foreach (var (px, py, high) in new[] { (12f, 278f, 118f), (118f, 350f, 128f), (42f, 408f, 122f), (152f, 380f, 46f), (248f, 398f, 112f), (342f, 430f, 112f), (453f, 438f, 78f), (583f, 428f, 60f), (653f, 442f, 47f), (868f, 462f, 52f), (960f, 446f, 62f), (1100f, 440f, 68f), (-90f, 420f, 150f), (-160f, 330f, 130f) }) Plant(px, py, high);
        foreach (var (x, z, high) in new[] { (15f, 24f, 5.6f), (19f, 14f, 6f), (-17f, 6f, 6f), (-13f, -8f, 6f), (22f, -4f, 6.5f), (28f, 30f, 7f) })
        {
            GameObject tree = UnityEngine.Object.Instantiate(trees[count % 4], OnGround(x, z), Quaternion.Euler(0, count++ * 77f, 0), world);
            tree.name = "Tree"; tree.transform.localScale = Vector3.one * high / 4.95f;
        }
        foreach (GameObject tree in trees) UnityEngine.Object.DestroyImmediate(tree);

        ShadowTree(new Vector3(11.9f, 0, 1.2f), 8.4f, 5);
        ShadowTree(new Vector3(7.6f, 0, -0.6f), 6.4f, 9);

        dice = new Random(3);
        for (int i = 0; i < 22; i++)
        {
            float px = -120f + i * 92f;
            Vector3 at = OnGround((px - 836f) / Focal * 88f, 88f);
            Bushes("Bushes", at + Vector3.down * 1.5f, 10f, R0(i, 3.2f, 5.6f), 6, 200 + i);
        }

        // Pixel of the middle at its foot, distance, top in pixels, half widths in pixels.
        foreach (var (px, z, top, low, high, ledges, seed) in new[] { (176f, 170f, 100f, 104f, 78f, 3, 1), (478f, 128f, -70f, 148f, 88f, 5, 2), (688f, 190f, 78f, 82f, 50f, 5, 3), (962f, 124f, -80f, 146f, 74f, 5, 4), (1138f, 180f, 48f, 84f, 52f, 4, 5), (1292f, 150f, -120f, 92f, 62f, 5, 6), (1650f, 190f, -20f, 120f, 70f, 5, 7), (-150f, 170f, 40f, 110f, 70f, 5, 8) })
            Pillar("Pillar " + seed, new Vector3((px - 836f) / Focal * z, 0, z), Eye + (480f - top) / Focal * z, low / Focal * z / 1.12f, high / Focal * z / 1.12f, ledges, seed + 40);
        Clouds();

        var sun = new GameObject("Sun").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.transform.rotation = Quaternion.LookRotation(new Vector3(-0.50f, -0.72f, 0.58f));
        sun.shadows = LightShadows.Soft;
        sun.shadowStrength = 1f;
        RenderSettings.sun = sun;
        RenderSettings.skybox = materials["Sky"];
        RenderSettings.fog = false;

        // Smooth lines need post-processing, but tone mapping would grey out the flat colours.
        var profile = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(profile, Folder + "Meshes/Flat Colours.asset");
        void Off<T>(Action<T> set) where T : VolumeComponent { T part = profile.Add<T>(true); part.name = typeof(T).Name; set(part); AssetDatabase.AddObjectToAsset(part, profile); }
        Off<Tonemapping>(v => v.mode.value = TonemappingMode.None);
        Off<Bloom>(v => v.intensity.value = 0f);
        Off<Vignette>(v => v.intensity.value = 0f);
        var volume = new GameObject("Flat Colours").AddComponent<Volume>();
        volume.priority = 10f;
        volume.sharedProfile = profile;

        // Walk around with the same controls as in the village.
        var player = new GameObject("Player");
        var body = player.AddComponent<CharacterController>();
        body.height = 2.3f; body.center = Vector3.up * 1.15f; body.radius = 0.3f; body.slopeLimit = 60f;
        player.transform.position = new Vector3(0, 0.05f, 0);
        var eye = new GameObject("Camera") { tag = "MainCamera" }.AddComponent<Camera>();
        eye.transform.SetParent(player.transform, false);
        eye.transform.localPosition = Vector3.up * (Eye - 0.05f);
        eye.fieldOfView = 50f; eye.nearClipPlane = 0.1f; eye.farClipPlane = 1000f;
        eye.gameObject.AddComponent<AudioListener>();
        var data = eye.GetUniversalAdditionalCameraData();
        data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        data.antialiasingQuality = AntialiasingQuality.High;
        data.renderPostProcessing = true;
        var walk = new SerializedObject(player.AddComponent<FirstPersonPlayer>());
        walk.FindProperty("actions").objectReferenceValue = AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/InputSystem_Actions.inputactions");
        walk.FindProperty("view").objectReferenceValue = eye.transform;
        walk.ApplyModifiedPropertiesWithoutUndo();

        AssetDatabase.SaveAssets();
        EditorSceneManager.SaveScene(scene, "Assets/Scenes/Picture Test.unity");
        return "built";
    }

    static float s_half;
    static float R0(int i, float a, float b) => a + (b - a) * Mathf.Abs(Mathf.Sin(i * 12.9f));
}
