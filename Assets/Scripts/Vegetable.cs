using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A vegetable on a Plant. While it hangs there this is only a collider, and the plant draws it.
/// Picking turns it into an object of its own. On a table it can be cut with the knife, one slice at a time.
/// The mill grinds rice and corn to powder instead.
/// </summary>
public class Vegetable : MonoBehaviour, IUsable, IThrowable
{
    const float Around = 0.1f; // How big it is to aim at, at most.
    const float Spread = 0.03f; // How much longer it gets on each side when the slices lie apart.
    const int Cuts = 3, Solid = 1, Inside = 2;

    readonly List<Transform> pieces = new List<Transform>();
    readonly List<Vector3> speeds = new List<Vector3>();
    readonly List<Mesh> meshes = new List<Mesh>();
    Plant plant;
    Material[] materials;
    Material inside;
    Vector3 across; // The direction in which the slices lie next to each other.
    float halfWidth, radius, length, mostLength;
    int index;

    public Ingredient Kind { get; private set; }

    /// <summary>0 is green, 1 is fully ripe.</summary>
    public float Ripeness { get; private set; }

    public bool IsPicked { get; private set; }

    public float Radius => radius * Size.x;

    /// <summary>Half its length if it is a long one, like corn. It lies along z then. Otherwise 0.</summary>
    public float Length => length * Size.x;

    /// <summary>How much room it needs on a table, also when it is cut.</summary>
    public float Room => Mathf.Max(Radius, Length) + Spread;

    // Not so big that it covers the one next to it.
    float AimRadius => Mathf.Min(Around, Room);

    /// <summary>The scale it has when it is not in the bucket.</summary>
    public Vector3 Size { get; private set; }

    /// <summary>Whether it is cut into all its slices.</summary>
    public bool IsCut => pieces.Count > Cuts;

    /// <summary>Whether it is powder in a small sack.</summary>
    public bool IsGround { get; private set; }

    public bool CanGrind => Kind is Ingredient.Rice or Ingredient.Corn && IsWhole && !IsGround;

    /// <summary>Whether it can go into the pot. Rice has to be ground, corn can be ground or cut.</summary>
    public bool IsReady => IsGround || IsCut && Kind != Ingredient.Rice;

    /// <summary>The room between the slices.</summary>
    public float Gap { get; set; } = 0.018f;

    // "longHalf" is half its length if it is a long one. It shrinks to "most" when it is picked. "cutFace" is null when the knife knows it.
    internal void Setup(Plant owner, int indexOnPlant, Ingredient kind, float ripeness, float size, float longHalf = 0f, float most = float.MaxValue, Material cutFace = null)
    {
        Kind = kind;
        length = longHalf;
        mostLength = most;
        inside = cutFace;
        plant = owner;
        index = indexOnPlant;
        Ripeness = ripeness;
        radius = size;
    }

    /// <summary>Gives it a mesh of its own, not drawn yet, so it can be outlined while it hangs on the plant.</summary>
    public void MakeShape()
    {
        if (meshes.Count > 0) return;
        meshes.Add(plant.Copy(index, out materials));
        gameObject.AddComponent<MeshFilter>().sharedMesh = meshes[0];
    }

    /// <summary>Takes it off its plant, which is pulled along "way". It stays where it is until you move, drop or destroy it.</summary>
    public void Pick(Vector3 way)
    {
        if (IsPicked) return;
        IsPicked = true;
        MakeShape();
        plant.Remove(index);
        gameObject.AddComponent<MeshRenderer>().sharedMaterials = materials;
        transform.SetParent(null, true);
        plant.Shake(way);
        Size = transform.localScale * Mathf.Min(1f, mostLength / (Mathf.Max(radius, length) * transform.localScale.x));
        gameObject.layer = plant.gameObject.layer;
        GetComponent<Collider>().excludeLayers = 0;
        plant = null;
    }

    /// <summary>Makes it powder in a small sack. The first part of the mesh is the powder.</summary>
    public void Grind(Mesh sack, Material powder, Material cloth)
    {
        IsGround = true;
        Destroy(meshes[0]);
        meshes[0] = Instantiate(sack);
        GetComponent<MeshFilter>().sharedMesh = meshes[0];
        GetComponent<MeshRenderer>().sharedMaterials = new[] { powder, cloth };
        length = 0f;
        radius = sack.bounds.extents.x;
        transform.localScale = Size = Vector3.one;
    }

    /// <summary>Into the pot: the slices float apart, and powder leaves its sack.</summary>
    public void Pour()
    {
        Gap = 0.045f;
        var look = GetComponent<MeshRenderer>();
        if (IsGround) look.sharedMaterials = new[] { look.sharedMaterials[0] };
    }

    void OnDestroy()
    {
        foreach (Mesh mesh in meshes) Destroy(mesh);
    }

    // ---------------------------------------------------------------- On the table

    /// <summary>Long ones come to lie along "side".</summary>
    public void PutDown(Vector3 point, Vector3 side)
    {
        Gap = 0.018f;
        StartCoroutine(Lower(point, side));
    }

    IEnumerator Lower(Vector3 point, Vector3 side)
    {
        Vector3 from = transform.position, size = transform.localScale;
        Quaternion turn = transform.rotation, flat = Quaternion.LookRotation(side);
        Vector3 to = point - Vector3.up * (meshes[0].bounds.min.y * Size.y);
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.18f)
        {
            transform.position = Vector3.Lerp(from, to, t * t) + Vector3.up * (0.05f * Mathf.Sin(t * Mathf.PI));
            transform.localScale = Vector3.Lerp(size, Size, t);
            transform.rotation = Quaternion.Slerp(turn, flat, t);
            yield return null;
        }
        transform.SetPositionAndRotation(to, flat);
        transform.localScale = Size;
        Wobble.Squash(transform, 0.22f);
        var body = GetComponent<SphereCollider>(); // Bigger than it is, so it is easy to aim at.
        body.radius = AimRadius / Size.x;
        body.enabled = true;
    }

    bool IsWhole => pieces.Count == 0;

    public void Loosen()
    {
        StopAllCoroutines();
        transform.localScale = Size;
        var body = GetComponent<SphereCollider>();
        body.radius = radius;
        body.enabled = true;
    }

    public void Land()
    {
        if (length == 0f)
        {
            GetComponent<SphereCollider>().radius = AimRadius / Size.x;
            return;
        }
        Vector3 side = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
        StartCoroutine(Lower(transform.position + Vector3.down * Radius, side.magnitude > 0.1f ? side : Vector3.right));
    }

    public void Lost() => Destroy(gameObject);

    public string Hint(FirstPersonHands hands, out bool possible)
    {
        possible = IsCut || IsGround ? hands.IsEmpty : hands.Knife != null && Kind != Ingredient.Rice || IsWhole && hands.IsEmpty;
        return possible ? IsGround ? "Take the powder" : IsCut ? "Take the slices" : IsWhole && hands.IsEmpty ? $"Take the {Kind.ToString().ToLowerInvariant()}" : "Cut" : null;
    }

    public void Use(FirstPersonHands hands)
    {
        if (IsCut)
        {
            hands.ReachFor(transform.position, () =>
            {
                Gap = 0.004f;
                hands.TakeItem(this);
            });
            return;
        }
        if (hands.Knife == null)
        {
            hands.ReachFor(transform.position, () => hands.TakeItem(this));
            return;
        }
        if (pieces.Count == 0)
        {
            // The first cut decides the direction for all of them.
            across = transform.InverseTransformDirection(hands.transform.right).normalized;
            Vector3 size = meshes[0].bounds.extents;
            halfWidth = length > 0f ? size.z : Mathf.Min(size.x, size.z);
            if (length > 0f) across = across.z < 0f ? Vector3.back : Vector3.forward;
        }
        Vector3 way = Vector3.Cross(transform.TransformDirection(across), Vector3.up);
        Vector3 point = transform.TransformPoint(across * Place(Mathf.Max(pieces.Count, 1)));
        point.y = transform.position.y + meshes[0].bounds.min.y * Size.y;
        hands.Chop(point, way, () => Cut(inside != null ? inside : hands.Knife.CutFace));
    }

    // Where the first, second or third cut goes, from the middle.
    float Place(int cut) => halfWidth * 0.95f * (2f * cut / (Cuts + 1) - 1f);

    // Cuts a slice off the last piece.
    void Cut(Material face)
    {
        if (pieces.Count == 0)
        {
            Material[] all = GetComponent<MeshRenderer>().sharedMaterials;
            GetComponent<MeshRenderer>().enabled = false;
            AddPiece(meshes[0], new[] { all[0], all[Solid], face });
        }
        Transform rest = pieces[pieces.Count - 1];
        Mesh whole = rest.GetComponent<MeshFilter>().sharedMesh;
        Vector3 place = across * Place(pieces.Count);
        Mesh slice = MeshCutter.Part(whole, new Plane(-across, place), Solid, Inside), other = MeshCutter.Part(whole, new Plane(across, place), Solid, Inside);
        meshes.Add(slice);
        meshes.Add(other);
        rest.GetComponent<MeshFilter>().sharedMesh = slice;
        AddPiece(other, rest.GetComponent<MeshRenderer>().sharedMaterials);
        Wobble.Squash(transform, 0.12f);
    }

    void AddPiece(Mesh mesh, Material[] materials)
    {
        var piece = new GameObject("Piece");
        piece.transform.SetParent(transform, false);
        if (pieces.Count > 0) piece.transform.localPosition = pieces[pieces.Count - 1].localPosition;
        piece.AddComponent<MeshFilter>().sharedMesh = mesh;
        piece.AddComponent<MeshRenderer>().sharedMaterials = materials;
        pieces.Add(piece.transform);
        speeds.Add(Vector3.zero);
    }

    // The slices spring a little apart.
    void Update()
    {
        if (pieces.Count < 2) return;
        for (int i = 0; i < pieces.Count; i++)
        {
            Vector3 home = across * ((i - (pieces.Count - 1) * 0.5f) * Gap / Size.x);
            var spring = new Spring { value = pieces[i].localPosition, velocity = speeds[i] };
            spring.Follow(home, 420f, 17f, Time.deltaTime);
            pieces[i].localPosition = spring.value;
            speeds[i] = spring.velocity;
        }
    }
}
