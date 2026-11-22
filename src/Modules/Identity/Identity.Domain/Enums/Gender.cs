namespace Identity.Domain.Enums;

/// <summary>
/// Gender options for user and profile demographics.
/// </summary>
public enum Gender
{
    /// <summary>
    /// Male gender option.
    /// </summary>
    Male = 1,

    /// <summary>
    /// Female gender option.
    /// </summary>
    Female = 2,

    /// <summary>
    /// Other or non-binary gender option.
    /// </summary>
    Other = 3,

    /// <summary>
    /// Indicates the user prefers not to disclose their gender.
    /// </summary>
    PreferNotToSay = 4,
}
