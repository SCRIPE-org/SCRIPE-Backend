using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using CustomFields.Application.DTOs;

namespace CustomFields.Application.Queries;

/// <summary>
/// Retrieves the cryptographic health, version state, and value distribution for a tenant.
/// </summary>
public sealed record GetTenantEncryptionStatusQuery(
    string? TenantCode = null
) : IQuery<Result<TenantEncryptionStatusDto>>;

/// <summary>
/// Retrieves current progress and status of a rewrap migration session.
/// </summary>
public sealed record GetMigrationSessionProgressQuery(
    string SessionId
) : IQuery<Result<MigrationSessionDto>>;

/// <summary>
/// Retrieves paginated cryptographic audit events for a tenant.
/// </summary>
public sealed record GetEncryptionAuditLogsQuery(
    string? TenantCode = null,
    int Page = 1,
    int PageSize = 20
) : IQuery<Result<PagedResult<EncryptionAuditLogDto>>>;

/// <summary>
/// Retrieves current status of the global platform keyring.
/// </summary>
public sealed record GetPlatformKeyringStatusQuery : IQuery<Result<PlatformKeyStatusDto>>;
