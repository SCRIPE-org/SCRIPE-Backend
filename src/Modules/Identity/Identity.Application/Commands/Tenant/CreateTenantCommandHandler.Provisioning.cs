using System.Security.Cryptography;
using System.Text;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Domain.Entities;

namespace Identity.Application.Commands.Tenant;

/// <summary>
/// Tenant, role, and initial super-user persistence helpers for <see cref="CreateTenantCommandHandler"/>.
/// </summary>
public sealed partial class CreateTenantCommandHandler
{
    private async Task<Result<Identity.Domain.Entities.User>> PersistTenantGraphAsync(
        CreateTenantCommand request,
        Identity.Domain.Entities.Tenant tenant,
        Guid? resolvedParentId,
        string operationalUsername,
        string tokenHash,
        DateTime tokenExpiry,
        CancellationToken ct
    )
    {
        Identity.Domain.Entities.User superUser = null!;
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

                    var superUserRole = BuildSuperUserRole(tenant);
                    await _roleRepository.AddAsync(superUserRole, cancellationToken);
                    await _roleRepository.AddAsync(BuildDefaultRole(tenant), cancellationToken);

                    superUser = BuildLockedSuperUser(
                        request,
                        tenant,
                        superUserRole,
                        operationalUsername,
                        tokenHash,
                        tokenExpiry
                    );
                    await _userRepository.AddAsync(superUser, cancellationToken);

                    await _unitOfWork.SaveChangesAsync(cancellationToken);

                    // Lock permissions after creation so subsequent updates respect Guardian checks.
                    superUserRole.IsPermissionLocked = true;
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

        if (superUser is null)
        {
            return Error.Problem(
                "tenant.createFailed",
                "Tenant transaction completed but operational user was not created."
            );
        }

        return superUser;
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

    private static Identity.Domain.Entities.Role BuildSuperUserRole(
        Identity.Domain.Entities.Tenant tenant
    ) =>
        new()
        {
            Id = Guid.NewGuid(),
            Code = $"{tenant.Code}_SUPER_USER",
            NameEn = $"{tenant.Name} Super User",
            NameAr = $"مدير {tenant.Name} الأعلى",
            TenantId = tenant.Id,
            Priority = 0,
            IsSystem = true,
            IsDeletable = false,
            IsActive = true,
            IsTenantSuperUser = true,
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

    private Identity.Domain.Entities.User BuildLockedSuperUser(
        CreateTenantCommand request,
        Identity.Domain.Entities.Tenant tenant,
        Identity.Domain.Entities.Role superUserRole,
        string operationalUsername,
        string tokenHash,
        DateTime tokenExpiry
    )
    {
        var randomPasswordHash = _passwordHasher.Hash(GenerateSecureToken());
        var firstName = !string.IsNullOrWhiteSpace(request.UserFirstName)
            ? request.UserFirstName.Trim()
            : "Super";
        var lastName = !string.IsNullOrWhiteSpace(request.UserLastName)
            ? request.UserLastName.Trim()
            : (!string.IsNullOrWhiteSpace(request.UserFirstName) ? "" : "User");
        var phoneNumber = !string.IsNullOrWhiteSpace(request.UserPhoneNumber)
            ? request.UserPhoneNumber.Trim()
            : null;

        var superUser = new Identity.Domain.Entities.User
        {
            Id = Guid.NewGuid(),
            Username = operationalUsername,
            PasswordHash = randomPasswordHash,
            Email = request.UserEmail.Trim().ToLowerInvariant(),
            FirstName = firstName,
            LastName = lastName,
            PhoneNumber = phoneNumber,
            TenantId = tenant.Id,
            IsSuperUser = false,
            IsActive = true,
            IsProtected = true,
            IsLastSuperUserInTenant = true,
            IsAccountActivated = false,
            AccountSetupTokenHash = tokenHash,
            AccountSetupTokenExpiry = tokenExpiry,
        };

        superUser.UserRoles.Add(
            new Identity.Domain.Entities.UserRole
            {
                Id = Guid.NewGuid(),
                UserId = superUser.Id,
                RoleId = superUserRole.Id,
                TenantId = tenant.Id,
                InheritToChildren = true,
                AssignedBy = _currentUser.Id,
            }
        );

        return superUser;
    }

    private static string ResolveOperationalUsername(
        CreateTenantCommand request,
        string normalizedSubdomain
    )
    {
        return string.IsNullOrWhiteSpace(request.OperationalUsername)
            ? $"{normalizedSubdomain}_admin"
            : $"{normalizedSubdomain}_{request.OperationalUsername}";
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
