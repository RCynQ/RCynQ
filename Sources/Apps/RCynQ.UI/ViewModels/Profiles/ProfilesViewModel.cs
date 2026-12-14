using System.Collections.ObjectModel;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RCynQ.Core.Config;
using RCynQ.Core.Config.Profiles;
using RCynQ.Core.Enums;
using RCynQ.Localization;
using RCynQ.UI.Enums;
using RCynQ.UI.Services.Configuration;
using RCynQ.UI.Services.Dialogs;
using RCynQ.UI.Services.Profiles;
using RCynQ.UI.ViewModels.Dialogs;

namespace RCynQ.UI.ViewModels.Profiles;

/// <summary>
/// The cards of the Workstation profiles on the overview: switch, make, edit and delete a profile.
/// </summary>
public sealed partial class ProfilesViewModel : ObservableObject
{
    /// <summary>The localizer of the texts.</summary>
    private readonly ILocalizer _localizer;

    /// <summary>The profiles.</summary>
    private readonly IProfileCatalog _catalog;

    /// <summary>The dialogs.</summary>
    private readonly IDialogService _dialogs;

    /// <summary>Deletes a profile.</summary>
    private readonly IProfileDeletion _deletion;

    /// <summary>Switches the window to a profile.</summary>
    private readonly Func<ProfileInfo, Task> _switchAsync;

    /// <summary>The identifier of the active profile.</summary>
    private string? _activeId;

    /// <summary>Whether a switch runs, so the cards wait and the page shows the steps.</summary>
    [ObservableProperty]
    private bool _isSwitching;

    /// <summary>The step the switch is at, or <see langword="null"/>.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ProgressCountText))]
    private ProfileSwitchProgress? _progress;

    /// <summary>Where the page leaves while the profile switches.</summary>
    [ObservableProperty]
    private SlideDirection _direction;

    /// <summary>The colour of the profile the switch goes to.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TargetBrush))]
    private ProfileColor _targetColor;

    /// <summary>Whether the node is a Workstation, the only role with profiles.</summary>
    [ObservableProperty]
    private bool _isVisible;

    /// <summary>What the last change of the profiles ended with, or <see langword="null"/>.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMessage))]
    private string? _message;

    /// <summary>Whether a deletion runs.</summary>
    [ObservableProperty]
    private bool _isBusy;

    /// <summary>
    /// Initializes a new instance of the <see cref="ProfilesViewModel"/> class.
    /// </summary>
    /// <param name="localizer">The localizer of the texts.</param>
    /// <param name="catalog">The profiles.</param>
    /// <param name="dialogs">The dialogs.</param>
    /// <param name="deletion">Deletes a profile.</param>
    /// <param name="switchAsync">Switches the window to a profile.</param>
    public ProfilesViewModel(ILocalizer localizer, IProfileCatalog catalog, IDialogService dialogs, IProfileDeletion deletion, Func<ProfileInfo, Task> switchAsync)
    {
        _localizer = localizer ?? throw new ArgumentNullException(nameof(localizer));
        _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        _dialogs = dialogs ?? throw new ArgumentNullException(nameof(dialogs));
        _deletion = deletion ?? throw new ArgumentNullException(nameof(deletion));
        _switchAsync = switchAsync ?? throw new ArgumentNullException(nameof(switchAsync));
    }

    /// <summary>
    /// Raised after the cards were read again: the number of profiles may have changed.
    /// </summary>
    public event EventHandler? Reloaded;

    /// <summary>
    /// Raised after the active profile was renamed or recoloured.
    /// </summary>
    public event EventHandler<ProfileInfo>? ActiveEdited;

    /// <summary>Gets the cards in the order the profiles were made.</summary>
    public ObservableCollection<ProfileCardViewModel> Cards { get; } = new();

    /// <summary>Gets the brush of the colour of the profile the switch goes to.</summary>
    public IBrush TargetBrush => new ImmutableSolidColorBrush(ProfilePalette.Color(TargetColor));

    /// <summary>Gets "step N of M" of the switch, or <see langword="null"/>.</summary>
    public string? ProgressCountText => Progress is null ? null : _localizer.Format("Profile.StepCount", Progress.Number, Progress.Count);

    /// <summary>Gets a value indicating whether a message is shown.</summary>
    public bool HasMessage => !string.IsNullOrEmpty(Message);

    /// <summary>Gets the number of profiles.</summary>
    public int Count => Cards.Count;

    /// <summary>Gets the active card, or <see langword="null"/>.</summary>
    public ProfileCardViewModel? ActiveCard => Cards.FirstOrDefault(card => card.IsActive);

    /// <summary>Gets a value indicating whether a new profile can be made now.</summary>
    public bool CanAdd => !IsSwitching && !IsBusy;

    /// <summary>
    /// Reads the profiles again and builds their cards.
    /// </summary>
    /// <param name="activeId">The identifier of the active profile.</param>
    public void Reload(string? activeId)
    {
        _activeId = activeId;
        var profiles = _catalog.List();
        Cards.Clear();
        foreach (var profile in profiles)
        {
            var isActive = string.Equals(profile.Id, activeId, StringComparison.Ordinal);
            var blocked = profiles.Count == 1 ? "Profile.DeleteBlockedLast" : isActive ? "Profile.DeleteBlockedActive" : null;
            var nodeId = LocalConfigFile.TryLoad(profile.ConfigPath)?.NodeId;
            var nodeText = string.IsNullOrWhiteSpace(nodeId) ? _localizer.Get("Profile.NotSetUp") : nodeId;
            Cards.Add(new ProfileCardViewModel(profile, nodeText, isActive, blocked is null ? null : _localizer.Get(blocked))
            {
                IsLocked = IsSwitching,
                Owner = this
            });
        }

        OnPropertyChanged(nameof(Count));
        OnPropertyChanged(nameof(ActiveCard));
        Reloaded?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Prepares the look of a switch: the page leaves toward the chosen card and the switch takes its colour.
    /// </summary>
    /// <param name="to">The profile the switch goes to.</param>
    public void BeginSwitch(ProfileInfo to)
    {
        ArgumentNullException.ThrowIfNull(to);
        var target = IndexOf(to.Id);
        var active = Cards.ToList().FindIndex(card => card.IsActive);
        Direction = target > active ? SlideDirection.Left : SlideDirection.Right;
        TargetColor = to.Color;
    }

    /// <summary>
    /// Finds the position of a profile among the cards.
    /// </summary>
    /// <param name="id">The identifier of the profile.</param>
    /// <returns>The position, or the end of the row for a profile without a card.</returns>
    private int IndexOf(string id)
    {
        var index = Cards.ToList().FindIndex(card => card.Id == id);
        return index < 0 ? Cards.Count : index;
    }

    /// <summary>
    /// Locks the cards while a switch runs, and unlocks them after.
    /// </summary>
    /// <param name="switching">Whether a switch runs.</param>
    public void SetSwitching(bool switching)
    {
        IsSwitching = switching;
        foreach (var card in Cards)
        {
            card.IsLocked = switching;
        }

        OnPropertyChanged(nameof(CanAdd));
    }

    /// <summary>
    /// Hides the message.
    /// </summary>
    [RelayCommand]
    private void DismissMessage() => Message = null;

    /// <summary>
    /// Switches to the profile of a card; the active card and a locked one do nothing.
    /// </summary>
    /// <param name="card">The card.</param>
    /// <returns>A task that completes when the switch ended.</returns>
    [RelayCommand]
    private async Task SwitchAsync(ProfileCardViewModel? card)
    {
        if (card is null || card.IsActive || IsSwitching || IsBusy)
        {
            return;
        }

        Message = null;
        await _switchAsync(card.Profile);
    }

    /// <summary>
    /// Makes a new profile with the name and colour the user chooses, and switches to it: its setup opens.
    /// </summary>
    /// <returns>A task that completes when the switch ended.</returns>
    [RelayCommand]
    private async Task AddAsync()
    {
        if (!CanAdd)
        {
            return;
        }

        var used = Cards.Select(card => card.Color).ToHashSet();
        var color = Enum.GetValues<ProfileColor>().FirstOrDefault(candidate => !used.Contains(candidate), ProfileColor.Gray);
        var dialog = new ProfileEditDialogViewModel(_localizer, null, color, Cards.Select(card => card.Name).ToArray(), null, null);
        if (!await _dialogs.ShowProfileEditDialogAsync(dialog))
        {
            return;
        }

        ProfileInfo made;
        try
        {
            made = _catalog.Create(dialog.Name, dialog.SelectedColor);
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException)
        {
            Message = _localizer.Describe(ex);
            return;
        }

        Message = null;
        Reload(_activeId);
        await _switchAsync(made);
    }

    /// <summary>
    /// Renames and recolours the profile of a card.
    /// </summary>
    /// <param name="card">The card.</param>
    /// <returns>A task that completes when the window closed.</returns>
    [RelayCommand]
    private async Task EditAsync(ProfileCardViewModel? card)
    {
        if (card is null || IsSwitching || IsBusy)
        {
            return;
        }

        var options = LocalConfigFile.TryLoad(card.Profile.ConfigPath);
        var dataFolder = options is null ? null : ConfigLocations.ResolveDataRoot(options, card.Profile.ConfigPath, ConfigLocations.FindPortableRoot());
        var others = Cards.Where(other => other.Id != card.Id).Select(other => other.Name).ToArray();
        var dialog = new ProfileEditDialogViewModel(_localizer, card.Name, card.Color, others, options?.NodeId, dataFolder);
        if (!await _dialogs.ShowProfileEditDialogAsync(dialog))
        {
            return;
        }

        ProfileInfo updated;
        try
        {
            updated = _catalog.Update(card.Id, dialog.Name, dialog.SelectedColor);
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException)
        {
            Message = _localizer.Describe(ex);
            return;
        }

        Reload(_activeId);
        if (card.IsActive)
        {
            ActiveEdited?.Invoke(this, updated);
        }
    }

    /// <summary>
    /// Deletes the profile of a card after the user confirmed it by its name; the active and the only profile stay.
    /// </summary>
    /// <param name="card">The card.</param>
    /// <returns>A task that completes when the deletion ended.</returns>
    [RelayCommand]
    private async Task DeleteAsync(ProfileCardViewModel? card)
    {
        if (card is null || !card.CanDelete || IsSwitching || IsBusy)
        {
            return;
        }

        if (!await _dialogs.ShowProfileDeleteDialogAsync(new ProfileDeleteDialogViewModel(_localizer, card.Profile)))
        {
            return;
        }

        Message = null;
        ShowDeleting(card);
        try
        {
            var result = await _deletion.DeleteAsync(card.Profile, CancellationToken.None);
            Message = result.Message;
        }
        finally
        {
            IsBusy = false;
            OnPropertyChanged(nameof(CanAdd));
            Reload(_activeId);
        }
    }

    /// <summary>
    /// Shows that a deletion runs: its card runs the progress and the other cards wait. The cards built again after
    /// the deletion come without either.
    /// </summary>
    /// <param name="deleting">The card of the profile being deleted.</param>
    private void ShowDeleting(ProfileCardViewModel deleting)
    {
        IsBusy = true;
        foreach (var card in Cards)
        {
            card.IsDeleting = card == deleting;
            card.IsLocked = card != deleting;
        }

        OnPropertyChanged(nameof(CanAdd));
    }
}
