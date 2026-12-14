namespace RCynQ.Core.Enums;

/// <summary>
/// How the neighbour came to have the version of a changed file: the Synchronization tab says "sent" or "received"
/// accordingly.
/// </summary>
public enum PeerVersionKind
{
    /// <summary>The neighbour does not have this version: the change is pending.</summary>
    None = 0,

    /// <summary>The neighbour has this version, but no patch of the history tells which way it went.</summary>
    Unknown = 1,

    /// <summary>This node sent the version to the neighbour.</summary>
    Sent = 2,

    /// <summary>This node received the version from the neighbour.</summary>
    Received = 3
}
