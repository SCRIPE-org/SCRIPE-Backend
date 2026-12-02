using Core.Application.Abstractions;
using Core.Application.Common;

namespace Identity.Application.Queries.Audit;

/// <summary>
/// Get a single audit log entry with full detail (old/new values).
/// </summary>
public sealed record GetAuditLogDetailQuery(Guid Id) : IQuery<Result<AuditLogDetailResponse>>;
