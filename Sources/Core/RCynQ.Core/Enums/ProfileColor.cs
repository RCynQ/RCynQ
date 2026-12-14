using System.Text.Json.Serialization;

namespace RCynQ.Core.Enums;

/// <summary>
/// The colour of a Workstation profile: the stripe of its card and the accent of the window while it is active.
/// </summary>
/// <remarks>
/// The colours are a fixed palette; the user interface maps each to its shade. The names are stored in
/// <c>profile.json</c>, so they never change.
/// </remarks>
[JsonConverter(typeof(JsonStringEnumConverter<ProfileColor>))]
public enum ProfileColor
{
    /// <summary>Blue, the colour of the first profile.</summary>
    Blue = 0,

    /// <summary>Green.</summary>
    Green = 1,

    /// <summary>Amber.</summary>
    Amber = 2,

    /// <summary>Red.</summary>
    Red = 3,

    /// <summary>Purple.</summary>
    Purple = 4,

    /// <summary>Teal.</summary>
    Teal = 5,

    /// <summary>Pink.</summary>
    Pink = 6,

    /// <summary>Gray, given to a profile folder that lost its description.</summary>
    Gray = 7
}
