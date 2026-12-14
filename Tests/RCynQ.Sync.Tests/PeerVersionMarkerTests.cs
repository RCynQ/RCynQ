using FluentAssertions;
using RCynQ.Core.Enums;
using RCynQ.Core.Ids;
using RCynQ.Core.Patches;
using RCynQ.Core.State;
using RCynQ.Sync.State;

namespace RCynQ.Sync.Tests;

/// <summary>
/// Tests of <see cref="PeerVersionMarker"/>: a file the neighbour already has is marked by the way it got there, sent from
/// this node or received from the neighbour, not always as sent.
/// </summary>
public sealed class PeerVersionMarkerTests
{
    /// <summary>The moment the history starts at.</summary>
    private static readonly DateTimeOffset _start = new(2026, 12, 13, 10, 0, 0, TimeSpan.Zero);

    /// <summary>
    /// Verifies that a file an applied incoming patch brought is marked as received: an Origin that accepted the changes
    /// of the Workstation did not send them.
    /// </summary>
    [Fact]
    public void Accepted_Change_Is_Received()
    {
        var changed = new[] { new ChangedFile(ChangeKind.Modified, "src/a.cs", true) };
        var history = new[] { Patch(PatchDirection.Incoming, PatchStatus.Applied, 1, "src/a.cs") };

        PeerVersionMarker.Mark(changed, history, _ => true).Single().PeerVersion.Should().Be(PeerVersionKind.Received);
    }

    /// <summary>
    /// Verifies that the latest patch that carried the file decides, whichever way it went.
    /// </summary>
    [Fact]
    public void Latest_Patch_Decides()
    {
        var changed = new[] { new ChangedFile(ChangeKind.Modified, "a.txt", true), new ChangedFile(ChangeKind.Added, "b.txt", true) };
        var history = new[]
        {
            Patch(PatchDirection.Outgoing, PatchStatus.Applied, 3, "a.txt"),
            Patch(PatchDirection.Incoming, PatchStatus.Applied, 2, "a.txt", "b.txt"),
            Patch(PatchDirection.Outgoing, PatchStatus.Applied, 1, "b.txt"),
        };

        var marked = PeerVersionMarker.Mark(changed, history, _ => true);

        marked.Single(file => file.Path == "a.txt").PeerVersion.Should().Be(PeerVersionKind.Sent);
        marked.Single(file => file.Path == "b.txt").PeerVersion.Should().Be(PeerVersionKind.Received);
    }

    /// <summary>
    /// Verifies that patches that changed nothing, or belong to another repository, do not decide, and that a file
    /// without such a patch in the history is marked as merely in sync.
    /// </summary>
    [Fact]
    public void Unapplied_And_Foreign_Patches_Do_Not_Decide()
    {
        var changed = new[] { new ChangedFile(ChangeKind.Modified, "a.txt", true) };
        var history = new[]
        {
            Patch(PatchDirection.Incoming, PatchStatus.Rejected, 3, "a.txt"),
            Patch(PatchDirection.Incoming, PatchStatus.Applied, 2, "a.txt") with { Repository = "other" },
        };

        PeerVersionMarker.Mark(changed, history, repository => repository != "other").Single().PeerVersion.Should().Be(PeerVersionKind.Unknown);
    }

    /// <summary>
    /// Verifies that a pending change is left as it is.
    /// </summary>
    [Fact]
    public void Pending_Change_Is_Not_Marked()
    {
        var changed = new[] { new ChangedFile(ChangeKind.Modified, "a.txt", false) };

        PeerVersionMarker.Mark(changed, [Patch(PatchDirection.Outgoing, PatchStatus.Applied, 1, "a.txt")], _ => true)
            .Single().PeerVersion.Should().Be(PeerVersionKind.None);
    }

    /// <summary>
    /// Verifies that the time an incoming patch was made, which the clock of the neighbour gave, is never weighed against
    /// the times of this node: a neighbour whose clock runs an hour ahead does not make its older patch the latest.
    /// </summary>
    [Fact]
    public void Clock_Of_The_Neighbour_Does_Not_Order_The_History()
    {
        var changed = new[] { new ChangedFile(ChangeKind.Modified, "a.txt", true) };
        var history = new[]
        {
            Patch(PatchDirection.Outgoing, PatchStatus.Applied, _start.AddMinutes(4), _start.AddMinutes(5), "a.txt"),
            Patch(PatchDirection.Incoming, PatchStatus.Applied, _start.AddMinutes(60), null, "a.txt"),
        };

        PeerVersionMarker.Mark(changed, history, _ => true).Single().PeerVersion.Should().Be(PeerVersionKind.Sent);
    }

    /// <summary>
    /// Verifies that a file a patch has just written, before the outcome of the patch is recorded, is marked by that patch
    /// rather than shown for a moment as merely in sync.
    /// </summary>
    [Fact]
    public void Patch_Being_Applied_Marks_Its_Files()
    {
        var changed = new[] { new ChangedFile(ChangeKind.Modified, "a.txt", true) };
        var history = new[] { Patch(PatchDirection.Incoming, PatchStatus.Pending, _start, null, "a.txt") };

        PeerVersionMarker.Mark(changed, history, _ => true).Single().PeerVersion.Should().Be(PeerVersionKind.Received);
    }

    /// <summary>
    /// Verifies that a patch still being processed does not outweigh a patch that was applied: one left unfinished by a
    /// crash would otherwise decide for good.
    /// </summary>
    [Fact]
    public void Patch_Being_Applied_Does_Not_Outweigh_An_Applied_One()
    {
        var changed = new[] { new ChangedFile(ChangeKind.Modified, "a.txt", true) };
        var history = new[]
        {
            Patch(PatchDirection.Incoming, PatchStatus.Pending, _start.AddMinutes(1), null, "a.txt"),
            Patch(PatchDirection.Outgoing, PatchStatus.Applied, _start.AddMinutes(9), _start.AddMinutes(10), "a.txt"),
        };

        PeerVersionMarker.Mark(changed, history, _ => true).Single().PeerVersion.Should().Be(PeerVersionKind.Sent);
    }

    /// <summary>
    /// Builds a patch of the history.
    /// </summary>
    /// <param name="direction">Which way it went.</param>
    /// <param name="status">How it ended.</param>
    /// <param name="minutes">How many minutes after the start it ended.</param>
    /// <param name="paths">The files it carried.</param>
    /// <returns>The patch.</returns>
    private static PatchMetadata Patch(PatchDirection direction, PatchStatus status, int minutes, params string[] paths)
        => Patch(direction, status, _start, _start.AddMinutes(minutes), paths);

    /// <summary>
    /// Builds a patch of the history with its times.
    /// </summary>
    /// <param name="direction">Which way it went.</param>
    /// <param name="status">How it ended, or that it is still processed.</param>
    /// <param name="createdAt">When it was made, by the clock of the node that made it.</param>
    /// <param name="appliedAt">When this node recorded its outcome, or <see langword="null"/>.</param>
    /// <param name="paths">The files it carried.</param>
    /// <returns>The patch.</returns>
    private static PatchMetadata Patch(PatchDirection direction, PatchStatus status, DateTimeOffset createdAt, DateTimeOffset? appliedAt, params string[] paths)
        => new(
            Guid.NewGuid(),
            direction,
            new NodeId("origin-1"),
            new NodeId("workstation-1"),
            createdAt,
            "base",
            "incoming",
            status,
            appliedAt,
            paths.Select(path => new FileChange(ChangeKind.Modified, path, new string('a', 64), 1, false)).ToArray());
}
