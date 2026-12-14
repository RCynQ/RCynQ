namespace RCynQ.UI.Services.Profiles;

/// <summary>
/// How the deletion of a Workstation profile ended.
/// </summary>
/// <param name="Succeeded">Whether the profile is gone.</param>
/// <param name="Message">What the window tells the user.</param>
public sealed record ProfileDeletionResult(bool Succeeded, string Message);
