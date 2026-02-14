using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Messaging;
using Core.Domain.Entities;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Handler for admin impersonation.
/// Generates lean JWT for the target admin and primes their permission cache.
/// </summary>
public sealed class ImpersonateAdminCommandHandler
    : ICommandHandler<ImpersonateAdminCommand, ImpersonateAdminResponse>
{
    private readonly IAdminRepository _adminRepository;
    private readonly IJwtService _jwtService;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IAuditService _auditService;
    private readonly ICurrentUser _currentUser;
    private readonly IAdminSecurityService _adminSecurityService;
    private readonly IAdminPermissionCache _permissionCache;
    private readonly ILocalizer _l;

    public ImpersonateAdminCommandHandler(
        IAdminRepository adminRepository,
        IJwtService jwtService,
        IIdEncryptionService idEncryption,
        IAuditService auditService,
        ICurrentUser currentUser,
        IAdminSecurityService adminSecurityService,
        IAdminPermissionCache permissionCache,
        ILocalizer localizer
    )
    {
        _adminRepository = adminRepository;
        _jwtService = jwtService;
        _idEncryption = idEncryption;
        _auditService = auditService;
        _currentUser = currentUser;
        _adminSecurityService = adminSecurityService;
        _permissionCache = permissionCache;
        _l = localizer;
    }

    public async Task<Result<ImpersonateAdminResponse>> Handle(
        ImpersonateAdminCommand request,
        CancellationToken ct
    )
    {
        // 1. Validate Target Admin
        var decryptedId = _idEncryption.Decrypt(request.AdminId);

        // Use GetWithRolesAsync to ensure permissions can be generated
        var admin = await _adminRepository.GetWithRolesAsync(decryptedId, ct);

        if (admin == null)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));
        }

        // Security: Prevent accessing admins from other tenants (IDOR protection)
        if (_currentUser.TenantId.HasValue && admin.TenantId != _currentUser.TenantId)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin")); // Mask existence
        }

        if (!admin.IsActive)
        {
            return Error.Validation(
                ErrorCodes.AdminCannotImpersonate,
                _l["admin.cannotImpersonateInactive"]
            );
        }

        // 2. Extract token data using the shared security service
        var tokenData = _adminSecurityService.ExtractTokenData(admin);

        // 3. Prime the permission cache for the impersonated admin
        _permissionCache.PrimeCache(
            admin.Id,
            tokenData.Roles,
            tokenData.Permissions,
            tokenData.RestrictedFields,
            tokenData.PermissionScopes
        );

        // 4. Generate lean JWT (identity claims only)
        var token = _jwtService.GenerateAdminToken(
            admin.Id,
            admin.Username,
            tokenData.TenantId,
            tokenData.HierarchyPath
        );

        // 5. Log Audit Event
        var impersonatorId = _currentUser.Id;
        var impersonatorName = _currentUser.Username;

        await _auditService.WriteLogAsync(
            new AuditLog
            {
                EventType = "Impersonate",
                EntityType = "Admin",
                EntityId = request.AdminId,
                Metadata =
                    $"{{ \"details\": \"Admin '{impersonatorName}' impersonated '{admin.Username}'\" }}",
                UserId = impersonatorId,
                Username = impersonatorName,
                IsAdmin = _currentUser.IsAdmin,
                Timestamp = DateTime.UtcNow,
            },
            ct
        );

        // 6. Return Response
        return new ImpersonateAdminResponse(
            token,
            DateTime.UtcNow.AddMinutes(60).ToString("O"),
            request.AdminId
        );
    }
}
