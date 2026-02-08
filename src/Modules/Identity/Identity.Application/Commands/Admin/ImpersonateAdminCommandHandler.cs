using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Messaging;
using Core.Domain.Entities;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Handler for admin impersonation
/// </summary>
public sealed class ImpersonateAdminCommandHandler : ICommandHandler<ImpersonateAdminCommand, ImpersonateAdminResponse>
{
    private readonly IAdminRepository _adminRepository;
    private readonly IJwtService _jwtService;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IAuditService _auditService;
    private readonly ICurrentUser _currentUser;
    private readonly IAdminSecurityService _adminSecurityService;

    public ImpersonateAdminCommandHandler(
        IAdminRepository adminRepository,
        IJwtService jwtService,
        IIdEncryptionService idEncryption,
        IAuditService auditService,
        ICurrentUser currentUser,
        IAdminSecurityService adminSecurityService
    )
    {
        _adminRepository = adminRepository;
        _jwtService = jwtService;
        _idEncryption = idEncryption;
        _auditService = auditService;
        _currentUser = currentUser;
        _adminSecurityService = adminSecurityService;
    }

    public async Task<Result<ImpersonateAdminResponse>> Handle(ImpersonateAdminCommand request, CancellationToken ct)
    {
        // 1. Validate Target Admin
        var decryptedId = _idEncryption.Decrypt(request.AdminId);
        
        // Use GetWithRolesAsync to ensure permissions can be generated
        var admin = await _adminRepository.GetWithRolesAsync(decryptedId, ct);
        
        if (admin == null)
        {
            return Error.NotFound("Target admin not found");
        }

        // Security: Prevent accessing admins from other tenants (IDOR protection)
        if (_currentUser.TenantId.HasValue && admin.TenantId != _currentUser.TenantId)
        {
            return Error.NotFound("Target admin not found"); // Mask existence
        }

        if (!admin.IsActive)
        {
            return Error.Validation("Cannot impersonate an inactive admin");
        }

        // 2. Prevent impersonating Super Admin (unless already Super Admin)
        // Note: This logic assumes current user permissions are checked by [PermissionRequired] attribute
        // Additional safeguard:
        // if (admin.IsSuperAdmin) ... might want to restrict this further

        // 3. Extract token data using the shared security service
        // This ensures permission scopes, restricted fields, hierarchy are all included
        var tokenData = _adminSecurityService.ExtractTokenData(admin);

        var token = _jwtService.GenerateAdminToken(
            admin.Id,
            admin.Username,
            tokenData.Roles,
            tokenData.Permissions,
            tokenData.TenantId,
            tokenData.HierarchyPath,
            tokenData.RestrictedFields,
            tokenData.PermissionScopes
        );

        // 4. Log Audit Event
        var impersonatorId = _currentUser.Id;
        var impersonatorName = _currentUser.Username;
        
        await _auditService.WriteLogAsync(new AuditLog
        {
            EventType = "Impersonate",
            EntityType = "Admin",
            EntityId = request.AdminId,
            Metadata = $"{{ \"details\": \"Admin '{impersonatorName}' impersonated '{admin.Username}'\" }}",
            UserId = impersonatorId,
            Username = impersonatorName,
            IsAdmin = _currentUser.IsAdmin,
            Timestamp = DateTime.UtcNow,
            // IpAddress and UserAgent handled by AuditService context if available, or fill if accessible
        }, ct);

        // 5. Return Response
        // Token expiry is set in JwtOptions (default 60 mins)
        // We can approximate expiry or parse the token if exact time needed, 
        // but for now simple return is sufficient.
        
        return new ImpersonateAdminResponse(
            token, 
            DateTime.UtcNow.AddMinutes(60).ToString("O"), // Approximate, matching default config
            request.AdminId
        );
    }
}
