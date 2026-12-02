using System.ComponentModel.DataAnnotations;

namespace Core.Domain.Entities;

/// <summary>
/// Durable atomic sequence counter scoped by tenant, logical sequence key, and reset period.
/// </summary>
public class CoreSequenceCounter
{
    /// <summary>Gets or sets the unique counter row identifier.</summary>
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>Gets or sets the owning tenant identifier (<see cref="Guid.Empty"/> for platform-wide sequences).</summary>
    public Guid TenantId { get; set; }

    /// <summary>Gets or sets the logical sequence name (e.g., <c>ACADEMY-ATHLETE</c>, <c>INV</c>).</summary>
    [Required]
    [MaxLength(128)]
    public string SequenceKey { get; set; } = null!;

    /// <summary>Gets or sets the active period bucket key (<c>ALL</c> for non-resetting counters, or UTC year <c>yyyy</c>).</summary>
    [Required]
    [MaxLength(16)]
    public string PeriodKey { get; set; } = "ALL";

    /// <summary>Gets or sets the highest issued sequence value in this bucket.</summary>
    public long LastNumber { get; set; }

    /// <summary>Gets or sets the UTC timestamp of the last atomic increment or floor adjustment.</summary>
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
}
