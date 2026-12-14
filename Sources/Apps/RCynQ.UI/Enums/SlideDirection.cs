namespace RCynQ.UI.Enums;

/// <summary>
/// Where the page leaves while the Workstation profile switches: toward the card that was chosen.
/// </summary>
public enum SlideDirection
{
    /// <summary>The chosen card is further right: the page leaves to the left and the new one comes from the right.</summary>
    Left = 0,

    /// <summary>The chosen card is further left: the page leaves to the right and the new one comes from the left.</summary>
    Right = 1
}
