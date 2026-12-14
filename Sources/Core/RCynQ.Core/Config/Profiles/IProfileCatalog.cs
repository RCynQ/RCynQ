using RCynQ.Core.Enums;

namespace RCynQ.Core.Config.Profiles;

/// <summary>
/// The Workstation profiles of this installation: their folders, descriptions and which one is active.
/// </summary>
public interface IProfileCatalog
{
    /// <summary>
    /// Gets where the profiles live.
    /// </summary>
    ProfileLayout Layout { get; }

    /// <summary>
    /// Gets the identifier of the active profile as stored, or <see langword="null"/> when none was chosen yet. The
    /// profile may no longer exist.
    /// </summary>
    string? ActiveId { get; }

    /// <summary>
    /// Brings the profiles to a usable state and returns them; running it again changes nothing.
    /// </summary>
    /// <remarks>
    /// The configuration of a version without profiles becomes the default profile, with its data left where it is;
    /// without any profile the default one is made; when the active profile is gone the first remaining one is chosen.
    /// </remarks>
    /// <param name="defaultName">The name of the default profile, in the language of the application.</param>
    /// <returns>The profiles, the active one and what was done.</returns>
    ProfileCatalogState Load(string defaultName);

    /// <summary>
    /// Lists the profiles found on disk in the order they were made.
    /// </summary>
    /// <returns>The profiles.</returns>
    IReadOnlyList<ProfileInfo> List();

    /// <summary>
    /// Makes a new profile with a minimal node configuration that points to its own data folder.
    /// </summary>
    /// <param name="name">The name; checked by <see cref="ProfileNames.Validate"/>.</param>
    /// <param name="color">The colour.</param>
    /// <returns>The new profile.</returns>
    /// <exception cref="ArgumentException">The name is refused; the exception carries the text of the reason.</exception>
    ProfileInfo Create(string name, ProfileColor color);

    /// <summary>
    /// Renames and recolours a profile.
    /// </summary>
    /// <param name="id">The identifier of the profile.</param>
    /// <param name="name">The new name; checked against the other profiles.</param>
    /// <param name="color">The new colour.</param>
    /// <returns>The updated profile.</returns>
    /// <exception cref="ArgumentException">The name is refused or there is no such profile.</exception>
    ProfileInfo Update(string id, string name, ProfileColor color);

    /// <summary>
    /// Makes a profile the active one: the one the application starts with.
    /// </summary>
    /// <param name="id">The identifier of the profile.</param>
    void SetActive(string id);

    /// <summary>
    /// Deletes the folder of an inactive profile. Its data folder is erased separately, by the node reset.
    /// </summary>
    /// <param name="id">The identifier of the profile.</param>
    /// <exception cref="InvalidOperationException">The profile is the active one.</exception>
    void Remove(string id);
}
