using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using RCynQ.UI.ViewModels.Profiles;

namespace RCynQ.UI.Views.Profiles;

/// <summary>
/// The row of the Workstation profile cards at the top of the overview.
/// </summary>
public partial class ProfileStrip : UserControl
{
    /// <summary>
    /// How far one notch of the wheel moves the row.
    /// </summary>
    private const double WHEEL_STEP = 80;

    /// <summary>
    /// Initializes a new instance of the <see cref="ProfileStrip"/> class.
    /// </summary>
    public ProfileStrip()
    {
        InitializeComponent();

        // The row has no vertical scrolling: the ordinary wheel moves it sideways. Handled before the scroll viewer.
        Scroller.AddHandler(PointerWheelChangedEvent, OnWheel, RoutingStrategies.Tunnel);
    }

    /// <inheritdoc />
    protected override void OnLoaded(RoutedEventArgs e)
    {
        base.OnLoaded(e);
        Dispatcher.UIThread.Post(BringActiveIntoView, DispatcherPriority.Loaded);
    }

    /// <summary>
    /// Moves the row sideways by the vertical turn of the wheel.
    /// </summary>
    /// <param name="sender">The scroll viewer.</param>
    /// <param name="e">The wheel event.</param>
    private void OnWheel(object? sender, PointerWheelEventArgs e)
    {
        if (e.Delta.Y == 0 || Scroller.Extent.Width <= Scroller.Viewport.Width)
        {
            return;
        }

        var offset = Scroller.Offset.X - (e.Delta.Y * WHEEL_STEP);
        var limit = Scroller.Extent.Width - Scroller.Viewport.Width;
        Scroller.Offset = new Vector(Math.Clamp(offset, 0, limit), Scroller.Offset.Y);
        e.Handled = true;
    }

    /// <summary>
    /// Scrolls the card of the active profile into view.
    /// </summary>
    private void BringActiveIntoView()
    {
        if (DataContext is not ProfilesViewModel { ActiveCard: { } active })
        {
            return;
        }

        var card = CardList.GetVisualDescendants().OfType<Button>().FirstOrDefault(button => ReferenceEquals(button.DataContext, active));
        card?.BringIntoView();
    }
}
