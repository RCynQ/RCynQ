using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Media;
using RCynQ.UI.ViewModels.Profiles;

namespace RCynQ.UI.Controls;

/// <summary>
/// The steps of a switch of the Workstation profile, shown over the emptied page so that nothing around moves.
/// </summary>
public partial class ProfileSwitchOverlay : UserControl
{
    /// <summary>
    /// The size of a dot.
    /// </summary>
    private const double DOT_SIZE = 7;

    /// <summary>The cards whose switch is shown.</summary>
    private ProfilesViewModel? _profiles;

    /// <summary>
    /// Initializes a new instance of the <see cref="ProfileSwitchOverlay"/> class.
    /// </summary>
    public ProfileSwitchOverlay()
    {
        InitializeComponent();
    }

    /// <inheritdoc />
    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_profiles is not null)
        {
            _profiles.PropertyChanged -= OnProfilesChanged;
        }

        _profiles = DataContext as ProfilesViewModel;
        if (_profiles is not null)
        {
            _profiles.PropertyChanged += OnProfilesChanged;
        }

        UpdateDots();
    }

    /// <summary>
    /// Redraws the dots when the step changes.
    /// </summary>
    /// <param name="sender">The cards.</param>
    /// <param name="e">The changed property.</param>
    private void OnProfilesChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(ProfilesViewModel.Progress) or nameof(ProfilesViewModel.TargetBrush))
        {
            UpdateDots();
        }
    }

    /// <summary>
    /// Draws a dot per step, those up to the current one in the colour of the new profile.
    /// </summary>
    private void UpdateDots()
    {
        Dots.Children.Clear();
        if (_profiles?.Progress is not { } progress)
        {
            return;
        }

        var idle = this.TryFindResource("BorderHoverBrush", out var resource) && resource is IBrush brush ? brush : Brushes.Gray;
        for (var step = 1; step <= progress.Count; step++)
        {
            Dots.Children.Add(new Ellipse
            {
                Width = DOT_SIZE,
                Height = DOT_SIZE,
                Fill = step <= progress.Number ? _profiles.TargetBrush : idle
            });
        }
    }
}
