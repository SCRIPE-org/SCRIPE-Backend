using Core.Application.Common;
using Core.Application.Messaging;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Application.Options;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Options;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Handler for admin login command
/// </summary>
public sealed class AdminLoginCommandHandler : ICommandHandler<AdminLoginCommand, TokenResponse>
{
    private readonly IAdminRepository _adminRepository;
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IJwtService _jwtService;
    private readonly IUnitOfWork _unitOfWork;
    private readonly SecurityOptions _securityOptions;

    public AdminLoginCommandHandler(
        IAdminRepository adminRepository,
        IRefreshTokenRepository refreshTokenRepository,
        IPasswordHasher passwordHasher,
        IJwtService jwtService,
        IUnitOfWork unitOfWork,
        IOptions<SecurityOptions> securityOptions
    )
    {
        _adminRepository = adminRepository;
        _refreshTokenRepository = refreshTokenRepository;
        _passwordHasher = passwordHasher;
        _jwtService = jwtService;
        _unitOfWork = unitOfWork;
        _securityOptions = securityOptions.Value;
    }

    public async Task<Result<TokenResponse>> Handle(AdminLoginCommand request, CancellationToken ct)
    {
        // Find admin by username
        var admin = await _adminRepository.GetByUsernameAsync(request.Username, ct);
        if (admin == null)
        {
            return Error.Unauthorized("Invalid username or password");
        }

        // Check if locked out
        if (admin.LockoutEnd.HasValue && admin.LockoutEnd > DateTime.UtcNow)
        {
            return Error.Unauthorized($"Account is locked until {admin.LockoutEnd:g}");
        }

        // Verify password
        if (!_passwordHasher.Verify(request.Password, admin.PasswordHash))
        {
            // Record failed attempt
            admin.FailedLoginAttempts++;
            if (admin.FailedLoginAttempts >= _securityOptions.MaxFailedAttempts)
            {
                admin.LockoutEnd = DateTime.UtcNow.AddMinutes(_securityOptions.LockoutMinutes);
            }
            await _unitOfWork.SaveChangesAsync(ct);

            return Error.Unauthorized("Invalid username or password");
        }

        // Check if 2FA is enabled - return challenge instead of tokens
        if (admin.IsTwoFactorEnabled)
        {
            return new TokenResponse(
                AccessToken: null!,
                RefreshToken: null!,
                ExpiresAt: DateTime.MinValue,
                Requires2FA: true
            );
        }

        // Get admin with roles for token generation
        var adminWithRoles = await _adminRepository.GetWithRolesAsync(admin.Id, ct);

        // Extract roles and permissions
        var roles =
            adminWithRoles
                ?.AdminRoles.Where(ar => ar.IsActive && !ar.IsDeleted)
                .Where(ar => !ar.ExpiresAt.HasValue || ar.ExpiresAt > DateTime.UtcNow)
                .Select(ar => ar.Role.Code)
                .Distinct()
                .ToList() ?? [];

        var permissions =
            adminWithRoles
                ?.AdminRoles.Where(ar => ar.IsActive && !ar.IsDeleted)
                .Where(ar => !ar.ExpiresAt.HasValue || ar.ExpiresAt > DateTime.UtcNow)
                .SelectMany(ar => ar.Role.RolePermissions)
                .Select(rp => $"{rp.Permission.Resource}.{rp.Permission.Action}")
                .Distinct()
                .ToList() ?? [];

        // Extract restricted fields from role permissions for field-level security
        // Extract restricted fields for field-level security
        var restrictedFields = adminWithRoles
            ?.AdminRoles.Where(ar => ar.IsActive && !ar.IsDeleted)
            .Where(ar => !ar.ExpiresAt.HasValue || ar.ExpiresAt > DateTime.UtcNow)
            .SelectMany(ar => ar.Role.RolePermissions)
            .Where(rp => !string.IsNullOrEmpty(rp.RestrictedFieldsJson))
            .GroupBy(rp => rp.Permission.Resource)
            .ToDictionary(
                g => g.Key,
                g => g.SelectMany(rp => ParseRestrictedFields(rp.RestrictedFieldsJson)).Distinct().ToList()
            ) ?? [];

        // Extract permission scope overrides for permission-level scoping
        // Key: permission code (resource.action), Value: scope override (e.g., "all_tenants", "own_tenant")
        var permissionScopes = adminWithRoles
            ?.AdminRoles.Where(ar => ar.IsActive && !ar.IsDeleted)
            .Where(ar => !ar.ExpiresAt.HasValue || ar.ExpiresAt > DateTime.UtcNow)
            .SelectMany(ar => ar.Role.RolePermissions)
            .Where(rp => !string.IsNullOrEmpty(rp.ScopeOverride))
            .GroupBy(rp => $"{rp.Permission.Resource}.{rp.Permission.Action}")
            .ToDictionary(
                g => g.Key,
                // Use the "widest" scope if multiple roles grant different scopes
                g => GetWidestScope(g.Select(rp => rp.ScopeOverride!).ToList())
            ) ?? new Dictionary<string, string>();


        // Get primary role using Priority (higher = more important)
        // First, find the highest priority role with a tenant
        var primaryAdminRole = adminWithRoles
            ?.AdminRoles
            .Where(ar => ar.IsActive && !ar.IsDeleted && ar.TenantId.HasValue)
            .Where(ar => !ar.ExpiresAt.HasValue || ar.ExpiresAt > DateTime.UtcNow)
            .OrderByDescending(ar => ar.Role.Priority)
            .FirstOrDefault();
        
        var tenantId = primaryAdminRole?.TenantId;
        
        // For hierarchy path, find highest priority role with InheritToChildren = true
        string? hierarchyPath = null;
        var hierarchyRole = adminWithRoles
            ?.AdminRoles
            .Where(ar => ar.IsActive && !ar.IsDeleted && ar.InheritToChildren && ar.Tenant != null)
            .Where(ar => !ar.ExpiresAt.HasValue || ar.ExpiresAt > DateTime.UtcNow)
            .OrderByDescending(ar => ar.Role.Priority)
            .FirstOrDefault();
            
        if (hierarchyRole?.Tenant != null)
        {
            hierarchyPath = hierarchyRole.Tenant.HierarchyPath;
        }

        // Generate tokens
        var accessToken = _jwtService.GenerateAdminToken(
            admin.Id,
            admin.Username,
            roles,
            permissions,
            tenantId,
            hierarchyPath,
            restrictedFields,
            permissionScopes
        );
        var refreshTokenValue = _jwtService.GenerateRefreshToken();

        // Create refresh token entity
        var refreshToken = new RefreshToken
        {
            Id = Guid.NewGuid(),
            AdminId = admin.Id,
            Token = refreshTokenValue,
            CreatedAt = DateTime.UtcNow,
            ExpiresAt = DateTime.UtcNow.AddDays(7),
            DeviceInfo = request.DeviceInfo,
            IpAddress = request.IpAddress,
            IsActive = true,
        };

        await _refreshTokenRepository.AddAsync(refreshToken, ct);

        // Update admin login info
        admin.LastLoginAt = DateTime.UtcNow;
        admin.FailedLoginAttempts = 0;
        admin.LockoutEnd = null;

        await _unitOfWork.SaveChangesAsync(ct);

        return new TokenResponse(
            AccessToken: accessToken,
            RefreshToken: refreshTokenValue,
            ExpiresAt: DateTime.UtcNow.AddHours(1)
        );
    }

    /// <summary>
    /// Parse restricted fields from JSON string
    /// </summary>
    private static IEnumerable<string> ParseRestrictedFields(string? json)
    {
        if (string.IsNullOrEmpty(json))
            return [];

        try
        {
            return System.Text.Json.JsonSerializer.Deserialize<List<string>>(json) ?? [];
        }
        catch
        {
            return [];
        }
    }

    /// <summary>
    /// Determines the "widest" scope when multiple scopes are assigned.
    /// Scope hierarchy: all_tenants > hierarchy > own_tenant > own
    /// </summary>
    private static string GetWidestScope(List<string> scopes)
    {
        // Define scope priority (higher = wider access)
        var scopePriority = new Dictionary<string, int>
        {
            ["own"] = 1,
            ["own_tenant"] = 2,
            ["hierarchy"] = 3,
            ["all_tenants"] = 4
        };

        return scopes
            .OrderByDescending(s => scopePriority.TryGetValue(s, out var p) ? p : 0)
            .FirstOrDefault() ?? "own_tenant";
    }
}
