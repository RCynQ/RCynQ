using RCynQ.Core.Enums;

namespace RCynQ.Core.Abstractions.Network;

/// <summary>
/// The outcome of a check of a neighbour.
/// </summary>
/// <param name="Answer">How far the check got.</param>
/// <param name="Message">What the check found, worded for the user.</param>
public sealed record NeighborProbeResult(NeighborAnswer Answer, string Message)
{
    /// <summary>
    /// Gets a value indicating whether the service of the neighbour answers, confirmed or not.
    /// </summary>
    public bool Answers => Answer is NeighborAnswer.ServiceAnswers or NeighborAnswer.NodeAnswers;
}
