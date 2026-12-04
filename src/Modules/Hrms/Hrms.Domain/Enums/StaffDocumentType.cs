namespace Hrms.Domain.Enums;

/// <summary>
/// Classified employee document types
/// </summary>
public enum StaffDocumentType
{
    NationalId = 0,
    Passport = 1,
    EducationalDegree = 2,
    Contract = 3,
    WorkPermit = 4,
    MedicalFitness = 5,
    CriminalRecordCheck = 6,
    SocialInsuranceForm = 7,
    TaxDocument = 8,
    Other = 99,
}
