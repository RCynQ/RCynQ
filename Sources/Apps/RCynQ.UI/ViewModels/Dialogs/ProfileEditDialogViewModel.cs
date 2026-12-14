using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RCynQ.Core.Config.Profiles;
using RCynQ.Core.Enums;
using RCynQ.Localization;
using RCynQ.UI.ViewModels.Profiles;

namespace RCynQ.UI.ViewModels.Dialogs;

/// <summary>
/// The window that names a Workstation profile and gives it a colour: for a new profile and for an existing one.
/// </summary>
public sealed partial class ProfileEditDialogViewModel : DialogViewModelBase
{
    /// <summary>The localizer of the texts.</summary>
    private readonly ILocalizer _localizer;

    /// <summary>The names of the other profiles.</summary>
    private readonly IReadOnlyCollection<string> _takenNames;

    /// <summary>The name the profile has now, or <see langword="null"/> for a new one.</summary>
    private readonly string? _originalName;

    /// <summary>The name as typed.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Error), nameof(CanSave))]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    private string _name;

    /// <summary>The colour chosen.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SelectedColor))]
    private ProfileColorChoice _selectedChoice;

    /// <summary>
    /// Initializes a new instance of the <see cref="ProfileEditDialogViewModel"/> class.
    /// </summary>
    /// <param name="localizer">The localizer of the texts.</param>
    /// <param name="name">The name of the profile, or <see langword="null"/> for a new one, which gets a free name.</param>
    /// <param name="color">The colour of the profile.</param>
    /// <param name="takenNames">The names of the other profiles.</param>
    /// <param name="nodeId">The node of the profile, shown for reading, or <see langword="null"/>.</param>
    /// <param name="dataFolder">The data folder of the profile, shown for reading, or <see langword="null"/>.</param>
    public ProfileEditDialogViewModel(ILocalizer localizer, string? name, ProfileColor color, IReadOnlyCollection<string> takenNames, string? nodeId, string? dataFolder)
    {
        _localizer = localizer ?? throw new ArgumentNullException(nameof(localizer));
        _takenNames = takenNames ?? throw new ArgumentNullException(nameof(takenNames));
        _originalName = name;
        Colors = Enum.GetValues<ProfileColor>().Select(value => new ProfileColorChoice(localizer, value)).ToArray();
        _selectedChoice = Colors.First(choice => choice.Color == color);
        _name = name ?? FreeName();
        NodeId = nodeId;
        DataFolder = dataFolder;
    }

    /// <summary>Gets a value indicating whether the window makes a new profile.</summary>
    public bool IsNew => _originalName is null;

    /// <summary>Gets the title of the window.</summary>
    public string Title => IsNew ? _localizer.Get("Profile.Edit.NewTitle") : _localizer.Format("Profile.Edit.Title", _originalName);

    /// <summary>Gets the colours a profile can take.</summary>
    public IReadOnlyList<ProfileColorChoice> Colors { get; }

    /// <summary>Gets or sets the colour chosen.</summary>
    public ProfileColor SelectedColor
    {
        get => SelectedChoice.Color;
        set => SelectedChoice = Colors.First(choice => choice.Color == value);
    }

    /// <summary>Gets the node of the profile, or <see langword="null"/>.</summary>
    public string? NodeId { get; }

    /// <summary>Gets a value indicating whether the node is shown.</summary>
    public bool HasNodeId => !string.IsNullOrEmpty(NodeId);

    /// <summary>Gets the data folder of the profile, or <see langword="null"/>.</summary>
    public string? DataFolder { get; }

    /// <summary>Gets a value indicating whether the data folder is shown.</summary>
    public bool HasDataFolder => !string.IsNullOrEmpty(DataFolder);

    /// <summary>Gets why the name cannot be taken, or <see langword="null"/>.</summary>
    public string? Error => ProfileNames.Validate(Name, _takenNames) is { } key ? _localizer.Get(key) : null;

    /// <summary>Gets a value indicating whether the name and the colour can be saved.</summary>
    public bool CanSave => Error is null;

    /// <summary>
    /// Finds a name no other profile has: "Profile 2", "Profile 3" and so on.
    /// </summary>
    /// <returns>The name.</returns>
    private string FreeName()
    {
        for (var number = 2; ; number++)
        {
            var candidate = _localizer.Format("Profile.NewName", number);
            if (ProfileNames.Validate(candidate, _takenNames) is null)
            {
                return candidate;
            }
        }
    }

    /// <summary>
    /// Saves the name and the colour.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanSave))]
    private void Save() => Close(true);

    /// <summary>
    /// Leaves the profile as it is.
    /// </summary>
    [RelayCommand]
    private void Cancel() => Close(false);
}
