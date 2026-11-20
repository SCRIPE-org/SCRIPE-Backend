using System.Security.Cryptography;
using System.Text;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Domain.Entities;

namespace Identity.Application.Commands.Tenant;

/// <summary>
/// Tenant, role, and initial super-admin persistence helpers for <see cref="CreateTenantCommandHandler"/>.
/// </summary>
public sealed partial class CreateTenantCommandHandler
{
    private async Task<Result<Identity.Domain.Entities.Admin>> PersistTenantGraphAsync(
        CreateTenantCommand request,
        Identity.Domain.Entities.Tenant tenant,
        Guid? resolvedParentId,
        string adminUsername,
        string tokenHash,
        DateTime tokenExpiry,
        CancellationToken ct
    )
    {
        Identity.Domain.Entities.Admin superAdminUser = null!;
        Error? quotaError = null;

        try
        {
            await _unitOfWork.ExecuteInTransactionAsync(
                async (cancellationToken) =>
                {
                    if (resolvedParentId.HasValue)
                    {
                        var quotaResult = await _quotaService.CanCreateSubTenantAsync(
                            resolvedParentId.Value,
                            cancellationToken
                        );
                        if (quotaResult.IsFailure)
                        {
                            quotaError = quotaResult.Error;
                            return;
                        }
                    }

                    await _tenantRepository.AddAsync(tenant, cancellationToken);
                    AddInitialTenantSettingsAndDomain(request, tenant);

                    var superAdminRole = BuildSuperAdminRole(tenant);
                    await _roleRepository.AddAsync(superAdminRole, cancellationToken);
                    await _roleRepository.AddAsync(BuildDefaultRole(tenant), cancellationToken);

                    superAdminUser = BuildLockedSuperAdmin(
                        request,
                        tenant,
                        superAdminRole,
                        adminUsername,
                        tokenHash,
                        tokenExpiry
                    );
                    await _adminRepository.AddAsync(superAdminUser, cancellationToken);

                    await _unitOfWork.SaveChangesAsync(cancellationToken);

                    // Lock permissions after creation so subsequent updates respect Guardian checks.
                    superAdminRole.IsPermissionLocked = true;
                    await _unitOfWork.SaveChangesAsync(cancellationToken);
                },
                ct
            );
        }
        catch (Exception ex) when (IsUniqueConstraintViolation(ex))
        {
            return Error.Conflict(ErrorCodes.AlreadyExists, _l.AlreadyExists("tenant"));
        }

        if (quotaError is not null)
        {
            return quotaError;
        }

        if (superAdminUser is null)
        {
            return Error.Problem(
                "tenant.createFailed",
                "Tenant transaction completed but admin user was not created."
            );
        }

        return superAdminUser;
    }

    private void AddInitialTenantSettingsAndDomain(
        CreateTenantCommand request,
        Identity.Domain.Entities.Tenant tenant
    )
    {
        var platformDomain = _tenancySettings.PlatformDomain;
        var autoDomain = new Identity.Domain.Entities.TenantDomain
        {
            Id = Guid.NewGuid(),
            TenantId = tenant.Id,
            Domain = $"{tenant.Code.ToLowerInvariant()}.{platformDomain}",
            Type = "auto",
            IsPrimary = true,
            IsVerified = true,
            VerifiedAt = DateTime.UtcNow,
            CreatedBy = _currentUser.Id != Guid.Empty ? _currentUser.Id : null,
        };
        tenant.Domains.Add(autoDomain);

        var tenantSettings = new TenantSettings
        {
            Id = Guid.NewGuid(),
            TenantId = tenant.Id,
            CreatedBy = _currentUser.Id != Guid.Empty ? _currentUser.Id : null,
            CustomFeaturesJson = !string.IsNullOrWhiteSpace(request.OrganizationType)
                ? System.Text.Json.JsonSerializer.Serialize(
                    new { archetype = request.OrganizationType, _schemaVersion = 1 }
                )
                : null,
        };
        tenant.Settings = tenantSettings;
    }

    private static Identity.Domain.Entities.Role BuildSuperAdminRole(
        Identity.Domain.Entities.Tenant tenant
    ) =>
        new()
        {
            Id = Guid.NewGuid(),
            Code = $"{tenant.Code}_SUPER_ADMIN",
            NameEn = $"{tenant.Name} Super Admin",
            NameAr = $"مدير {tenant.Name} الأعلى",
            TenantId = tenant.Id,
            Priority = 1,
            IsSystem = true,
            IsDeletable = false,
            IsActive = true,
            IsTenantSuperAdmin = true,
            IsPermissionLocked = false,
        };

    private static Identity.Domain.Entities.Role BuildDefaultRole(
        Identity.Domain.Entities.Tenant tenant
    ) =>
        new()
        {
            Id = Guid.NewGuid(),
            Code = $"{tenant.Code}_DEFAULT",
            NameEn = $"{tenant.Name} Default",
            NameAr = $"الافتراضي لـ {tenant.Name}",
            TenantId = tenant.Id,
            Priority = 999,
            IsSystem = true,
            IsDeletable = false,
            IsActive = true,
            IsDefaultRole = true,
        };

    private Identity.Domain.Entities.Admin BuildLockedSuperAdmin(
        CreateTenantCommand request,
        Identity.Domain.Entities.Tenant tenant,
        Identity.Domain.Entities.Role superAdminRole,
        string adminUsername,
        string tokenHash,
        DateTime tokenExpiry
    )
    {
        var randomPasswordHash = _passwordHasher.Hash(GenerateSecureToken());
        var firstName = !string.IsNullOrWhiteSpace(request.AdminFirstName)
            ? request.AdminFirstName.Trim()
            : "Super";
        var lastName = !string.IsNullOrWhiteSpace(request.AdminLastName)
            ? request.AdminLastName.Trim()
            : (!string.IsNullOrWhiteSpace(request.AdminFirstName) ? "" : "Admin");
        var phoneNumber = !string.IsNullOrWhiteSpace(request.AdminPhoneNumber)
            ? request.AdminPhoneNumber.Trim()
            : null;

        var superAdminUser = new Identity.Domain.Entities.Admin
        {
            Id = Guid.NewGuid(),
            Username = adminUsername,
            PasswordHash = randomPasswordHash,
            Email = request.AdminEmail.Trim().ToLowerInvariant(),
            FirstName = firstName,
            LastName = lastName,
            PhoneNumber = phoneNumber,
            TenantId = tenant.Id,
            IsSuperAdmin = false,
            IsActive = true,
            IsProtected = true,
            IsLastSuperAdminInTenant = true,
            IsAccountActivated = false,
            AccountSetupTokenHash = tokenHash,
            AccountSetupTokenExpiry = tokenExpiry,
        };

        superAdminUser.AdminRoles.Add(
            new Identity.Domain.Entities.AdminRole
            {
                Id = Guid.NewGuid(),
                AdminId = superAdminUser.Id,
                RoleId = superAdminRole.Id,
                TenantId = tenant.Id,
                InheritToChildren = true,
                AssignedBy = _currentUser.Id,
            }
        );

        return superAdminUser;
    }

    private static string ResolveAdminUsername(CreateTenantCommand request)
    {
        var tenantCodeLower = request.Code.Trim().ToLowerInvariant();
        return string.IsNullOrWhiteSpace(request.AdminUsername)
            ? $"{tenantCodeLower}_admin"
            : $"{tenantCodeLower}_{request.AdminUsername}";
    }

    private static bool IsUniqueConstraintViolation(Exception exception)
    {
        // Application layer must stay decoupled from Microsoft.EntityFrameworkCore.
        for (Exception? current = exception; current != null; current = current.InnerException)
        {
            var msg = current.Message;
            if (
                msg.Contains("UNIQUE", StringComparison.OrdinalIgnoreCase)
                || msg.Contains("duplicate", StringComparison.OrdinalIgnoreCase)
                || msg.Contains("unique constraint", StringComparison.OrdinalIgnoreCase)
            )
            {
                return true;
            }
        }

        return false;
    }

    private static string GenerateSecureToken()
    {
        var bytes = RandomNumberGenerator.GetBytes(32);
        return Convert.ToBase64String(bytes).Replace('+', '-').Replace('/', '_').TrimEnd('=');
    }

    private static string HashToken(string token)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(token));
        return Convert.ToBase64String(bytes);
    }
}
