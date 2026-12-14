using System.ComponentModel;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Media.Transformation;
using Avalonia.Threading;
using RCynQ.UI.Enums;
using RCynQ.UI.ViewModels.Pages;
using RCynQ.UI.ViewModels.Profiles;

namespace RCynQ.UI.Views.Pages;

/// <summary>
/// The "Обзор" tab.
/// </summary>
public partial class OverviewView : UserControl
{
    /// <summary>
    /// How far the page moves while it leaves and comes back, in pixels.
    /// </summary>
    private const double SLIDE_DISTANCE = 40;

    /// <summary>
    /// How long the page takes to leave or to come back.
    /// </summary>
    private static readonly TimeSpan _slideDuration = TimeSpan.FromMilliseconds(300);

    /// <summary>The overview whose profiles are followed.</summary>
    private OverviewViewModel? _overview;

    /// <summary>The cards whose switch moves the page.</summary>
    private ProfilesViewModel? _profiles;

    /// <summary>Whether the page is on the screen: only then it follows the overview and the cards, which outlive it.</summary>
    private bool _isAttached;

    /// <summary>
    /// Initializes a new instance of the <see cref="OverviewView"/> class.
    /// </summary>
    public OverviewView()
    {
        InitializeComponent();
    }

    /// <inheritdoc />
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _isAttached = true;
        Follow(DataContext as OverviewViewModel);
    }

    /// <inheritdoc />
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _isAttached = false;
        Follow(null);
    }

    /// <inheritdoc />
    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        Follow(_isAttached ? DataContext as OverviewViewModel : null);
    }

    /// <summary>
    /// Follows another overview and its cards, leaving the ones followed so far.
    /// </summary>
    /// <param name="overview">The overview, or <see langword="null"/> to follow nothing.</param>
    private void Follow(OverviewViewModel? overview)
    {
        if (_overview is not null)
        {
            _overview.PropertyChanged -= OnOverviewChanged;
        }

        _overview = overview;
        if (_overview is not null)
        {
            _overview.PropertyChanged += OnOverviewChanged;
        }

        FollowProfiles(_overview?.Profiles);
        if (_overview is not null)
        {
            // The page comes on the screen in the middle of a switch or after one it did not see: it takes the state as it
            // is, so the steps of the switch never show over the content.
            ShowCurrentState();
        }
    }

    /// <summary>
    /// Puts the content where the state of the switch wants it, without moving it: away while a switch runs, in place
    /// otherwise.
    /// </summary>
    private void ShowCurrentState()
    {
        if (_profiles is { IsSwitching: true })
        {
            Slide(Toward(), 0, animated: false);
            return;
        }

        Slide(0, 1, animated: false);
    }

    /// <summary>
    /// Gives the offset the content leaves to: toward the card of the profile the switch goes to.
    /// </summary>
    /// <returns>The offset, in pixels.</returns>
    private double Toward() => _profiles?.Direction == SlideDirection.Left ? -SLIDE_DISTANCE : SLIDE_DISTANCE;

    /// <summary>
    /// Follows the cards when the overview gets them.
    /// </summary>
    /// <param name="sender">The overview.</param>
    /// <param name="e">The changed property.</param>
    private void OnOverviewChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(OverviewViewModel.Profiles))
        {
            FollowProfiles(_overview?.Profiles);
        }
    }

    /// <summary>
    /// Starts following the switches of other cards.
    /// </summary>
    /// <param name="profiles">The cards, or <see langword="null"/>.</param>
    private void FollowProfiles(ProfilesViewModel? profiles)
    {
        if (_profiles is not null)
        {
            _profiles.PropertyChanged -= OnProfilesChanged;
        }

        _profiles = profiles;
        if (_profiles is not null)
        {
            _profiles.PropertyChanged += OnProfilesChanged;
        }
    }

    /// <summary>
    /// Moves the page out when a switch starts and back when it ends.
    /// </summary>
    /// <param name="sender">The cards.</param>
    /// <param name="e">The changed property.</param>
    private void OnProfilesChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(ProfilesViewModel.IsSwitching) || _profiles is null)
        {
            return;
        }

        var toward = Toward();
        if (_profiles.IsSwitching)
        {
            Slide(toward, 0, animated: true);
            return;
        }

        // The new page comes from the other side: it jumps there unseen, then moves in.
        Slide(-toward, 0, animated: false);
        Dispatcher.UIThread.Post(() => Slide(0, 1, animated: true), DispatcherPriority.Render);
    }

    /// <summary>
    /// Moves and fades the content of the page.
    /// </summary>
    /// <param name="offset">The horizontal offset, in pixels.</param>
    /// <param name="opacity">The opacity.</param>
    /// <param name="animated">Whether the change is animated.</param>
    private void Slide(double offset, double opacity, bool animated)
    {
        SlideContent.Transitions = animated
            ? new Transitions
            {
                new TransformOperationsTransition { Property = RenderTransformProperty, Duration = _slideDuration, Easing = new Avalonia.Animation.Easings.CubicEaseOut() },
                new DoubleTransition { Property = OpacityProperty, Duration = _slideDuration }
            }
            : null;
        SlideContent.RenderTransform = TransformOperations.Parse(FormattableString.Invariant($"translateX({offset}px)"));
        SlideContent.Opacity = opacity;
    }
}
