using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// All character parts, and the recipe for mixing them into random villagers. The chosen parts are merged into
/// one mesh with the colours stored in it, so every villager is a single object with the same material.
/// </summary>
public class CharacterLibrary : ScriptableObject
{
    [Serializable]
    public class Part
    {
        public string kind; // Such as "TORSO_02". Parts of one kind have the same shape in different colours.
        public Mesh mesh;
    }

    [Serializable]
    public class Outfit
    {
        public string[] kinds; // Clothes that fit together.
    }

    [Serializable]
    public class Body
    {
        public CharacterRig skeleton;
        public Part[] parts;
        public Outfit[] outfits;
        public string[] hair, hats, glasses, beards;
        public Mesh head;
    }

    public Body[] bodies;
    public Material material;
    [Tooltip("The colours of the pack's texture, 12 by 12 from the bottom left.")]
    public Color[] palette;
    public Color[] skinTones, hairColors;

    // Cells of the palette with a meaning.
    const int Skin = 98, SkinShade = 97;
    static readonly int[] HairCells = { 101, 90, 7, 10 };
    static readonly string[] ArmBones = { "Arm.", "ForeArm.", "Hand" };

    /// <summary>Makes a random villager. The same random numbers give the same villager.</summary>
    public CharacterRig CreateVillager(System.Random random, Transform parent)
    {
        Body body = bodies[random.Next(bodies.Length)];
        Color skin = skinTones[random.Next(skinTones.Length)], hair = hairColors[random.Next(hairColors.Length)];
        var mix = new Mix();
        mix.Add(body.head, cell => IsHair(cell, 1) ? hair * 0.8f : SkinOr(cell, skin));

        foreach (string kind in body.outfits[random.Next(body.outfits.Length)].kinds)
        {
            // Bright colours are shifted together, so an outfit's own contrasts stay.
            float shift = (float)random.NextDouble(), strength = 0.75f + 0.25f * (float)random.NextDouble();
            bool dye = kind.StartsWith("TORSO") || kind.StartsWith("PANTS") || kind.StartsWith("SHOES");
            mix.Add(Pick(body, kind, random), cell => cell == Skin || cell == SkinShade ? SkinOr(cell, skin) : dye ? Dye(palette[cell], shift, strength) : palette[cell]);
        }

        bool hat = random.NextDouble() < 0.22f;
        if (hat) mix.Add(Pick(body, Any(body.hats, random), random), cell => IsHair(cell, 1) ? hair : palette[cell]);
        else mix.Add(Pick(body, Any(body.hair, random), random), cell => IsHair(cell, 0) ? hair : palette[cell]);
        if (body.beards.Length > 0 && random.NextDouble() < 0.4f) mix.Add(Pick(body, Any(body.beards, random), random), cell => hair * 0.9f);
        if (random.NextDouble() < 0.16f) mix.Add(Pick(body, Any(body.glasses, random), random), cell => palette[cell]);

        return Assemble(body, mix, parent, "Villager");
    }

    /// <summary>Makes only the arms of a villager in the given clothes, for the first-person view.</summary>
    public CharacterRig CreateArms(int bodyIndex, Mesh top, Mesh hands, Color skin, Transform parent)
    {
        Body body = bodies[bodyIndex];
        var isArm = new bool[body.skeleton.bones.Length];
        for (int i = 0; i < isArm.Length; i++)
            foreach (string name in ArmBones)
                if (body.skeleton.bones[i].name.StartsWith(name)) isArm[i] = true;
        var mix = new Mix { onlyBones = isArm };
        mix.Add(top, cell => SkinOr(cell, skin));
        mix.Add(hands, cell => SkinOr(cell, skin));
        return Assemble(body, mix, parent, "Arms");
    }

    CharacterRig Assemble(Body body, Mix mix, Transform parent, string name)
    {
        CharacterRig rig = Instantiate(body.skeleton, parent);
        rig.name = name;
        var skin = new GameObject("Body").AddComponent<SkinnedMeshRenderer>();
        skin.transform.SetParent(rig.transform, false);
        skin.sharedMesh = mix.Finish(body.head.bindposes);
        skin.bones = rig.bones;
        skin.rootBone = rig.bones[0];
        skin.localBounds = new Bounds(Vector3.zero, Vector3.one * 2.4f);
        skin.sharedMaterial = material;
        skin.gameObject.AddComponent<OwnMesh>();
        return rig;
    }

    static Mesh Pick(Body body, string kind, System.Random random)
    {
        var matches = Array.FindAll(body.parts, part => part.kind == kind);
        return matches[random.Next(matches.Length)].mesh;
    }

    static string Any(string[] kinds, System.Random random) => kinds[random.Next(kinds.Length)];

    static bool IsHair(int cell, int from) => Array.IndexOf(HairCells, cell, from) >= 0;

    Color SkinOr(int cell, Color skin) => cell == Skin ? skin : cell == SkinShade ? skin * new Color(0.86f, 0.78f, 0.78f) : palette[cell];

    static Color Dye(Color color, float shift, float strength)
    {
        Color.RGBToHSV(color, out float hue, out float saturation, out float value);
        if (saturation < 0.18f) return color; // Whites, greys and blacks stay.
        return Color.HSVToRGB(Mathf.Repeat(hue + shift, 1f), saturation * strength * 0.9f, Mathf.Lerp(value, 0.75f, 0.25f));
    }

    // Collects parts into one mesh.
    class Mix
    {
        public bool[] onlyBones; // When set, only triangles that follow these bones are kept.

        readonly List<Vector3> vertices = new List<Vector3>(), normals = new List<Vector3>();
        readonly List<Color> colors = new List<Color>();
        readonly List<BoneWeight> weights = new List<BoneWeight>();
        readonly List<int> triangles = new List<int>();

        public void Add(Mesh part, Func<int, Color> colorOf)
        {
            int first = vertices.Count;
            BoneWeight[] partWeights = part.boneWeights;
            vertices.AddRange(part.vertices);
            normals.AddRange(part.normals);
            weights.AddRange(partWeights);
            foreach (Vector2 uv in part.uv)
            {
                int column = Mathf.Clamp((int)(Mathf.Repeat(uv.x, 1f) * 12f), 0, 11), row = Mathf.Clamp((int)(Mathf.Repeat(uv.y, 1f) * 12f), 0, 11);
                colors.Add(colorOf(row * 12 + column).linear); // The shader works with linear colours.
            }
            int[] indices = part.triangles; // All submeshes together.
            for (int i = 0; i < indices.Length; i += 3)
            {
                if (onlyBones != null && !(Keep(indices[i]) && Keep(indices[i + 1]) && Keep(indices[i + 2]))) continue;
                for (int k = 0; k < 3; k++) triangles.Add(first + indices[i + k]);
            }

            bool Keep(int vertex) => onlyBones[partWeights[vertex].boneIndex0]; // The first bone has the most weight.
        }

        public Mesh Finish(Matrix4x4[] bindposes)
        {
            var mesh = new Mesh { name = "Character" };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetColors(colors);
            mesh.boneWeights = weights.ToArray();
            mesh.bindposes = bindposes;
            mesh.SetTriangles(triangles, 0);
            return mesh;
        }
    }
}
