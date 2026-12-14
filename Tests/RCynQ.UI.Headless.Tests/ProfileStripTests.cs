using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.VisualTree;
using NSubstitute;
using RCynQ.Core.Config.Profiles;
using RCynQ.Core.Enums;
using RCynQ.UI.Services.Dialogs;
using RCynQ.UI.Services.Profiles;
using RCynQ.UI.ViewModels.Profiles;
using RCynQ.UI.Views.Profiles;
using static RCynQ.UI.Headless.Tests.HeadlessSession;

namespace RCynQ.UI.Headless.Tests;

/// <summary>
/// Opens the real strip of the Workstation profile cards: it scrolls when the cards do not fit, and the menu of a card
/// explains why the active profile cannot be deleted.
/// </summary>
public sealed class ProfileStripTests
{
    /// <summary>
    /// Six cards are wider than a narrow window: the strip scrolls sideways instead of squeezing them.
    /// </summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public Task Cards_That_Do_Not_Fit_Scroll() => Value.Dispatch(
        () =>
        {
            var (profiles, root) = Create(6);
            var strip = new ProfileStrip { DataContext = profiles };
            var window = new Window { Width = 600, Height = 300, Content = strip };
            window.Show();
            try
            {
                Settle();
                var scroller = strip.GetVisualDescendants().OfType<ScrollViewer>().First();
                Assert.True(scroller.Extent.Width > scroller.Viewport.Width, $"extent {scroller.Extent.Width}, viewport {scroller.Viewport.Width}");
                Assert.Equal(ScrollBarVisibility.Auto, scroller.HorizontalScrollBarVisibility);
            }
            finally
            {
                window.Close();
                Directory.Delete(root, recursive: true);
            }

            return true;
        },
        CancellationToken.None);

    /// <summary>
    /// The delete item of the active card is off and tells why, the edit item has its icon, and no item ends with an
    /// ellipsis.
    /// </summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public Task Menu_Of_The_Active_Card_Explains_Why_It_Cannot_Be_Deleted() => Value.Dispatch(
        () =>
        {
            var (profiles, root) = Create(2);
            var strip = new ProfileStrip { DataContext = profiles };
            var window = new Window { Width = 900, Height = 300, Content = strip };
            window.Show();
            try
            {
                Settle();
                var card = strip.GetVisualDescendants().OfType<Control>().First(control => control.ContextMenu is not null && control.DataContext == profiles.Cards[0]);
                var menu = card.ContextMenu!;
                menu.Open(card);
                Settle();
                var items = menu.Items.OfType<MenuItem>().ToArray();
                var edit = items.Single(item => Equals(item.Header, AppLocalizer.Get("Profile.Menu.Edit")));
                var delete = items.Single(item => Equals(item.Header, AppLocalizer.Get("Profile.Menu.Delete")));

                Assert.NotNull(edit.Icon);
                Assert.False(delete.IsEnabled);
                Assert.Equal(AppLocalizer.Get("Profile.DeleteBlockedActive"), ToolTip.GetTip(delete));
                Assert.True(ToolTip.GetShowOnDisabled(delete));
                Assert.DoesNotContain(items, item => item.Header is string header && (header.EndsWith('…') || header.EndsWith("...", StringComparison.Ordinal)));
                menu.Close();
            }
            finally
            {
                window.Close();
                Directory.Delete(root, recursive: true);
            }

            return true;
        },
        CancellationToken.None);

    /// <summary>
    /// Makes a folder with profiles and the cards over them, the first one active.
    /// </summary>
    /// <param name="count">How many profiles.</param>
    /// <returns>The cards and the folder to delete afterwards.</returns>
    private static (ProfilesViewModel Profiles, string Root) Create(int count)
    {
        var root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "rcynq-strip", Guid.NewGuid().ToString("N"))).FullName;
        var catalog = new ProfileCatalog(new ProfileLayout(Path.Combine(root, "config"), Path.Combine(root, "data"), true), TimeProvider.System);
        var first = catalog.Create("Profile 1", ProfileColor.Blue);
        for (var i = 2; i <= count; i++)
        {
            catalog.Create("Profile " + i, (ProfileColor)(i % 8));
        }

        var profiles = new ProfilesViewModel(AppLocalizer, catalog, Substitute.For<IDialogService>(), Substitute.For<IProfileDeletion>(), _ => Task.CompletedTask);
        profiles.Reload(first.Id);
        return (profiles, root);
    }
}
