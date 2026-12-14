using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.VisualTree;
using NSubstitute;
using RCynQ.Core.Config.Profiles;
using RCynQ.Core.Enums;
using RCynQ.UI.Controls;
using RCynQ.UI.Enums;
using RCynQ.UI.Services.Api;
using RCynQ.UI.Services.Dialogs;
using RCynQ.UI.Services.Profiles;
using RCynQ.UI.ViewModels.Pages;
using RCynQ.UI.ViewModels.Profiles;
using RCynQ.UI.Views.Pages;
using static RCynQ.UI.Headless.Tests.HeadlessSession;

namespace RCynQ.UI.Headless.Tests;

/// <summary>
/// Opens the real overview while the Workstation profile switches: the steps are shown over the emptied page, the cards
/// keep their size, and the accent takes the colour of the new profile.
/// </summary>
public sealed class ProfileSwitchAnimationTests
{
    /// <summary>
    /// During the switch the overlay shows the step over the page; the cards do not change their width; afterwards the
    /// overlay is gone.
    /// </summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public Task Steps_Are_Shown_Over_The_Page_Without_Moving_The_Cards() => Value.Dispatch(
        () =>
        {
            var root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "rcynq-switch-view", Guid.NewGuid().ToString("N"))).FullName;
            var catalog = new ProfileCatalog(new ProfileLayout(Path.Combine(root, "config"), Path.Combine(root, "data"), true), TimeProvider.System);
            var main = catalog.Create("Main", ProfileColor.Blue);
            var work = catalog.Create("Work", ProfileColor.Teal);
            var profiles = new ProfilesViewModel(AppLocalizer, catalog, Substitute.For<IDialogService>(), Substitute.For<IProfileDeletion>(), _ => Task.CompletedTask)
            {
                IsVisible = true
            };
            profiles.Reload(main.Id);
            var overview = new OverviewViewModel(AppLocalizer, Substitute.For<IServiceApiClient>()) { Profiles = profiles };
            var view = new OverviewView { DataContext = overview };
            var window = new Window { Width = 1000, Height = 700, Content = view };
            window.Show();
            try
            {
                Settle();
                var overlay = view.GetVisualDescendants().OfType<ProfileSwitchOverlay>().Single();
                var widths = CardWidths(view);
                Assert.False(overlay.IsVisible);

                profiles.BeginSwitch(work);
                profiles.SetSwitching(true);
                var text = AppLocalizer.Format("Profile.Step.Stopping", "Main");
                profiles.Progress = new ProfileSwitchProgress(ProfileSwitchStep.Stopping, 1, 3, text);
                Settle();

                Assert.True(overlay.IsVisible);
                var texts = overlay.GetVisualDescendants().OfType<TextBlock>().Select(block => block.Text).ToArray();
                Assert.Contains(text, texts);
                Assert.Contains(AppLocalizer.Format("Profile.StepCount", 1, 3), texts);
                Assert.Equal(widths, CardWidths(view));

                profiles.SetSwitching(false);
                profiles.Progress = null;
                Settle();
                Assert.False(overlay.IsVisible);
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
    /// The overview taken off the screen stops following the cards, which live as long as the window: it neither moves a
    /// page nobody sees nor stays held by them. Back on the screen it follows them again.
    /// </summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public Task Overview_Off_The_Screen_Stops_Following_The_Cards() => Value.Dispatch(
        () =>
        {
            var root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "rcynq-switch-view", Guid.NewGuid().ToString("N"))).FullName;
            var catalog = new ProfileCatalog(new ProfileLayout(Path.Combine(root, "config"), Path.Combine(root, "data"), true), TimeProvider.System);
            var main = catalog.Create("Main", ProfileColor.Blue);
            var work = catalog.Create("Work", ProfileColor.Teal);
            var profiles = new ProfilesViewModel(AppLocalizer, catalog, Substitute.For<IDialogService>(), Substitute.For<IProfileDeletion>(), _ => Task.CompletedTask)
            {
                IsVisible = true
            };
            profiles.Reload(main.Id);
            var view = new OverviewView { DataContext = new OverviewViewModel(AppLocalizer, Substitute.For<IServiceApiClient>()) { Profiles = profiles } };
            var window = new Window { Width = 1000, Height = 700, Content = view };
            window.Show();
            try
            {
                Settle();
                var slide = view.FindControl<Control>("SlideContent")!;
                window.Content = null;
                Settle();
                var before = slide.RenderTransform;

                profiles.BeginSwitch(work);
                profiles.SetSwitching(true);
                Settle();
                Assert.Same(before, slide.RenderTransform);

                window.Content = view;
                Settle();
                profiles.SetSwitching(false);
                Settle();
                Assert.NotSame(before, slide.RenderTransform);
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
    /// The overview put on the screen while a switch already runs, a new page or the one shown before, keeps its content
    /// hidden under the steps: the page and the steps never show one over the other.
    /// </summary>
    /// <param name="sameView">Whether the page shown before comes back rather than a new one.</param>
    /// <returns>A task that completes when the test is done.</returns>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task Overview_Shown_During_A_Switch_Keeps_The_Page_Hidden(bool sameView) => Value.Dispatch(
        () =>
        {
            var root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "rcynq-switch-view", Guid.NewGuid().ToString("N"))).FullName;
            var catalog = new ProfileCatalog(new ProfileLayout(Path.Combine(root, "config"), Path.Combine(root, "data"), true), TimeProvider.System);
            var main = catalog.Create("Main", ProfileColor.Blue);
            var work = catalog.Create("Work", ProfileColor.Teal);
            var profiles = new ProfilesViewModel(AppLocalizer, catalog, Substitute.For<IDialogService>(), Substitute.For<IProfileDeletion>(), _ => Task.CompletedTask)
            {
                IsVisible = true
            };
            profiles.Reload(main.Id);
            var overview = new OverviewViewModel(AppLocalizer, Substitute.For<IServiceApiClient>()) { Profiles = profiles };
            var view = new OverviewView { DataContext = overview };
            var window = new Window { Width = 1000, Height = 700, Content = view };
            window.Show();
            try
            {
                Settle();
                window.Content = null;
                Settle();
                profiles.BeginSwitch(work);
                profiles.SetSwitching(true);
                Settle();

                var shown = sameView ? view : new OverviewView { DataContext = overview };
                window.Content = shown;
                Settle();

                var slide = shown.FindControl<Control>("SlideContent")!;
                Assert.True(shown.GetVisualDescendants().OfType<ProfileSwitchOverlay>().Single().IsVisible);
                Assert.Equal(0, slide.Opacity);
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
    /// The accent of the window takes the colour of the profile, so the underline of the selected tab follows it.
    /// </summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public Task Accent_Takes_The_Colour_Of_The_Profile() => Value.Dispatch(
        () =>
        {
            var window = new Window();
            window.Show();
            try
            {
                ProfileAccent.Apply(window, ProfileColor.Teal);

                Assert.True(window.TryFindResource(ProfileAccent.RESOURCE_KEY, out var resource));
                Assert.Equal(ProfilePalette.Color(ProfileColor.Teal), Assert.IsAssignableFrom<ISolidColorBrush>(resource).Color);
            }
            finally
            {
                window.Close();
            }

            return true;
        },
        CancellationToken.None);

    /// <summary>
    /// Measures the cards of the profiles.
    /// </summary>
    /// <param name="view">The overview.</param>
    /// <returns>The widths of the cards in order.</returns>
    private static double[] CardWidths(Control view)
        => view.GetVisualDescendants().OfType<Button>().Where(button => button.Classes.Contains("profile-card")).Select(button => button.Bounds.Width).ToArray();
}
