using Avalonia.Media;
using Avalonia.Media.Immutable;
using CommunityToolkit.Mvvm.ComponentModel;
using RCynQ.Core.Config.Profiles;
using RCynQ.Core.Enums;
using RCynQ.UI.Services.Profiles;

namespace RCynQ.UI.ViewModels.Profiles;

/// <summary>
/// The card of one Workstation profile on the overview.
/// </summary>
public sealed partial class ProfileCardViewModel : ObservableObject
{
    /// <summary>
    /// How strongly the colour of the profile fills the active card.
    /// </summary>
    private const double TINT_OPACITY = 0.12;

    /// <summary>Whether the cards wait for a running switch.</summary>
    [ObservableProperty]
    private bool _isLocked;

    /// <summary>Whether the profile of the card is being deleted, so the card shows the progress.</summary>
    [ObservableProperty]
    private bool _isDeleting;

    /// <summary>
    /// Initializes a new instance of the <see cref="ProfileCardViewModel"/> class.
    /// </summary>
    /// <param name="profile">The profile.</param>
    /// <param name="nodeText">The node of the profile, or an empty text before its setup.</param>
    /// <param name="isActive">Whether the profile is the active one.</param>
    /// <param name="deleteBlockedReason">Why the profile cannot be deleted, or <see langword="null"/> when it can.</param>
    public ProfileCardViewModel(ProfileInfo profile, string nodeText, bool isActive, string? deleteBlockedReason)
    {
        Profile = profile ?? throw new ArgumentNullException(nameof(profile));
        NodeText = nodeText ?? string.Empty;
        IsActive = isActive;
        DeleteBlockedReason = deleteBlockedReason;
        Brush = new ImmutableSolidColorBrush(ProfilePalette.Color(profile.Color));
        TintBrush = new ImmutableSolidColorBrush(ProfilePalette.Color(profile.Color), TINT_OPACITY);
    }

    /// <summary>Gets the profile.</summary>
    public ProfileInfo Profile { get; }

    /// <summary>Gets the cards the card belongs to, whose commands its click and its menu use.</summary>
    public ProfilesViewModel? Owner { get; init; }

    /// <summary>Gets the identifier of the profile.</summary>
    public string Id => Profile.Id;

    /// <summary>Gets the name of the profile.</summary>
    public string Name => Profile.Name;

    /// <summary>Gets the colour of the profile.</summary>
    public ProfileColor Color => Profile.Color;

    /// <summary>Gets the brush of the stripe and of the highlight of the card.</summary>
    public IBrush Brush { get; }

    /// <summary>Gets the faint fill of the colour of the profile over the active card.</summary>
    public IBrush TintBrush { get; }

    /// <summary>Gets the node of the profile, or an empty text before its setup.</summary>
    public string NodeText { get; }

    /// <summary>Gets a value indicating whether the profile is the active one.</summary>
    public bool IsActive { get; }

    /// <summary>Gets a value indicating whether the profile can be deleted from its menu.</summary>
    public bool CanDelete => DeleteBlockedReason is null;

    /// <summary>Gets why the profile cannot be deleted, shown on the disabled item, or <see langword="null"/>.</summary>
    public string? DeleteBlockedReason { get; }
}
