using Core.Domain.Abstractions;
using Core.Domain.Primitives;
using Hrms.Domain.Enums;

namespace Hrms.Domain.Entities;

/// <summary>
/// Recruitment document attached to a candidate (CV, portfolio, ID copy, certificate).
/// </summary>
public class CandidateDocument : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }

    public Guid CandidateId { get; set; }

    public virtual Candidate Candidate { get; set; } = null!;

    public CandidateDocumentType DocumentType { get; set; } = CandidateDocumentType.CV;

    public string Title { get; set; } = string.Empty;

    public string DocumentMediaId { get; set; } = string.Empty;

    public string FileName { get; set; } = string.Empty;

    public long? FileSize { get; set; }

    public string? MimeType { get; set; }
}
