namespace RCynQ.UI.Services.Profiles;

/// <summary>
/// How a switch of the Workstation profile ended.
/// </summary>
/// <param name="Succeeded">Whether the new profile runs.</param>
/// <param name="Error">Why the switch did not succeed, or <see langword="null"/>; a switch refused because another one
/// runs has neither success nor an error.</param>
/// <param name="Changed">Whether the switch touched anything: <see langword="false"/> when it was refused before the
/// service of the active profile stopped, so that profile is still the active one.</param>
public sealed record ProfileSwitchResult(bool Succeeded, string? Error, bool Changed = true);
