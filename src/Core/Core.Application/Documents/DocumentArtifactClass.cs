namespace Core.Application.Documents;

/// <summary>
/// Semantic classification of generated document and spreadsheet artifacts across SCRIPE.
/// Determines layout density, branding rules, and retention policies.
/// </summary>
public enum DocumentArtifactClass
{
    ExecutiveReport = 1,
    OperationalReport = 2,
    StructuredDataExport = 3,
    ImportTemplate = 4,
    RejectedWorkbook = 5,
    TransactionalDocument = 6,
    RawMachineData = 7,
}
