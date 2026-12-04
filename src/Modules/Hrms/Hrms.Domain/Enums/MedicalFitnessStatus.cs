namespace Hrms.Domain.Enums;

/// <summary>
/// Employee medical fitness for work classification (occupational readiness only, no clinical notes)
/// </summary>
public enum MedicalFitnessStatus
{
    Fit = 0,
    FitWithRestrictions = 1,
    Unfit = 2,
    UnderReview = 3,
    NotSpecified = 4,
}
