using RCynQ.UI.Enums;

namespace RCynQ.UI.Services.Profiles;

/// <summary>
/// The step a switch of the Workstation profile is at.
/// </summary>
/// <param name="Step">The step.</param>
/// <param name="Number">Its number, from 1.</param>
/// <param name="Count">How many steps the switch has: 4 when it waits for an operation, otherwise 3.</param>
/// <param name="Text">What the window shows for the step.</param>
public sealed record ProfileSwitchProgress(ProfileSwitchStep Step, int Number, int Count, string Text);
