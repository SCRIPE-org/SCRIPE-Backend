using System.ComponentModel.DataAnnotations;
using Communication.Domain.Enums;

namespace Communication.Domain.Entities;

public class SentSmsLog : AuditableEntity<Guid>
{
    public Guid TenantId { get; set; }

    [Required]
    [MaxLength(50)]
    public string PhoneNumber { get; set; } = string.Empty;

    [Required]
    [MaxLength(1000)]
    public string Message { get; set; } = string.Empty;

    public DeliveryStatus DeliveryStatus { get; set; }
    public DateTime SentAt { get; set; }
    public DateTime? DeliveredAt { get; set; }
    public string? FailureReason { get; set; }
    public string? CorrelationId { get; set; }
}
