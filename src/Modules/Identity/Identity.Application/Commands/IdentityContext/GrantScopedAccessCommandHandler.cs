using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Events;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Domain.Entities;
using Identity.Domain.Events;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.IdentityContext;

/// <summary>
/// Represents the GrantScopedAccessCommandHandler type.
/// </summary>
public sealed class GrantScopedAccessCommandHandler
    : IRequestHandler<GrantScopedAccessCommand, Result<string>>
{
    private static readonly string[] ValidScopes =
    [
        "own",
        "own_tenant",
        "hierarchy",
        "all_tenants",
    ];

    private readonly IScopeGrantRepository _scopeGrants;
    private readonly IPermissionRepository _permissions;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IAdminPermissionCache _permissionCache;
    private readonly IPublisher _publisher;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of the <see cref="GrantScopedAccessCommandHandler"/> class.
    /// </summary>
    public GrantScopedAccessCommandHandler(
        IScopeGrantRepository scopeGrants,
        IPermissionRepository permissions,
        IIdentityUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        IAdminPermissionCache permissionCache,
        IPublisher publisher,
        ILocalizer l
    )
    {
        _scopeGrants = scopeGrants;
        _permissions = permissions;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _permissionCache = permissionCache;
        _publisher = publisher;
        _l = l;
    }

    /// <summary>
    /// Handles the grant scoped access operation.
    /// </summary>
    public async Task<Result<string>> Handle(GrantScopedAccessCommand request, CancellationToken ct)
    {
        if (!_currentUser.Id.HasValue)
        {
            return Error.Unauthorized();
        }

        if (!ValidScopes.Contains(request.Scope))
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                _l["validation.invalidValue", new { field = "Scope" }]
            );
        }

        var adminIdDecrypted = _idEncryption.TryDecrypt(request.AdminId);
        if (adminIdDecrypted is null || adminIdDecrypted == Guid.Empty)
        {
            return Error.Validation(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("admin") }]
            );
        }
        var adminId = adminIdDecrypted.Value;

        var permission = await _permissions.GetByCodeAsync(
            request.PermissionResource,
            request.PermissionAction,
            ct
        );
        if (permission is null)
        {
            return Error.NotFound(
                ErrorCodes.NotFound,
                _l["entity.notFound", new { entity = _l.Entity("permission") }]
            );
        }

        var grant = new ScopeGrant
        {
            AdminId = adminId,
            PermissionId = permission.Id,
            Scope = request.Scope,
            Reason = request.Reason,
            GrantedAt = DateTime.UtcNow,
            ExpiresAt = request.ExpiresAt,
            GrantedByAdminId = _currentUser.Id.Value,
        };

        await _scopeGrants.AddAsync(grant, ct);
        await _unitOfWork.SaveChangesAsync(ct);
        _permissionCache.InvalidateAdmin(adminId);

        await _publisher.Publish(
            new DomainEventNotification<ScopedAccessGrantedEvent>(
                new ScopedAccessGrantedEvent(
                    AdminId: adminId,
                    PermissionId: permission.Id,
                    Scope: request.Scope,
                    GrantedByAdminId: _currentUser.Id.Value,
                    ExpiresAt: request.ExpiresAt
                )
            ),
            ct
        );

        return _idEncryption.Encrypt(grant.Id);
    }
}
