using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Entities;
using Identity.Application.Abstractions;
using Identity.Application.Services;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.User;

/// <summary>
/// Executes the business operations for processing the <see cref="BulkDeleteUsersCommand"/> command.
/// Coordinates mutations and saves modifications into repository storage.
/// </summary>
public sealed class BulkDeleteUsersCommandHandler
    : IRequestHandler<BulkDeleteUsersCommand, Result<int>>
{
    private readonly IUserRepository _userRepository;
    private readonly IAuditService _auditService;
    private readonly IUserPermissionCache _permissionCache;
    private readonly IDataScopeService _dataScopeService;
    private readonly IIdEncryptionService? _idEncryption;
    private readonly ILocalizer? _l;

    /// <summary>
    /// Initializes a new instance of the <see cref="BulkDeleteUsersCommandHandler"/> class.
    /// </summary>
    public BulkDeleteUsersCommandHandler(
        IUserRepository userRepository,
        IAuditService auditService,
        IUserPermissionCache permissionCache,
        IDataScopeService dataScopeService,
        IIdEncryptionService? idEncryption = null,
        ILocalizer? localizer = null
    )
    {
        _userRepository = userRepository;
        _auditService = auditService;
        _permissionCache = permissionCache;
        _dataScopeService = dataScopeService;
        _idEncryption = idEncryption;
        _l = localizer;
    }

    /// <summary>
    /// Handles the bulk delete users operation.
    /// </summary>
    public async Task<Result<int>> Handle(BulkDeleteUsersCommand request, CancellationToken ct)
    {
        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
            "users.delete",
            ct
        );

        IReadOnlyList<Guid>? scopedTenantIds = accessibleTenantIds;
        if (!string.IsNullOrWhiteSpace(request.TenantId))
        {
            if (
                !EncryptedIdListResolver.TryResolveOptional(
                    request.TenantId,
                    _idEncryption,
                    out var requestedTenantId
                ) || !requestedTenantId.HasValue
            )
            {
                return Error.Validation(
                    ErrorCodes.InvalidId,
                    _l is not null
                        ? _l["entity.invalidId", new { entity = _l.Entity("tenant") }]
                        : "Invalid tenant identifier."
                );
            }

            if (
                accessibleTenantIds is not null
                && !accessibleTenantIds.Contains(requestedTenantId.Value)
            )
            {
                return 0;
            }

            scopedTenantIds = [requestedTenantId.Value];
        }

        var count = await _userRepository.BulkDeleteAsync(
            request.Ids,
            request.Search,
            request.IsActive,
            scopedTenantIds,
            ct
        );

        // Immediately revoke all cached permissions (individual IDs not available)
        if (count > 0)
        {
            _permissionCache.InvalidateAll();
        }

        await _auditService.LogSecurityEventAsync(
            AuditEventTypes.BulkUserDelete,
            System.Text.Json.JsonSerializer.Serialize(
                new { DeletedCount = count, HasSpecificIds = request.Ids != null }
            ),
            ct
        );

        return count;
    }
}
