using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Hrms.Domain.Entities;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Services;

public static partial class HrmsBranchScopeHelper
{
    public static bool CanUseSelfService(ICurrentUser? currentUser) =>
        currentUser is { IsAuthenticated: true, IsOperationalUser: true, IsPersonalAccessToken: false }
        && currentUser.Id is { } actorUserId
        && actorUserId != Guid.Empty
        && string.Equals(
            currentUser.GetClaim(AccountPrincipalTypes.ClaimName),
            AccountPrincipalTypes.User,
            StringComparison.Ordinal
        )
        && !string.Equals(
            currentUser.GetClaim("auth_method"),
            "api_key",
            StringComparison.OrdinalIgnoreCase
        );

    /// <summary>
    /// Verifies fail-closed tenant ownership against the caller's effective or claim tenant,
    /// permitting null-tenant operation only for interactive system/platform super-users.
    /// </summary>
    public static Error? VerifyTenantOwnership(ICurrentUser? currentUser, Guid? entityTenantId)
    {
        if (currentUser is null)
        {
            return Error.Forbidden(ErrorCodes.TenantAccessDenied, "Cross-tenant access forbidden.");
        }

        var effectiveTenantId = ResolveEffectiveTenantId(currentUser, null);
        if (effectiveTenantId.HasValue)
        {
            if (entityTenantId != effectiveTenantId.Value)
            {
                return Error.Forbidden(
                    ErrorCodes.TenantAccessDenied,
                    "Cross-tenant access forbidden."
                );
            }

            if (
                currentUser.TenantId.HasValue
                && currentUser.TenantId.Value != Guid.Empty
                && currentUser.TenantId.Value != effectiveTenantId.Value
                && !currentUser.CanAccessTenant(effectiveTenantId.Value)
            )
            {
                return Error.Forbidden(
                    ErrorCodes.TenantAccessDenied,
                    "Cross-tenant access forbidden."
                );
            }

            return null;
        }

        return currentUser.IsSuperUser && !currentUser.IsPersonalAccessToken
            ? null
            : Error.Forbidden(ErrorCodes.TenantAccessDenied, "Cross-tenant access forbidden.");
    }

    /// <summary>
    /// Resolves and authorizes tenant context for creation commands that mint new entities.
    /// </summary>
    public static Result<Guid> RequireTenantContext(ICurrentUser? currentUser)
    {
        if (currentUser is null)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "A tenant context is required.");
        }

        var tenantId = ResolveEffectiveTenantId(currentUser, null);
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "A tenant context is required.");
        }

        if (
            currentUser.TenantId.HasValue
            && currentUser.TenantId.Value != Guid.Empty
            && currentUser.TenantId.Value != tenantId.Value
            && !currentUser.CanAccessTenant(tenantId.Value)
        )
        {
            return Error.Forbidden(ErrorCodes.TenantAccessDenied, "Cross-tenant access forbidden.");
        }

        return tenantId.Value;
    }

    /// <summary>
    /// Loads a staff member by identifier and enforces tenant ownership plus fail-closed
    /// operational branch scope on their <see cref="StaffMember.HomeBranchId"/>.
    /// </summary>
    public static async Task<Result<StaffMember>> EnsureCanAccessStaffByIdAsync(
        IStaffMemberRepository? staffRepository,
        IOperationalScopeAccessResolver? scopeResolver,
        ICurrentUser? currentUser,
        Guid staffMemberId,
        CancellationToken ct,
        string? notFoundCode = null,
        string? deniedMessage = null,
        bool allowSelfService = false
    )
    {
        if (staffRepository is null || staffMemberId == Guid.Empty)
        {
            return Error.NotFound(notFoundCode ?? ErrorCodes.NotFound, "Staff member not found.");
        }

        var staff = await staffRepository.GetByIdAsync(staffMemberId, ct);
        if (staff is null || staff.IsDeleted)
        {
            return Error.NotFound(notFoundCode ?? ErrorCodes.NotFound, "Staff member not found.");
        }

        var error = await EnsureCanAccessLoadedStaffAsync(
            staff,
            scopeResolver,
            currentUser,
            ct,
            deniedMessage,
            allowSelfService
        );
        return error is not null ? error : staff;
    }

    /// <summary>
    /// Decrypts a string-encoded <c>StaffMemberId</c> reference and validates tenant ownership plus
    /// fail-closed operational branch scope against the loaded <see cref="StaffMember"/>.
    /// </summary>
    public static async Task<Result<StaffMember>> EnsureCanAccessEncryptedStaffAsync(
        string? encryptedStaffMemberId,
        IIdEncryptionService idEncryption,
        IStaffMemberRepository? staffRepository,
        IOperationalScopeAccessResolver? scopeResolver,
        ICurrentUser? currentUser,
        ILocalizer localizer,
        CancellationToken ct,
        string? deniedMessage = null
    )
    {
        var staffMemberId = idEncryption.TryDecrypt(encryptedStaffMemberId ?? string.Empty);
        if (staffMemberId is null || staffMemberId == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                localizer["entity.invalidId", new { entity = localizer.Entity("staffMember") }]
            );
        }

        if (staffRepository is null)
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                deniedMessage ?? "Operational branch scope denies access to this staff member."
            );
        }

        var staff = await staffRepository.GetByIdAsync(staffMemberId.Value, ct);
        if (staff is null || staff.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, localizer.NotFound("staffMember"));
        }

        var accessError = await EnsureCanAccessLoadedStaffAsync(
            staff,
            scopeResolver,
            currentUser,
            ct,
            deniedMessage
        );
        return accessError is not null ? accessError : staff;
    }

    /// <summary>
    /// Enforces tenant ownership and fail-closed operational branch scope against an already-loaded
    /// <see cref="StaffMember"/> record (requiring tenant-wide scope when <see cref="StaffMember.HomeBranchId"/> is null).
    /// </summary>
    public static async Task<Error?> EnsureCanAccessLoadedStaffAsync(
        StaffMember? staff,
        IOperationalScopeAccessResolver? scopeResolver,
        ICurrentUser? currentUser,
        CancellationToken ct,
        string? deniedMessage = null,
        bool allowSelfService = false,
        IStaffReader? staffReader = null
    )
    {
        if (staff is null || staff.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, "Staff member not found.");
        }

        var tenantError = VerifyTenantOwnership(currentUser, staff.TenantId);
        if (tenantError is not null)
        {
            return tenantError;
        }

        if (
            allowSelfService
            && CanUseSelfService(currentUser)
            && currentUser is not null
            && currentUser.Id is { } actorUserId
            && actorUserId != Guid.Empty
            && staff.TenantId.HasValue
            && staffReader is not null
        )
        {
            var activeStaffId = await staffReader.GetActiveStaffIdForUserAsync(
                staff.TenantId.Value,
                actorUserId,
                ct
            );
            if (activeStaffId == staff.Id)
            {
                return null;
            }
        }

        var allowed = await CanAccessStaffBranchAsync(
            scopeResolver,
            currentUser,
            staff.HomeBranchId,
            ct,
            staff.TenantId
        );
        return allowed
            ? null
            : Error.Forbidden(
                ErrorCodes.Forbidden,
                deniedMessage ?? "Operational branch scope denies access to this staff member."
            );
    }

    /// <summary>
    /// Enforces tenant ownership and fail-closed operational branch scope against a recruitment
    /// <see cref="Candidate"/> (explicit <see cref="Candidate.IntendedBranchId"/> or tenant-wide
    /// scope when unassigned).
    /// </summary>
    public static async Task<Error?> EnsureCanAccessCandidateAsync(
        Candidate? candidate,
        IOperationalScopeAccessResolver? scopeResolver,
        ICurrentUser? currentUser,
        CancellationToken ct,
        string? deniedMessage = null
    )
    {
        if (candidate is null || candidate.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, "Candidate not found.");
        }

        var tenantError = VerifyTenantOwnership(currentUser, candidate.TenantId);
        if (tenantError is not null)
        {
            return tenantError;
        }

        var allowed = await CanAccessStaffBranchAsync(
            scopeResolver,
            currentUser,
            candidate.IntendedBranchId,
            ct,
            candidate.TenantId
        );
        return allowed
            ? null
            : Error.Forbidden(
                ErrorCodes.Forbidden,
                deniedMessage ?? "Operational branch scope denies accessing this candidate."
            );
    }

    /// <summary>
    /// Enforces tenant-wide operational scope (e.g., payroll runs and tenant-global HR policies).
    /// </summary>
    public static async Task<Error?> EnsureTenantWideScopeAsync(
        IOperationalScopeAccessResolver? scopeResolver,
        ICurrentUser? currentUser,
        CancellationToken ct,
        Guid? explicitTenantId = null,
        string? deniedMessage = null
    )
    {
        var allowed = await HasTenantWideScopeAsync(
            scopeResolver,
            currentUser,
            ct,
            explicitTenantId
        );
        return allowed
            ? null
            : Error.Forbidden(
                ErrorCodes.Forbidden,
                deniedMessage ?? "Tenant-wide operational scope is required for this operation."
            );
    }
}
