using Core.Application.Abstractions;
using Core.Domain.Abstractions;
using Core.Domain.Primitives;
using Hrms.Domain.Entities;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Services;

/// <summary>
/// Authoritative existence and operational-scope checker for the 8 Hrms entity types registered
/// in <see cref="Core.Application.CoreEntityTypeCatalog"/>, enforcing soft-delete filtering,
/// tenant authorization, and operational branch access fail-closed across both cross-module
/// references and <see cref="IEntityReadAuthorizer"/> owned-media checks.
/// </summary>
public sealed partial class HrmsEntityExistenceChecker(
    IStaffMemberRepository staffMembers,
    IEmploymentRecordRepository employmentRecords,
    IStaffAssignmentRepository staffAssignments,
    IStaffCompetencyRepository staffCompetencies,
    IQualificationRepository qualifications,
    ICertificationRepository certifications,
    IStaffAvailabilityRepository staffAvailabilities,
    ICandidateRepository? candidates = null,
    ICurrentUser? currentUser = null,
    IOperationalScopeAccessResolver? scopeAccessResolver = null,
    IIdEncryptionService? idEncryption = null
) : IEntityExistenceChecker
{
    public IReadOnlyList<string> HandledKeys { get; } =
    [
        "hrms.staff-member",
        "hrms.employment-record",
        "hrms.staff-assignment",
        "hrms.staff-competency",
        "hrms.qualification",
        "hrms.certification",
        "hrms.staff-availability",
        "hrms.candidate",
    ];

    public async Task<bool> ExistsAsync(
        string entityTypeKey,
        Guid entityId,
        Guid? tenantId,
        CancellationToken ct = default
    )
    {
        if (
            currentUser is null
            || scopeAccessResolver is null
            || string.IsNullOrWhiteSpace(entityTypeKey)
            || entityId == Guid.Empty
        )
        {
            return false;
        }

        if (tenantId is null && currentUser.TenantId is null && !currentUser.IsSystemProtectedAdmin)
        {
            return false;
        }

        var normalizedKey = entityTypeKey.Trim().ToLowerInvariant();
        return normalizedKey switch
        {
            "hrms.staff-member" => await ExistsStaffMemberAsync(entityId, tenantId, ct),
            "hrms.employment-record" => await ExistsStaffOwnedAsync(
                employmentRecords,
                e => e.StaffMemberId,
                entityId,
                tenantId,
                ct
            ),
            "hrms.staff-assignment" => await ExistsStaffOwnedAsync(
                staffAssignments,
                e => e.StaffMemberId,
                entityId,
                tenantId,
                ct
            ),
            "hrms.staff-competency" => await ExistsStaffOwnedAsync(
                staffCompetencies,
                e => e.StaffMemberId,
                entityId,
                tenantId,
                ct
            ),
            "hrms.qualification" => await ExistsStaffOwnedAsync(
                qualifications,
                e => e.StaffMemberId,
                entityId,
                tenantId,
                ct
            ),
            "hrms.certification" => await ExistsStaffOwnedAsync(
                certifications,
                e => e.StaffMemberId,
                entityId,
                tenantId,
                ct
            ),
            "hrms.staff-availability" => await ExistsStaffOwnedAsync(
                staffAvailabilities,
                e => e.StaffMemberId,
                entityId,
                tenantId,
                ct
            ),
            "hrms.candidate" => await ExistsCandidateAsync(entityId, tenantId, ct),
            _ => false,
        };
    }

    private async Task<bool> ExistsStaffMemberAsync(
        Guid entityId,
        Guid? requestedTenantId,
        CancellationToken ct
    )
    {
        var staff = await staffMembers.GetByIdAsync(entityId, ct);
        if (
            staff is null
            || staff.IsDeleted
            || !IsTenantAuthorized(staff.TenantId, requestedTenantId)
        )
        {
            return false;
        }

        return await HrmsBranchScopeHelper.CanAccessStaffBranchAsync(
            scopeAccessResolver,
            currentUser,
            staff.HomeBranchId,
            ct,
            staff.TenantId
        );
    }

    private async Task<bool> ExistsCandidateAsync(
        Guid entityId,
        Guid? requestedTenantId,
        CancellationToken ct
    )
    {
        if (candidates is null)
        {
            return false;
        }

        var candidate = await candidates.GetByIdAsync(entityId, ct);
        if (
            candidate is null
            || candidate.IsDeleted
            || !IsTenantAuthorized(candidate.TenantId, requestedTenantId)
        )
        {
            return false;
        }

        return await HrmsBranchScopeHelper.CanAccessStaffBranchAsync(
            scopeAccessResolver,
            currentUser,
            candidate.IntendedBranchId,
            ct,
            candidate.TenantId
        );
    }

    private async Task<bool> ExistsStaffOwnedAsync<TEntity>(
        IRepository<TEntity, Guid> repo,
        Func<TEntity, string?> getStaffId,
        Guid entityId,
        Guid? requestedTenantId,
        CancellationToken ct
    )
        where TEntity : AuditableEntity<Guid>, ITenantAwareEntity
    {
        var entity = await repo.GetByIdAsync(entityId, ct);
        if (
            entity is null
            || entity.IsDeleted
            || !IsTenantAuthorized(entity.TenantId, requestedTenantId)
        )
        {
            return false;
        }

        var staffGuid = TryResolveStaffGuid(getStaffId(entity));
        if (!staffGuid.HasValue)
        {
            return false;
        }

        var staff = await staffMembers.GetByIdAsync(staffGuid.Value, ct);
        if (
            staff is null
            || staff.IsDeleted
            || !IsTenantAuthorized(staff.TenantId, entity.TenantId)
        )
        {
            return false;
        }

        return await HrmsBranchScopeHelper.CanAccessStaffBranchAsync(
            scopeAccessResolver,
            currentUser,
            staff.HomeBranchId,
            ct,
            staff.TenantId
        );
    }

    private bool IsTenantAuthorized(Guid? entityTenantId, Guid? requestedTenantId)
    {
        if (currentUser is null || entityTenantId is null || entityTenantId.Value == Guid.Empty)
        {
            return false;
        }

        if (requestedTenantId is { } explicitTenant)
        {
            return entityTenantId.Value == explicitTenant
                && currentUser.CanAccessTenant(explicitTenant);
        }

        return currentUser.CanAccessTenant(entityTenantId.Value);
    }

    private Guid? TryResolveStaffGuid(string? rawOrEncrypted)
    {
        if (string.IsNullOrWhiteSpace(rawOrEncrypted))
        {
            return null;
        }

        var decrypted = idEncryption?.TryDecrypt(rawOrEncrypted);
        if (decrypted.HasValue && decrypted.Value != Guid.Empty)
        {
            return decrypted.Value;
        }

        return Guid.TryParse(rawOrEncrypted.Trim(), out var parsed) && parsed != Guid.Empty
            ? parsed
            : null;
    }
}
