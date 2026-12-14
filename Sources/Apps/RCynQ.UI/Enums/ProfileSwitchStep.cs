namespace RCynQ.UI.Enums;

/// <summary>
/// A step of a switch of the Workstation profile, as the window shows it.
/// </summary>
public enum ProfileSwitchStep
{
    /// <summary>An operation on the working tree (sending, receiving, Pull) of the old profile runs: the switch waits for it.</summary>
    WaitingForOperation = 0,

    /// <summary>The service of the old profile stops.</summary>
    Stopping = 1,

    /// <summary>The service of the new profile starts.</summary>
    Starting = 2,

    /// <summary>The window loads what the new profile shows.</summary>
    Loading = 3
}
