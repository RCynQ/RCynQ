namespace RCynQ.Core.Enums;

/// <summary>
/// What loading the Workstation profiles had to do on its own, so the user can be told.
/// </summary>
public enum ProfileLoadNotice
{
    /// <summary>The profiles were found as they were left.</summary>
    None = 0,

    /// <summary>There were no profiles: the default one was made, and the first setup opens.</summary>
    CreatedDefault = 1,

    /// <summary>The configuration of a version without profiles became the default profile.</summary>
    Migrated = 2,

    /// <summary>The folder of the active profile was gone: the first remaining profile opened instead.</summary>
    ActiveMissing = 3
}
