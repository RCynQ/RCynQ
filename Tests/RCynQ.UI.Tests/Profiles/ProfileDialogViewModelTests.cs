using FluentAssertions;
using RCynQ.Core.Config.Profiles;
using RCynQ.Core.Enums;
using RCynQ.UI.ViewModels.Dialogs;

namespace RCynQ.UI.Tests.Profiles;

/// <summary>
/// Tests of <see cref="ProfileEditDialogViewModel"/> and <see cref="ProfileDeleteDialogViewModel"/>.
/// </summary>
public sealed class ProfileDialogViewModelTests
{
    /// <summary>
    /// Verifies that a name another profile has is refused with its reason, and the eight colours are offered.
    /// </summary>
    [Fact]
    public void Edit_Refuses_A_Taken_Name()
    {
        var dialog = new ProfileEditDialogViewModel(TestTexts.English, "Work", ProfileColor.Green, ["Main"], "ws-b", "/data");

        dialog.Name = "main";

        dialog.Error.Should().Be(TestTexts.English.Get("Profile.NameTaken"));
        dialog.CanSave.Should().BeFalse();
        dialog.SaveCommand.CanExecute(null).Should().BeFalse();
        dialog.Colors.Select(choice => choice.Color).Should().Equal(Enum.GetValues<ProfileColor>());
        dialog.SelectedColor.Should().Be(ProfileColor.Green);

        dialog.Name = "Work 2";

        dialog.Error.Should().BeNull();
        dialog.CanSave.Should().BeTrue();
    }

    /// <summary>
    /// Verifies that a new profile is offered a free name, so the dialog opens without an error.
    /// </summary>
    [Fact]
    public void New_Profile_Gets_A_Free_Name()
    {
        var taken = new[] { TestTexts.English.Format("Profile.NewName", 2) };

        var dialog = new ProfileEditDialogViewModel(TestTexts.English, null, ProfileColor.Purple, taken, null, null);

        dialog.IsNew.Should().BeTrue();
        dialog.Name.Should().Be(TestTexts.English.Format("Profile.NewName", 3));
        dialog.Error.Should().BeNull();
    }

    /// <summary>
    /// Verifies that the deletion starts only once the exact name of the profile is typed, and lists what goes and stays.
    /// </summary>
    [Fact]
    public void Delete_Needs_The_Exact_Name()
    {
        var profile = new ProfileInfo("aaaa0002", "Work", ProfileColor.Green, DateTimeOffset.UnixEpoch, "/profiles/aaaa0002");
        var dialog = new ProfileDeleteDialogViewModel(TestTexts.English, profile);

        dialog.CanDelete.Should().BeFalse();
        dialog.Confirmation = "work";
        dialog.CanDelete.Should().BeFalse("the name is compared exactly");
        dialog.Confirmation = " Work ";

        dialog.CanDelete.Should().BeTrue();
        dialog.DeleteCommand.CanExecute(null).Should().BeTrue();
        dialog.Title.Should().Be(TestTexts.English.Format("Profile.Delete.Title", "Work"));
        dialog.Removed.Should().HaveCount(5).And.Contain(TestTexts.English.Get("Profile.Delete.Keys"));
        dialog.Kept.Should().Contain(TestTexts.English.Get("Profile.Delete.KeepWorkingCopies"));
    }
}
