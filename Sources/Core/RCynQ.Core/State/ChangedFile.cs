using RCynQ.Core.Enums;

namespace RCynQ.Core.State;

/// <summary>
/// A file of the working tree that differs from the commit both nodes are built on, as the Synchronization tab lists it.
/// </summary>
/// <param name="Kind">How the file differs.</param>
/// <param name="Path">The path relative to the working tree, with <c>/</c> separators.</param>
/// <param name="AlreadySent">
/// <see langword="true"/> when the peer already has this version of the file, so it is not among the pending changes; the file
/// stays in the list until the change is committed, and can still be sent again.
/// </param>
/// <param name="Partial">Whether only a part of the changes of the file goes to the peer.</param>
/// <param name="PeerVersion">
/// How the peer came to have this version when <paramref name="AlreadySent"/> is set: sent from here or received from
/// it; <see cref="PeerVersionKind.None"/> for a pending change.
/// </param>
public sealed record ChangedFile(
    ChangeKind Kind,
    string Path,
    bool AlreadySent,
    PartialChangeState Partial = PartialChangeState.None,
    PeerVersionKind PeerVersion = PeerVersionKind.None);
