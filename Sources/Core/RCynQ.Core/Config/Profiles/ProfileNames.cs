namespace RCynQ.Core.Config.Profiles;

/// <summary>
/// The rules of a profile name: what the user may call a profile.
/// </summary>
public static class ProfileNames
{
    /// <summary>
    /// The longest name, in characters, after the spaces around it are trimmed.
    /// </summary>
    public const int MAX_LENGTH = 40;

    /// <summary>
    /// Checks a profile name.
    /// </summary>
    /// <param name="name">The name as typed; the spaces around it do not count.</param>
    /// <param name="takenNames">The names of the other profiles, compared without regard to case.</param>
    /// <returns>
    /// <see langword="null"/> for a good name; otherwise the key of the text that explains why it is refused:
    /// <c>Profile.NameEmpty</c>, <c>Profile.NameTooLong</c>, <c>Profile.NameInvalid</c> or <c>Profile.NameTaken</c>.
    /// </returns>
    public static string? Validate(string? name, IEnumerable<string> takenNames)
    {
        ArgumentNullException.ThrowIfNull(takenNames);

        var trimmed = name?.Trim() ?? string.Empty;
        if (trimmed.Length == 0)
        {
            return "Profile.NameEmpty";
        }

        if (trimmed.Length > MAX_LENGTH)
        {
            return "Profile.NameTooLong";
        }

        if (trimmed.Any(char.IsControl))
        {
            return "Profile.NameInvalid";
        }

        return takenNames.Any(taken => string.Equals(taken?.Trim(), trimmed, StringComparison.CurrentCultureIgnoreCase))
            ? "Profile.NameTaken"
            : null;
    }
}
