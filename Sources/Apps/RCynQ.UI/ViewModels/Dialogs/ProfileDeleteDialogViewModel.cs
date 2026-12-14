using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RCynQ.Core.Config.Profiles;
using RCynQ.Localization;

namespace RCynQ.UI.ViewModels.Dialogs;

/// <summary>
/// The confirmation of the deletion of a Workstation profile: it says what goes and what stays, and lets the deletion
/// start only once the user typed the name of the profile.
/// </summary>
public sealed partial class ProfileDeleteDialogViewModel : DialogViewModelBase
{
    /// <summary>The localizer of the texts.</summary>
    private readonly ILocalizer _localizer;

    /// <summary>The profile.</summary>
    private readonly ProfileInfo _profile;

    /// <summary>What the user typed to confirm.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanDelete))]
    [NotifyCanExecuteChangedFor(nameof(DeleteCommand))]
    private string _confirmation = string.Empty;

    /// <summary>
    /// Initializes a new instance of the <see cref="ProfileDeleteDialogViewModel"/> class.
    /// </summary>
    /// <param name="localizer">The localizer of the texts.</param>
    /// <param name="profile">The profile.</param>
    public ProfileDeleteDialogViewModel(ILocalizer localizer, ProfileInfo profile)
    {
        _localizer = localizer ?? throw new ArgumentNullException(nameof(localizer));
        _profile = profile ?? throw new ArgumentNullException(nameof(profile));
        Removed = new[] { "Profile.Delete.Links", "Profile.Delete.Repositories", "Profile.Delete.Keys", "Profile.Delete.Database", "Profile.Delete.Access" }
            .Select(localizer.Get)
            .ToArray();
        Kept = new[] { "Profile.Delete.KeepWorkingCopies", "Profile.Delete.KeepOthers" }.Select(localizer.Get).ToArray();
    }

    /// <summary>Gets the title of the window.</summary>
    public string Title => _localizer.Format("Profile.Delete.Title", _profile.Name);

    /// <summary>Gets what goes with the profile.</summary>
    public IReadOnlyList<string> Removed { get; }

    /// <summary>Gets what stays.</summary>
    public IReadOnlyList<string> Kept { get; }

    /// <summary>Gets the line asking to type the name of the profile.</summary>
    public string PromptText => _localizer.Format("Profile.Delete.Prompt", _profile.Name);

    /// <summary>Gets a value indicating whether the user typed the name of the profile.</summary>
    public bool CanDelete => string.Equals(Confirmation.Trim(), _profile.Name, StringComparison.Ordinal);

    /// <summary>
    /// Deletes the profile.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanDelete))]
    private void Delete() => Close(true);

    /// <summary>
    /// Keeps the profile.
    /// </summary>
    [RelayCommand]
    private void Cancel() => Close(false);
}
