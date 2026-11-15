namespace Academy.Domain.Policies;

/// <summary>
/// Authoritative domain age calculations for SCRIPE Academy.
/// </summary>
public static class AcademyAgePolicy
{
    /// <summary>
    /// Exact age for display and adult/minor (18) safeguarding gate.
    /// Never use CompetitionAge for the 18 threshold.
    /// </summary>
    public static int ExactAge(DateOnly dateOfBirth, DateOnly asOfDate)
    {
        int age = asOfDate.Year - dateOfBirth.Year;
        if (asOfDate < dateOfBirth.AddYears(age))
        {
            age--;
        }
        return Math.Max(0, age);
    }

    /// <summary>
    /// Competition age anchored to the SEASON's reference year (Option A - birth year standard).
    /// Used strictly for group eligibility.
    /// </summary>
    public static int CompetitionAge(DateOnly dateOfBirth, int seasonReferenceYear)
    {
        return seasonReferenceYear - dateOfBirth.Year;
    }
}
