using System.Collections.Generic;
using UnityEngine;

/// <summary>Cuts a small convex mesh with a plane and closes the cut with a flat face.</summary>
public static class MeshCutter
{
    struct Vertex
    {
        public Vector3 position, normal;
        public Vector2 uv;

        public static Vertex Between(Vertex a, Vertex b, float t) => new Vertex
        {
            position = Vector3.Lerp(a.position, b.position, t),
            normal = Vector3.Lerp(a.normal, b.normal, t).normalized,
            uv = Vector2.Lerp(a.uv, b.uv, t)
        };
    }

    /// <summary>
    /// Returns the part of the mesh in front of the plane. The last submesh of the result is for cut faces.
    /// "body" is the submesh that is solid and gets the cut face.
    /// </summary>
    public static Mesh Part(Mesh mesh, Plane plane, int body, int faces)
    {
        Vector3[] positions = mesh.vertices, normals = mesh.normals;
        Vector2[] uvs = mesh.uv;
        var vertices = new List<Vertex>();
        var triangles = new List<int>[faces + 1];
        var edge = new List<Vector3>();
        var kept = new List<Vertex>(4);
        for (int part = 0; part <= faces; part++)
        {
            triangles[part] = new List<int>();
            if (part >= mesh.subMeshCount) continue;
            int[] indices = mesh.GetTriangles(part);
            for (int i = 0; i < indices.Length; i += 3)
            {
                kept.Clear();
                for (int k = 0; k < 3; k++)
                {
                    Vertex a = Get(indices[i + k]), b = Get(indices[i + (k + 1) % 3]);
                    float da = plane.GetDistanceToPoint(a.position), db = plane.GetDistanceToPoint(b.position);
                    if (da >= 0f) kept.Add(a);
                    if (da >= 0f == db >= 0f) continue;
                    Vertex cut = Vertex.Between(a, b, da / (da - db));
                    kept.Add(cut);
                    if (part == body) edge.Add(cut.position);
                }
                for (int k = 2; k < kept.Count; k++)
                {
                    triangles[part].Add(Add(kept[0]));
                    triangles[part].Add(Add(kept[k - 1]));
                    triangles[part].Add(Add(kept[k]));
                }
            }
        }
        if (edge.Count > 2) Close();

        var result = new Mesh { name = mesh.name, subMeshCount = faces + 1 };
        result.SetVertices(vertices.ConvertAll(v => v.position));
        result.SetNormals(vertices.ConvertAll(v => v.normal));
        result.SetUVs(0, vertices.ConvertAll(v => v.uv));
        for (int part = 0; part <= faces; part++) result.SetTriangles(triangles[part], part);
        return result;

        Vertex Get(int index) => new Vertex { position = positions[index], normal = normals[index], uv = uvs[index] };

        int Add(Vertex vertex)
        {
            vertices.Add(vertex);
            return vertices.Count - 1;
        }

        // A fan around the middle of the cut. Its texture coordinates run from 0 to 1 across the face.
        void Close()
        {
            Vector3 middle = Vector3.zero;
            foreach (Vector3 point in edge) middle += point / edge.Count;
            Vector3 up = Vector3.ProjectOnPlane(Vector3.up, plane.normal).normalized, side = Vector3.Cross(up, plane.normal);
            float radius = 0f;
            foreach (Vector3 point in edge) radius = Mathf.Max(radius, Vector3.Distance(point, middle));
            Vertex On(Vector3 point) => new Vertex
            {
                position = point,
                normal = -plane.normal,
                uv = new Vector2(Vector3.Dot(point - middle, side), Vector3.Dot(point - middle, up)) / (2f * radius) + Vector2.one * 0.5f
            };
            for (int i = 0; i < edge.Count; i += 2)
            {
                Vector3 a = edge[i], b = edge[i + 1];
                if (Vector3.Dot(Vector3.Cross(a - middle, b - middle), plane.normal) > 0f) (a, b) = (b, a);
                triangles[faces].Add(Add(On(middle)));
                triangles[faces].Add(Add(On(a)));
                triangles[faces].Add(Add(On(b)));
            }
        }
    }
}
