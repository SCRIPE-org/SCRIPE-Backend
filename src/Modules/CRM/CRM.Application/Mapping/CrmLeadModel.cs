namespace CRM.Application.Mapping;

/// <summary>
/// Flat Lead domain model structured for zero-allocation compile-time mapping via AstraFlow [AstraGenerateMapping].
/// Inherits directly from System.Object per AFM001 source generator invariants.
/// </summary>
public class CrmLeadModel
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string? Title { get; set; }
    public string? FirstName { get; set; }
    public string? LastName { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string? CompanyName { get; set; }
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public string Status { get; set; } = "New";
    public string? Source { get; set; }
    public decimal EstimatedValue { get; set; }
    public string Currency { get; set; } = "SAR";
    public string? Notes { get; set; }
    public string? StageKey { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
