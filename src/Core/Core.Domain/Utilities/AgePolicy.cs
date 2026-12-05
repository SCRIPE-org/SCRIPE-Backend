namespace Core.Domain.Utilities;

/// <summary>
/// Provider-agnostic calendar age calculations used across modules.
/// </summary>
public static class AgePolicy
{
    /// <summary>
    /// Computes completed calendar years between <paramref name="dateOfBirth"/> and <paramref name="asOfDate"/>,
    /// returning <see langword="null"/> when the date of birth is absent or <see cref="DateOnly.MinValue"/>.
    /// </summary>
    public static int? ExactAge(DateOnly? dateOfBirth, DateOnly asOfDate)
    {
        if (!dateOfBirth.HasValue || dateOfBirth.Value == DateOnly.MinValue)
        {
            return null;
        }

        var dob = dateOfBirth.Value;
        if (dob > asOfDate)
        {
            return 0;
        }

        var age = asOfDate.Year - dob.Year;
        if (asOfDate < dob.AddYears(age))
        {
            age--;
        }

        return Math.Max(0, age);
    }

    /// <summary>
    /// Computes completed calendar years between <paramref name="dateOfBirth"/> and <paramref name="asOfDate"/>.
    /// </summary>
    public static int ExactAge(DateOnly dateOfBirth, DateOnly asOfDate) =>
        ExactAge((DateOnly?)dateOfBirth, asOfDate) ?? 0;

    /// <summary>
    /// Determines whether an individual with the given optional <paramref name="dateOfBirth"/> is younger
    /// than <paramref name="adultAge"/> on <paramref name="asOfDate"/>. Returns <see langword="false"/>
    /// when <paramref name="dateOfBirth"/> is unknown or <see cref="DateOnly.MinValue"/>.
    /// </summary>
    public static bool IsMinor(DateOnly? dateOfBirth, DateOnly asOfDate, int adultAge = 18)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(adultAge);
        return ExactAge(dateOfBirth, asOfDate) is { } age && age < adultAge;
    }

    /// <summary>
    /// Determines whether an individual with the given <paramref name="dateOfBirth"/> is younger
    /// than <paramref name="adultAge"/> on <paramref name="asOfDate"/>. Returns <see langword="false"/>
    /// when <paramref name="dateOfBirth"/> is <see cref="DateOnly.MinValue"/>.
    /// </summary>
    public static bool IsMinor(DateOnly dateOfBirth, DateOnly asOfDate, int adultAge = 18) =>
        IsMinor((DateOnly?)dateOfBirth, asOfDate, adultAge);
}
