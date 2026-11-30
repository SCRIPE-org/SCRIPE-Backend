namespace Academy.Domain.Entities;

/// <summary>
/// Sequence tracker for tenant-scoped, monotonic, human-readable Academy Athlete numbers.
/// e.g. TenantId -> LastNumber (1 => ATH-00001).
/// </summary>
public sealed class AthleteNumberSequence
{
    public Guid TenantId { get; set; }
    public int LastNumber { get; set; }
}
