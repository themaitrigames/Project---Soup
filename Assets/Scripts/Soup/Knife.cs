using System.Collections;
using UnityEngine;

/// <summary>The kitchen knife. The player picks it up to cut, and puts it back where it was.</summary>
public class Knife : MonoBehaviour, IUsable, IThrowable
{
    /// <summary>The middle of the handle and of the blade's edge. The blade points along -z.</summary>
    public static readonly Vector3 Handle = new Vector3(0f, 0.05f, 0.11f), Edge = new Vector3(0f, 0f, -0.075f);

    [Tooltip("What the inside of a cut tomato looks like.")]
    [SerializeField] Material cutFace;

    Vector3 home;
    Quaternion homeTurn;
    Collider body;

    public Material CutFace => cutFace;

    public Vector3 Home => home;

    void Awake()
    {
        body = GetComponent<Collider>();
        home = transform.position;
        homeTurn = transform.rotation;
    }

    public string Hint(FirstPersonHands hands, out bool possible)
    {
        possible = hands.IsEmpty;
        return possible ? "Pick up the knife" : "Your hands are full";
    }

    public void Use(FirstPersonHands hands) => hands.ReachFor(transform.TransformPoint(Handle), () => hands.TakeKnife(this));

    public void Lift()
    {
        StopAllCoroutines();
        body.enabled = false;
    }

    public void PutBack() => StartCoroutine(Lower());

    public void Loosen()
    {
        StopAllCoroutines();
        body.enabled = true;
    }

    public void Land() { }

    public void Lost() => transform.SetPositionAndRotation(home, homeTurn);

    IEnumerator Lower()
    {
        Vector3 from = transform.position;
        Quaternion turn = transform.rotation;
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.18f)
        {
            transform.SetPositionAndRotation(Vector3.Lerp(from, home, t * t) + Vector3.up * (0.04f * Mathf.Sin(t * Mathf.PI)), Quaternion.Slerp(turn, homeTurn, t));
            yield return null;
        }
        transform.SetPositionAndRotation(home, homeTurn);
        body.enabled = true;
    }
}
