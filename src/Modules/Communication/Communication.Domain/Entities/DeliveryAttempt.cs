using System.ComponentModel.DataAnnotations;

namespace Communication.Domain.Entities;

public class DeliveryAttempt : AuditableEntity<Guid>
{
    public Guid SentEmailLogId { get; set; }
    public int AttemptNumber { get; set; }
    public DateTime AttemptedAt { get; set; }

    [MaxLength(50)]
    public string? ResultCode { get; set; }

    public string? ResultMessage { get; set; }
    public bool IsSuccessful { get; set; }

    // Navigation
    public virtual SentEmailLog SentEmailLog { get; set; } = null!;
}
