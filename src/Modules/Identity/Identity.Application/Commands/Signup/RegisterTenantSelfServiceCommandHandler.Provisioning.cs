using System.Security.Cryptography;
using System.Text;
using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Settings;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using AdminEntity = Identity.Domain.Entities.Admin;

namespace Identity.Application.Commands.Signup;

/// <summary>
/// Partial implementation of <see cref="RegisterTenantSelfServiceCommandHandler"/>.
/// </summary>
public sealed partial class RegisterTenantSelfServiceCommandHandler
{
    /// <summary>
    /// Provisions the tenant, default subdomain, settings, system roles, and pre-activated owner admin in one transaction.
    /// </summary>
    private async Task<
        Result<(Guid TenantId, string TenantCode, Guid AdminId, AdminEntity SuperAdminUser)>
    > ProvisionTenantWorkspaceAsync(
        RegisterTenantSelfServiceCommand request,
        string email,
        string subdomain,
        string passwordHash,
        string firstName,
        string lastName,
        CancellationToken ct
    )
    {
        // ═══════════════════════════════════════════════════════════════════
        // Step 5–13: Create all entities in a transaction
        // ═══════════════════════════════════════════════════════════════════
        var tenantId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        var superAdminRoleId = Guid.NewGuid();
        var defaultRoleId = Guid.NewGuid();
        var tenantCode = subdomain.ToUpperInvariant();
        AdminEntity superAdminUser = null!;

        // Narrow TOCTOU window: the CodeExistsAsync check in Step 2 above and the INSERT
        // below are not atomic, so two concurrent requests for the same subdomain can both
        // pass the check and then race the insert. Tenant.Code carries a real DB-level unique
        // index (see TenantConfiguration) that is the actual guard against a collision; the
        // catch below only turns that DB-level violation into a friendly conflict response
        // instead of letting it surface as an unhandled 500.
        try
        {
            await _unitOfWork.ExecuteInTransactionAsync(
                async (cancellationToken) =>
                {
                    // ── Create Tenant ──
                    var tenant = new Identity.Domain.Entities.Tenant
                    {
                        Id = tenantId,
                        Name = request.WorkspaceName.Trim(),
                        Code = tenantCode,
                        IsActive = true,
                        HierarchyLevel = 0,
                        HierarchyPath = "/",
                    };

                    await _tenantRepository.AddAsync(tenant, cancellationToken);

                    // ── Create TenantDomain (auto-generated subdomain) ──
                    var platformDomain = _tenancySettings.PlatformDomain;
                    var autoDomain = new Identity.Domain.Entities.TenantDomain
                    {
                        Id = Guid.NewGuid(),
                        TenantId = tenantId,
                        Domain = $"{subdomain}.{platformDomain}",
                        Type = "auto",
                        IsPrimary = true,
                        IsVerified = true,
                        VerifiedAt = DateTime.UtcNow,
                    };
                    tenant.Domains.Add(autoDomain);

                    // GAP-C3 FIX: Create TenantSettings eagerly — prevents NRE on tenant.Settings.X access.
                    var tenantSettings = new TenantSettings
                    {
                        Id = Guid.NewGuid(),
                        TenantId = tenantId,
                    };
                    tenant.Settings = tenantSettings;

                    // GAP-M1 FIX: Removed GetAllAsync — no longer dumping ALL permissions onto the tenant.
                    // Permissions come exclusively from the edition's features via the SubscriptionChangedEvent bridge.

                    // ── Create Super Admin Role (0 permissions — populated by edition bridge) ──
                    var superAdminRole = new Identity.Domain.Entities.Role
                    {
                        Id = superAdminRoleId,
                        Code = $"{tenantCode}_SUPER_ADMIN",
                        NameEn = $"{request.WorkspaceName.Trim()} Super Admin",
                        NameAr = $"مدير {request.WorkspaceName.Trim()} الأعلى",
                        TenantId = tenantId,
                        Priority = 1,
                        IsSystem = true,
                        IsDeletable = false,
                        IsActive = true,
                        IsTenantSuperAdmin = true,
                        IsPermissionLocked = false, // UNLOCKED so permission inserts work after bridge sync
                    };

                    await _roleRepository.AddAsync(superAdminRole, cancellationToken);

                    // ── Create Default Role (no permissions) ──
                    var defaultRole = new Identity.Domain.Entities.Role
                    {
                        Id = defaultRoleId,
                        Code = $"{tenantCode}_DEFAULT",
                        NameEn = $"{request.WorkspaceName.Trim()} Default",
                        NameAr = $"الافتراضي لـ {request.WorkspaceName.Trim()}",
                        TenantId = tenantId,
                        Priority = 999,
                        IsSystem = true,
                        IsDeletable = false,
                        IsActive = true,
                        IsDefaultRole = true,
                    };

                    await _roleRepository.AddAsync(defaultRole, cancellationToken);

                    // ── Create Admin (owner) — account is pre-activated ──
                    var requestUsername = request.Username?.Trim();
                    var resolvedUsername = string.IsNullOrWhiteSpace(requestUsername)
                        ? "admin"
                        : requestUsername.ToLowerInvariant();
                    var username = $"{tenantCode}_{resolvedUsername}";

                    superAdminUser = new AdminEntity
                    {
                        Id = adminId,
                        Username = username,
                        PasswordHash = passwordHash,
                        Email = email,
                        FirstName = firstName,
                        LastName = lastName,
                        TenantId = tenantId,
                        IsSuperAdmin = false,
                        IsActive = true,
                        IsProtected = true,
                        IsLastSuperAdminInTenant = true,
                        // Account is PRE-ACTIVATED (email already verified via OTP)
                        IsAccountActivated = true,
                        PasswordLastChanged = DateTime.UtcNow,
                    };

                    // Assign super admin role
                    superAdminUser.AdminRoles.Add(
                        new AdminRole
                        {
                            Id = Guid.NewGuid(),
                            AdminId = adminId,
                            RoleId = superAdminRoleId,
                            TenantId = tenantId,
                            InheritToChildren = true,
                        }
                    );

                    await _adminRepository.AddAsync(superAdminUser, cancellationToken);
                    await _passwordMutationService.RecordInitialPasswordHistoryAsync(
                        PasswordPrincipalType.Admin,
                        adminId,
                        passwordHash,
                        tenantId,
                        cancellationToken
                    );

                    // Save initial Identity entities (tenant, admin, and roles without permissions yet)
                    await _unitOfWork.SaveChangesAsync(cancellationToken);
                },
                ct
            );
        }
        // Matched by type name (not a catch clause on the concrete EF Core type) because the
        // Application layer must not take a compile-time dependency on EF Core;
        // see PayoutSettlementExecutor / TransferAdminCommandHandler for the same convention
        // elsewhere in this codebase. Narrowed to unique-constraint violations only (by inner
        // exception message) so any other DbUpdateException still surfaces as a genuine 500.
        catch (Exception ex)
            when (ex.GetType().Name == "DbUpdateException"
                && (
                    ex.InnerException?.Message.Contains(
                        "UNIQUE",
                        StringComparison.OrdinalIgnoreCase
                    ) == true
                    || ex.InnerException?.Message.Contains(
                        "duplicate",
                        StringComparison.OrdinalIgnoreCase
                    ) == true
                    || ex.InnerException?.Message.Contains(
                        "unique constraint",
                        StringComparison.OrdinalIgnoreCase
                    ) == true
                )
            )
        {
            _logger.LogInformation(
                ex,
                "Self-service signup: subdomain '{Subdomain}' lost a uniqueness race between the availability check and insert.",
                subdomain
            );
            return Error.Conflict(
                ErrorCodes.AlreadyExists,
                "This subdomain is already taken. Please choose another."
            );
        }

        return (tenantId, tenantCode, adminId, superAdminUser);
    }
}
