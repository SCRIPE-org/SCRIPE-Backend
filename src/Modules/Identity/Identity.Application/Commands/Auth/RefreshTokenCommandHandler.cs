using Core.Application.Common;
using Core.Application.Messaging;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Handler for refresh token command
/// </summary>
public sealed class RefreshTokenCommandHandler : ICommandHandler<RefreshTokenCommand, TokenResponse>
{
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly IAdminRepository _adminRepository;
    private readonly IUserRepository _userRepository;
    private readonly IJwtService _jwtService;
    private readonly IUnitOfWork _unitOfWork;

    public RefreshTokenCommandHandler(
        IRefreshTokenRepository refreshTokenRepository,
        IAdminRepository adminRepository,
        IUserRepository userRepository,
        IJwtService jwtService,
        IUnitOfWork unitOfWork
    )
    {
        _refreshTokenRepository = refreshTokenRepository;
        _adminRepository = adminRepository;
        _userRepository = userRepository;
        _jwtService = jwtService;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<TokenResponse>> Handle(
        RefreshTokenCommand request,
        CancellationToken ct
    )
    {
        var token = await _refreshTokenRepository.GetByTokenAsync(request.RefreshToken, ct);

        if (token == null)
            return Error.Unauthorized("Invalid refresh token");

        if (token.RevokedAt.HasValue)
            return Error.Unauthorized("Token has been revoked");

        if (token.ExpiresAt < DateTime.UtcNow)
            return Error.Unauthorized("Token has expired");

        token.RevokedAt = DateTime.UtcNow;
        token.RevokedReason = "Replaced by new token";

        string accessToken;
        string newRefreshTokenValue = _jwtService.GenerateRefreshToken();

        var newRefreshToken = new RefreshToken
        {
            Id = Guid.NewGuid(),
            AdminId = token.AdminId,
            UserId = token.UserId,
            Token = newRefreshTokenValue,
            CreatedAt = DateTime.UtcNow,
            ExpiresAt = DateTime.UtcNow.AddDays(7),
            DeviceInfo = request.DeviceInfo,
            IpAddress = request.IpAddress,
            IsActive = true,
        };

        token.ReplacedByToken = newRefreshTokenValue;

        if (token.AdminId.HasValue)
        {
            var admin = await _adminRepository.GetWithRolesAsync(token.AdminId.Value, ct);
            if (admin == null)
                return Error.Unauthorized("Admin not found");

            var roles = admin
                .AdminRoles.Where(ar => ar.IsActive && !ar.IsDeleted)
                .Where(ar => !ar.ExpiresAt.HasValue || ar.ExpiresAt > DateTime.UtcNow)
                .Select(ar => ar.Role.Code)
                .Distinct()
                .ToList();

            var permissions = admin
                .AdminRoles.Where(ar => ar.IsActive && !ar.IsDeleted)
                .Where(ar => !ar.ExpiresAt.HasValue || ar.ExpiresAt > DateTime.UtcNow)
                .SelectMany(ar => ar.Role.RolePermissions)
                .Select(rp => $"{rp.Permission.Resource}.{rp.Permission.Action}")
                .Distinct()
                .ToList();

            // Get primary role using Priority (higher = more important)
            var primaryAdminRole = admin
                .AdminRoles
                .Where(ar => ar.IsActive && !ar.IsDeleted && ar.TenantId.HasValue)
                .Where(ar => !ar.ExpiresAt.HasValue || ar.ExpiresAt > DateTime.UtcNow)
                .OrderByDescending(ar => ar.Role.Priority)
                .FirstOrDefault();
            var tenantId = primaryAdminRole?.TenantId;

            // For hierarchy path, find highest priority role with InheritToChildren = true
            string? hierarchyPath = null;
            var hierarchyRole = admin
                .AdminRoles
                .Where(ar => ar.IsActive && !ar.IsDeleted && ar.InheritToChildren && ar.Tenant != null)
                .Where(ar => !ar.ExpiresAt.HasValue || ar.ExpiresAt > DateTime.UtcNow)
                .OrderByDescending(ar => ar.Role.Priority)
                .FirstOrDefault();
                
            if (hierarchyRole?.Tenant != null)
            {
                hierarchyPath = hierarchyRole.Tenant.HierarchyPath;
            }

            // Extract restricted fields for field-level security
            // Extract restricted fields for field-level security
            var restrictedFields = admin
                .AdminRoles.Where(ar => ar.IsActive && !ar.IsDeleted)
                .Where(ar => !ar.ExpiresAt.HasValue || ar.ExpiresAt > DateTime.UtcNow)
                .SelectMany(ar => ar.Role.RolePermissions)
                .Where(rp => !string.IsNullOrEmpty(rp.RestrictedFieldsJson))
                .GroupBy(rp => rp.Permission.Resource)
                .ToDictionary(
                    g => g.Key,
                    g => g.SelectMany(rp => ParseRestrictedFields(rp.RestrictedFieldsJson)).Distinct().ToList()
                );

            // Extract permission scope overrides
            var permissionScopes = admin
                .AdminRoles.Where(ar => ar.IsActive && !ar.IsDeleted)
                .Where(ar => !ar.ExpiresAt.HasValue || ar.ExpiresAt > DateTime.UtcNow)
                .SelectMany(ar => ar.Role.RolePermissions)
                .Where(rp => !string.IsNullOrEmpty(rp.ScopeOverride))
                .GroupBy(rp => $"{rp.Permission.Resource}.{rp.Permission.Action}")
                .ToDictionary(
                    g => g.Key,
                    g => GetWidestScope(g.Select(rp => rp.ScopeOverride!).ToList())
                );

            accessToken = _jwtService.GenerateAdminToken(
                admin.Id,
                admin.Username,
                roles,
                permissions,
                tenantId,
                hierarchyPath,
                restrictedFields,
                permissionScopes
            );
        }
        else if (token.UserId.HasValue)
        {
            var user = await _userRepository.GetByIdAsync(token.UserId.Value, ct);
            if (user == null)
                return Error.Unauthorized("User not found");

            accessToken = _jwtService.GenerateUserToken(user.Id, user.Username);
        }
        else
        {
            return Error.Unauthorized("Invalid token");
        }

        await _refreshTokenRepository.AddAsync(newRefreshToken, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return new TokenResponse(
            AccessToken: accessToken,
            RefreshToken: newRefreshTokenValue,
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

    private static string GetWidestScope(List<string> scopes)
    {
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
