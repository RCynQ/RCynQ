namespace RCynQ.Core.Enums;

/// <summary>
/// How far a check of a neighbour got: from no connection at all to the node itself confirmed.
/// </summary>
public enum NeighborAnswer
{
    /// <summary>
    /// No TCP connection to the port of the neighbour.
    /// </summary>
    Unreachable = 0,

    /// <summary>
    /// The port is open, but the service the neighbour should run there does not answer.
    /// </summary>
    PortOpen = 1,

    /// <summary>
    /// The expected service answers, but with a key or certificate other than the one pinned for the neighbour.
    /// </summary>
    OtherNode = 2,

    /// <summary>
    /// The expected service answers; nothing is pinned to tell whether it belongs to the neighbour.
    /// </summary>
    ServiceAnswers = 3,

    /// <summary>
    /// The neighbour answers and proves who it is with the key or certificate pinned for it.
    /// </summary>
    NodeAnswers = 4
}
