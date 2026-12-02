using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.DTOs;
using CustomFields.Domain.Interfaces;

namespace CustomFields.Application.Queries;

/// <summary>
/// Query handler returning paginated cryptographic audit events for a tenant.
/// </summary>
public sealed class GetEncryptionAuditLogsQueryHandler
    : IRequestHandler<GetEncryptionAuditLogsQuery, Result<PagedResult<EncryptionAuditLogDto>>>
{
    private readonly IEncryptionAuditLogRepository _auditRepo;
    private readonly ITenantInfoResolver _tenantResolver;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;

    public GetEncryptionAuditLogsQueryHandler(
        IEncryptionAuditLogRepository auditRepo,
        ITenantInfoResolver tenantResolver,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        ILocalizer localizer
    )
    {
        _auditRepo = auditRepo;
        _tenantResolver = tenantResolver;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _l = localizer;
    }

    public async Task<Result<PagedResult<EncryptionAuditLogDto>>> Handle(
        GetEncryptionAuditLogsQuery request,
        CancellationToken ct
    )
    {
        Guid? targetTenantId = null;

        if (!string.IsNullOrWhiteSpace(request.TenantCode))
        {
            var tenant = await _tenantResolver.GetByCodeAsync(request.TenantCode, ct);
            if (tenant is null)
            {
                return Error.NotFound(
                    ErrorCodes.NotFound,
                    _l["customFields.tenantNotFound", "Tenant not found."]
                );
            }
            targetTenantId = tenant.Id;
        }
        else if (_currentUser.EffectiveTenantId.HasValue)
        {
            targetTenantId = _currentUser.EffectiveTenantId.Value;
        }

        var (items, totalCount) = await _auditRepo.GetPagedLogsAsync(
            targetTenantId,
            null,
            null,
            request.Page,
            request.PageSize,
            ct
        );

        var dtos = items
            .Select(x => new EncryptionAuditLogDto(
                Id: _idEncryption.Encrypt(x.Id),
                TenantCode: x.TenantCode,
                FieldDefinitionId: _idEncryption.Encrypt(x.FieldDefinitionId),
                EntityId: _idEncryption.Encrypt(x.EntityId),
                Action: x.Action,
                PlatformKeyId: (uint)x.PlatformKeyId,
                TenantKeyVersion: (ushort)x.TenantKeyVersion,
                ActorId: x.ActorId,
                IpAddress: x.IpAddress,
                UserAgent: x.UserAgent,
                Timestamp: x.Timestamp
            ))
            .ToList();

        return new PagedResult<EncryptionAuditLogDto>(
            dtos,
            totalCount,
            request.Page,
            request.PageSize
        );
    }
}
