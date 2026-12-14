using RCynQ.Core.Enums;

namespace RCynQ.Core.Config.Profiles;

/// <summary>
/// The profiles after loading: there is always at least one, and one of them is active.
/// </summary>
/// <param name="Profiles">The profiles in the order they were made.</param>
/// <param name="Active">The active profile, one of <paramref name="Profiles"/>.</param>
/// <param name="Notice">What loading had to do on its own.</param>
public sealed record ProfileCatalogState(IReadOnlyList<ProfileInfo> Profiles, ProfileInfo Active, ProfileLoadNotice Notice);
