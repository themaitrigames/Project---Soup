using UnityEngine;

/// <summary>The broken mill next to the shop. The player can pay to have it repaired, and then the working mill takes its place.</summary>
public class BrokenMill : MonoBehaviour, IUsable
{
    [Tooltip("In $.")]
    [SerializeField] int price = 150;
    [SerializeField] GrainMill repaired;

    public string Hint(FirstPersonHands hands, out bool possible)
    {
        possible = hands.Money >= price;
        return possible ? $"Repair the mill for ${price}" : $"The mill is broken. Repair costs ${price}";
    }

    public void Use(FirstPersonHands hands) => hands.ReachFor(transform.position + Vector3.up * 0.9f, () =>
    {
        hands.Pay(price);
        gameObject.SetActive(false);
        repaired.gameObject.SetActive(true);
        Wobble.Squash(repaired.transform, 0.06f);
    });
}
