using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Media;
using Avalonia.VisualTree;
using RCynQ.Core.Enums;
using RCynQ.UI.Services.Profiles;
using RCynQ.UI.ViewModels.Dialogs;
using RCynQ.UI.ViewModels.Profiles;
using RCynQ.UI.Views.Dialogs;
using static RCynQ.UI.Headless.Tests.HeadlessSession;

namespace RCynQ.UI.Headless.Tests;

/// <summary>
/// Opens the real window that makes or edits a profile: the colour the user chose stands out among the others.
/// </summary>
public sealed class ProfileEditDialogTests
{
    /// <summary>
    /// Only the chosen colour is ringed and glows in its own colour; choosing another one moves the ring and the glow.
    /// </summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public Task Chosen_Colour_Is_Ringed_And_Glows() => Value.Dispatch(
        () =>
        {
            var dialog = new ProfileEditDialogViewModel(AppLocalizer, "Work", ProfileColor.Green, ["Main"], null, null);
            var window = new ProfileEditDialog { DataContext = dialog };
            window.Show();
            try
            {
                Settle();
                Assert.Equal([ProfileColor.Green], Highlighted(window));
                Assert.Equal(ProfilePalette.Color(ProfileColor.Green), GlowOf(window, ProfileColor.Green));

                dialog.SelectedChoice = dialog.Colors.Single(choice => choice.Color == ProfileColor.Amber);
                Settle();
                Assert.Equal([ProfileColor.Amber], Highlighted(window));
                Assert.Equal(ProfilePalette.Color(ProfileColor.Amber), GlowOf(window, ProfileColor.Amber));
            }
            finally
            {
                window.Close();
            }

            return true;
        },
        CancellationToken.None);

    /// <summary>
    /// Finds the colours whose ring is shown.
    /// </summary>
    /// <param name="window">The window.</param>
    /// <returns>The colours.</returns>
    private static ProfileColor[] Highlighted(Window window)
        => Swatches(window).Where(swatch => swatch.Ring.IsEffectivelyVisible && swatch.Ring.Opacity > 0).Select(swatch => swatch.Color).ToArray();

    /// <summary>
    /// Gives the colour the ring of a swatch glows with.
    /// </summary>
    /// <param name="window">The window.</param>
    /// <param name="color">The colour of the swatch.</param>
    /// <returns>The colour of the glow.</returns>
    private static Color GlowOf(Window window, ProfileColor color)
        => Assert.IsAssignableFrom<IDropShadowEffect>(Swatches(window).Single(swatch => swatch.Color == color).Ring.Effect).Color;

    /// <summary>
    /// Finds the swatches of the window with their rings.
    /// </summary>
    /// <param name="window">The window.</param>
    /// <returns>The colour of each swatch and its ring.</returns>
    private static (ProfileColor Color, Ellipse Ring)[] Swatches(Window window)
        => window.GetVisualDescendants()
            .OfType<ListBoxItem>()
            .Select(item => (((ProfileColorChoice)item.DataContext!).Color, item.GetVisualDescendants().OfType<Ellipse>().Single(ellipse => ellipse.Classes.Contains("ring"))))
            .ToArray();
}
