using FluentAssertions;
using NSubstitute;
using RCynQ.Core.Config.Profiles;
using RCynQ.Core.Enums;
using RCynQ.UI.Enums;
using RCynQ.UI.Services.Dialogs;
using RCynQ.UI.Services.Profiles;
using RCynQ.UI.ViewModels.Dialogs;
using RCynQ.UI.ViewModels.Profiles;

namespace RCynQ.UI.Tests.Profiles;

/// <summary>
/// Tests of <see cref="ProfilesViewModel"/>: the cards of the Workstation profiles on the overview.
/// </summary>
public sealed class ProfilesViewModelTests : IDisposable
{
    /// <summary>The temporary folder of the profiles.</summary>
    private readonly string _root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "rcynq-profile-cards", Guid.NewGuid().ToString("N"))).FullName;

    /// <summary>The profiles.</summary>
    private readonly ProfileCatalog _catalog;

    /// <summary>The dialogs.</summary>
    private readonly IDialogService _dialogs = Substitute.For<IDialogService>();

    /// <summary>Deletes a profile.</summary>
    private readonly IProfileDeletion _deletion = Substitute.For<IProfileDeletion>();

    /// <summary>The profiles the cards asked to switch to.</summary>
    private readonly List<ProfileInfo> _switched = new();

    /// <summary>
    /// Initializes a new instance of the <see cref="ProfilesViewModelTests"/> class.
    /// </summary>
    public ProfilesViewModelTests()
    {
        _catalog = new ProfileCatalog(new ProfileLayout(Path.Combine(_root, "config"), Path.Combine(_root, "data"), true), TimeProvider.System);
    }

    /// <summary>
    /// Verifies that the cards follow the profiles in their order, and that the active one cannot be deleted and says why.
    /// </summary>
    [Fact]
    public void Cards_Follow_The_Catalog()
    {
        var main = _catalog.Create("Main", ProfileColor.Blue);
        var work = _catalog.Create("Work", ProfileColor.Green);
        var profiles = Create();

        profiles.Reload(main.Id);

        profiles.Cards.Select(card => card.Name).Should().Equal("Main", "Work");
        profiles.Count.Should().Be(2);
        var active = profiles.Cards[0];
        active.IsActive.Should().BeTrue();
        active.CanDelete.Should().BeFalse();
        active.DeleteBlockedReason.Should().Be(TestTexts.English.Get("Profile.DeleteBlockedActive"));
        profiles.Cards[1].IsActive.Should().BeFalse();
        profiles.Cards[1].CanDelete.Should().BeTrue();
        profiles.Cards[1].DeleteBlockedReason.Should().BeNull();
        profiles.Cards[1].Id.Should().Be(work.Id);
    }

    /// <summary>
    /// Verifies that the only profile cannot be deleted, with its own reason.
    /// </summary>
    [Fact]
    public void Only_Profile_Cannot_Be_Deleted()
    {
        var main = _catalog.Create("Main", ProfileColor.Blue);
        var profiles = Create();

        profiles.Reload(main.Id);

        profiles.Cards.Should().ContainSingle().Which.DeleteBlockedReason.Should().Be(TestTexts.English.Get("Profile.DeleteBlockedLast"));
    }

    /// <summary>
    /// Verifies that a click on the active card does nothing and a click on another one switches to it.
    /// </summary>
    /// <returns>A task representing the test.</returns>
    [Fact]
    public async Task Click_Switches_Only_To_Another_Profile()
    {
        var main = _catalog.Create("Main", ProfileColor.Blue);
        var work = _catalog.Create("Work", ProfileColor.Green);
        var profiles = Create();
        profiles.Reload(main.Id);

        await profiles.SwitchCommand.ExecuteAsync(profiles.Cards[0]);
        await profiles.SwitchCommand.ExecuteAsync(profiles.Cards[1]);

        _switched.Select(profile => profile.Id).Should().Equal(work.Id);
    }

    /// <summary>
    /// Verifies that the cards cannot be used while a switch runs.
    /// </summary>
    /// <returns>A task representing the test.</returns>
    [Fact]
    public async Task Cards_Are_Locked_While_Switching()
    {
        var main = _catalog.Create("Main", ProfileColor.Blue);
        _catalog.Create("Work", ProfileColor.Green);
        var profiles = Create();
        profiles.Reload(main.Id);

        profiles.SetSwitching(true);
        await profiles.SwitchCommand.ExecuteAsync(profiles.Cards[1]);

        profiles.Cards.Should().OnlyContain(card => card.IsLocked);
        _switched.Should().BeEmpty();
    }

    /// <summary>
    /// Verifies that "+" asks for the name and the colour, makes the profile and switches to it.
    /// </summary>
    /// <returns>A task representing the test.</returns>
    [Fact]
    public async Task Add_Creates_The_Profile_And_Switches_To_It()
    {
        var main = _catalog.Create("Main", ProfileColor.Blue);
        _dialogs.ShowProfileEditDialogAsync(Arg.Any<ProfileEditDialogViewModel>()).Returns(call =>
        {
            var dialog = call.Arg<ProfileEditDialogViewModel>();
            dialog.Name = "Work";
            dialog.SelectedColor = ProfileColor.Teal;
            return Task.FromResult(true);
        });
        var profiles = Create();
        profiles.Reload(main.Id);

        await profiles.AddCommand.ExecuteAsync(null);

        var made = _catalog.List().Should().Contain(profile => profile.Name == "Work").Subject;
        made.Color.Should().Be(ProfileColor.Teal);
        _switched.Should().ContainSingle().Which.Id.Should().Be(made.Id);
    }

    /// <summary>
    /// Verifies that a confirmed deletion of an inactive profile is handed to the deletion and the cards follow.
    /// </summary>
    /// <returns>A task representing the test.</returns>
    [Fact]
    public async Task Confirmed_Delete_Removes_The_Profile()
    {
        var main = _catalog.Create("Main", ProfileColor.Blue);
        var work = _catalog.Create("Work", ProfileColor.Green);
        _dialogs.ShowProfileDeleteDialogAsync(Arg.Any<ProfileDeleteDialogViewModel>()).Returns(true);
        _deletion.DeleteAsync(Arg.Any<ProfileInfo>(), Arg.Any<CancellationToken>()).Returns(_ =>
        {
            _catalog.Remove(work.Id);
            return Task.FromResult(new ProfileDeletionResult(true, "deleted"));
        });
        var profiles = Create();
        profiles.Reload(main.Id);

        await profiles.DeleteCommand.ExecuteAsync(profiles.Cards[1]);
        await profiles.DeleteCommand.ExecuteAsync(profiles.Cards[0]);

        await _deletion.Received(1).DeleteAsync(Arg.Is<ProfileInfo>(profile => profile.Id == work.Id), Arg.Any<CancellationToken>());
        profiles.Cards.Select(card => card.Id).Should().Equal(main.Id);
        profiles.Message.Should().Be("deleted");
    }

    /// <summary>
    /// Verifies that while the deletion runs its card shows it and the other cards wait, and that the cards come back
    /// after it ended.
    /// </summary>
    /// <returns>A task representing the test.</returns>
    [Fact]
    public async Task Running_Delete_Shows_On_Its_Card()
    {
        var main = _catalog.Create("Main", ProfileColor.Blue);
        var work = _catalog.Create("Work", ProfileColor.Green);
        _catalog.Create("Home", ProfileColor.Amber);
        var deletion = new TaskCompletionSource<ProfileDeletionResult>();
        _dialogs.ShowProfileDeleteDialogAsync(Arg.Any<ProfileDeleteDialogViewModel>()).Returns(true);
        _deletion.DeleteAsync(Arg.Any<ProfileInfo>(), Arg.Any<CancellationToken>()).Returns(deletion.Task);
        var profiles = Create();
        profiles.Reload(main.Id);
        profiles.Message = "earlier";

        var running = profiles.DeleteCommand.ExecuteAsync(profiles.Cards[1]);

        profiles.Cards[1].IsDeleting.Should().BeTrue();
        profiles.Cards[1].IsLocked.Should().BeFalse("the card being deleted stays bright to show the progress");
        profiles.Cards[0].IsLocked.Should().BeTrue();
        profiles.Cards[2].IsLocked.Should().BeTrue();
        profiles.Cards[2].IsDeleting.Should().BeFalse();
        profiles.Message.Should().BeNull("the message of an earlier change does not hang over the new one");
        profiles.CanAdd.Should().BeFalse();

        _catalog.Remove(work.Id);
        deletion.SetResult(new ProfileDeletionResult(true, "deleted"));
        await running;

        profiles.Cards.Select(card => card.Name).Should().Equal("Main", "Home");
        profiles.Cards.Should().OnlyContain(card => !card.IsLocked && !card.IsDeleting);
        profiles.CanAdd.Should().BeTrue();
    }

    /// <summary>
    /// Verifies that the page leaves toward the chosen card: to the left for a card further right, to the right for one
    /// further left, and that the switch takes the colour of the chosen profile.
    /// </summary>
    [Fact]
    public void Direction_Follows_Card_Order()
    {
        var first = _catalog.Create("First", ProfileColor.Blue);
        _catalog.Create("Second", ProfileColor.Green);
        var third = _catalog.Create("Third", ProfileColor.Pink);
        var profiles = Create();

        profiles.Reload(first.Id);
        profiles.BeginSwitch(third);

        profiles.Direction.Should().Be(SlideDirection.Left);
        profiles.TargetColor.Should().Be(ProfileColor.Pink);

        profiles.Reload(third.Id);
        profiles.BeginSwitch(first);

        profiles.Direction.Should().Be(SlideDirection.Right);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (IOException)
        {
            // Best effort cleanup.
        }
    }

    /// <summary>
    /// Creates the cards under test.
    /// </summary>
    /// <returns>The cards.</returns>
    private ProfilesViewModel Create() => new(TestTexts.English, _catalog, _dialogs, _deletion, profile =>
    {
        _switched.Add(profile);
        return Task.CompletedTask;
    });
}
