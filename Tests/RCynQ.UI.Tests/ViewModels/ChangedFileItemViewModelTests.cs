using FluentAssertions;
using RCynQ.Core.Enums;
using RCynQ.Core.State;
using RCynQ.UI.ViewModels.Items;

namespace RCynQ.UI.Tests.ViewModels;

/// <summary>
/// Tests of <see cref="ChangedFileItemViewModel"/>: the mark of a file the neighbour already has says which way it went.
/// </summary>
public sealed class ChangedFileItemViewModelTests
{
    /// <summary>
    /// Verifies that exactly one mark is shown for a file the neighbour has, by the way it got there, and none for a
    /// pending change.
    /// </summary>
    /// <param name="alreadySent">Whether the neighbour has the version.</param>
    /// <param name="kind">How it got there.</param>
    /// <param name="sent">Whether "sent" is shown.</param>
    /// <param name="received">Whether "received" is shown.</param>
    /// <param name="inSync">Whether "in sync" is shown.</param>
    [Theory]
    [InlineData(true, PeerVersionKind.Sent, true, false, false)]
    [InlineData(true, PeerVersionKind.Received, false, true, false)]
    [InlineData(true, PeerVersionKind.Unknown, false, false, true)]
    [InlineData(true, PeerVersionKind.None, false, false, true)]
    [InlineData(false, PeerVersionKind.None, false, false, false)]
    public void Mark_Follows_The_Way_The_Version_Went(bool alreadySent, PeerVersionKind kind, bool sent, bool received, bool inSync)
    {
        var item = new ChangedFileItemViewModel(new ChangedFile(ChangeKind.Modified, "a.txt", alreadySent, PeerVersion: kind));

        (item.IsPeerSent, item.IsPeerReceived, item.IsPeerInSync).Should().Be((sent, received, inSync));
    }
}
