using System.ComponentModel.DataAnnotations;
using Communication.Domain.Enums;

namespace Communication.Domain.Entities;

/// <summary>
/// Represents the ChannelConfiguration type.
/// </summary>
public class ChannelConfiguration : AuditableEntity<Guid>
{
    public Guid TenantId { get; set; }
    public MessageChannel Channel { get; set; }

    [Required]
    [MaxLength(50)]
    public string Provider { get; set; } = string.Empty;

    [AuditRedacted]
    public string ConfigurationJson { get; set; } = string.Empty; // Encrypted config settings
    public new bool IsActive { get; set; }
    public DateTime? LastTestedAt { get; set; }

    [MaxLength(200)]
    public string? TestStatus { get; set; }
}
