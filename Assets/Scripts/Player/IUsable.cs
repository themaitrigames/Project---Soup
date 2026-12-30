/// <summary>Something the player can look at and use with their hands.</summary>
public interface IUsable
{
    /// <summary>The hint to show, or null for none. "possible" tells whether pressing the button does anything now.</summary>
    string Hint(FirstPersonHands hands, out bool possible);

    void Use(FirstPersonHands hands);
}
