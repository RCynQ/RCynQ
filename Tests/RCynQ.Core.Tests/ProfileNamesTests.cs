using FluentAssertions;
using RCynQ.Core.Config.Profiles;

namespace RCynQ.Core.Tests;

/// <summary>
/// Tests of <see cref="ProfileNames"/>.
/// </summary>
public sealed class ProfileNamesTests
{
    /// <summary>
    /// Verifies that a blank name is refused.
    /// </summary>
    [Fact]
    public void Blank_Name_Is_Empty()
    {
        ProfileNames.Validate("  ", []).Should().Be("Profile.NameEmpty");
        ProfileNames.Validate(null, []).Should().Be("Profile.NameEmpty");
    }

    /// <summary>
    /// Verifies that a name longer than the limit is refused and one at the limit is accepted.
    /// </summary>
    [Fact]
    public void Long_Name_Is_Too_Long()
    {
        ProfileNames.Validate(new string('a', ProfileNames.MAX_LENGTH + 1), []).Should().Be("Profile.NameTooLong");
        ProfileNames.Validate(new string('a', ProfileNames.MAX_LENGTH), []).Should().BeNull();
        ProfileNames.Validate("  " + new string('a', ProfileNames.MAX_LENGTH) + "  ", []).Should().BeNull("the spaces around are trimmed");
    }

    /// <summary>
    /// Verifies that a control character is refused.
    /// </summary>
    [Fact]
    public void Control_Character_Is_Invalid()
    {
        ProfileNames.Validate("a\tb", []).Should().Be("Profile.NameInvalid");
    }

    /// <summary>
    /// Verifies that a name taken by another profile is refused without regard to case.
    /// </summary>
    [Fact]
    public void Taken_Name_Is_Refused_Ignoring_Case()
    {
        ProfileNames.Validate("основной", ["Основной"]).Should().Be("Profile.NameTaken");
        ProfileNames.Validate(" Основной ", ["основной"]).Should().Be("Profile.NameTaken");
    }

    /// <summary>
    /// Verifies that an ordinary free name is accepted.
    /// </summary>
    [Fact]
    public void Free_Name_Is_Accepted()
    {
        ProfileNames.Validate("Работа", ["Основной"]).Should().BeNull();
    }
}
