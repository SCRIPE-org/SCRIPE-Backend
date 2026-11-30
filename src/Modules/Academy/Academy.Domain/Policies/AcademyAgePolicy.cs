using Core.Domain.Utilities;

namespace Academy.Domain.Policies;

/// <summary>
/// Authoritative domain age calculations for SCRIPE Academy.
/// Delegates exact calendar age to Core's provider-agnostic <see cref="AgePolicy"/>.
/// </summary>
public static class AcademyAgePolicy
{
    /// <summary>
    /// Exact age for display and adult/minor (18) safeguarding gate.
    /// Never use CompetitionAge for the 18 threshold.
    /// Returns null if dateOfBirth is not set (default or DateOnly.MinValue).
    /// </summary>
    public static int? ExactAge(DateOnly? dateOfBirth, DateOnly asOfDate)
    {
        if (
            !dateOfBirth.HasValue
            || dateOfBirth.Value == default
            || dateOfBirth.Value == DateOnly.MinValue
        )
        {
            return null;
        }

        return AgePolicy.ExactAge(dateOfBirth.Value, asOfDate);
    }

    /// <summary>
    /// Overload for non-nullable DateOnly.
    /// </summary>
    public static int ExactAge(DateOnly dateOfBirth, DateOnly asOfDate)
    {
        return ExactAge((DateOnly?)dateOfBirth, asOfDate) ?? 0;
    }

    /// <summary>
    /// Competition age anchored to the SEASON's reference year (Option A - birth year standard).
    /// Used strictly for group eligibility.
    /// Returns null if dateOfBirth is not set (default or DateOnly.MinValue).
    /// </summary>
    public static int? CompetitionAge(DateOnly? dateOfBirth, int seasonReferenceYear)
    {
        if (
            !dateOfBirth.HasValue
            || dateOfBirth.Value == default
            || dateOfBirth.Value == DateOnly.MinValue
        )
        {
            return null;
        }

        return seasonReferenceYear - dateOfBirth.Value.Year;
    }

    /// <summary>
    /// Overload for non-nullable DateOnly.
    /// </summary>
    public static int CompetitionAge(DateOnly dateOfBirth, int seasonReferenceYear)
    {
        return CompetitionAge((DateOnly?)dateOfBirth, seasonReferenceYear) ?? 0;
    }

    /// <summary>
    /// Computes the competition reference year for a season.
    /// For seasons spanning year-end (e.g. Sept 2026 to June 2027), the competition reference year
    /// is anchored to the conclusion year (EndDate.Year).
    /// If StartDate and EndDate fall in the same calendar year, StartDate.Year is used.
    /// </summary>
    public static int SeasonReferenceYear(DateOnly startDate, DateOnly endDate)
    {
        return endDate.Year > startDate.Year ? endDate.Year : startDate.Year;
    }
}
