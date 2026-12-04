using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Hrms.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Infrastructure.Services;

/// <summary>
/// Default <see cref="IStaffReader"/>: delegates to <see cref="IStaffMemberRepository"/>,
/// which is already tenant-filtered at the DbContext level. The explicit
/// <c>staff.TenantId != tenantId</c> check below is defense in depth — the loaded row's
/// tenant is verified rather than trusted as the only authorization, so a caller-supplied
/// <paramref name="tenantId"/>/<c>staffId</c> mismatch can never appear valid even if the
/// ambient query filter were ever bypassed.
/// </summary>
public sealed class StaffReader : IStaffReader
{
    private readonly IStaffMemberRepository _repository;
    private readonly IStaffAssignmentRepository? _assignmentRepository;
    private readonly IIdEncryptionService? _idEncryption;

    public StaffReader(
        IStaffMemberRepository repository,
        IStaffAssignmentRepository? assignmentRepository = null,
        IIdEncryptionService? idEncryption = null
    )
    {
        _repository = repository;
        _assignmentRepository = assignmentRepository;
        _idEncryption = idEncryption;
    }

    public async Task<Result<StaffSummary>> GetByIdAsync(
        Guid tenantId,
        Guid staffId,
        CancellationToken ct = default
    )
    {
        var staff = await _repository.GetByIdAsync(staffId, ct);

        // Identical outcome for "does not exist" and "exists in a different tenant" —
        // never let a foreign reference be distinguishable from an absent one.
        if (staff is null || staff.TenantId != tenantId)
        {
            return Error.NotFound(
                ErrorCodes.NotFound,
                "The referenced staff member was not found."
            );
        }

        var fullName = staff.DisplayName;
        return new StaffSummary(
            staff.Id,
            tenantId,
            fullName,
            staff.Email,
            staff.IsActive,
            staff.IdentityUserId
        );
    }

    public async Task<Guid?> GetActiveStaffIdForUserAsync(
        Guid tenantId,
        Guid identityUserId,
        CancellationToken ct = default
    )
    {
        if (tenantId == Guid.Empty || identityUserId == Guid.Empty)
            return null;

        var links = await _repository
            .AsNoTracking()
            .Where(staff =>
                staff.TenantId == tenantId
                && staff.IdentityUserId == identityUserId
                && staff.IsActive
                && !staff.IsDeleted
            )
            .Select(staff => staff.Id)
            .Take(2)
            .ToListAsync(ct);
        return links.Count == 1 ? links[0] : null;
    }

    public async Task<IReadOnlyCollection<Guid>> GetAssignedOrganizationUnitIdsForUserAsync(
        Guid tenantId,
        Guid identityUserId,
        CancellationToken ct = default
    )
    {
        if (tenantId == Guid.Empty || identityUserId == Guid.Empty)
        {
            return Array.Empty<Guid>();
        }

        var staffRows = await _repository
            .AsNoTracking()
            .Where(staff =>
                staff.TenantId == tenantId
                && staff.IdentityUserId == identityUserId
                && staff.IsActive
                && !staff.IsDeleted
            )
            .Select(staff => new { staff.Id, staff.HomeBranchId })
            .ToListAsync(ct);

        if (staffRows.Count == 0)
        {
            return Array.Empty<Guid>();
        }

        var unitIds = new HashSet<Guid>();
        foreach (var row in staffRows)
        {
            if (row.HomeBranchId.HasValue && row.HomeBranchId.Value != Guid.Empty)
            {
                unitIds.Add(row.HomeBranchId.Value);
            }
        }

        if (_assignmentRepository is null)
        {
            return unitIds;
        }

        var staffIdSet = staffRows.Select(r => r.Id).ToHashSet();
        var utcNow = DateTime.UtcNow;

        var activeAssignments = await _assignmentRepository
            .AsNoTracking()
            .Where(assignment =>
                assignment.TenantId == tenantId
                && !assignment.IsDeleted
                && assignment.ValidFrom <= utcNow
                && (!assignment.ValidTo.HasValue || assignment.ValidTo.Value >= utcNow)
            )
            .Select(assignment => new { assignment.StaffMemberId, assignment.OrganizationUnitId })
            .ToListAsync(ct);

        if (activeAssignments.Count == 0)
        {
            return unitIds;
        }
        foreach (var assignment in activeAssignments)
        {
            var resolvedStaffId = TryResolveGuid(assignment.StaffMemberId);
            if (!resolvedStaffId.HasValue || !staffIdSet.Contains(resolvedStaffId.Value))
            {
                continue;
            }

            var resolvedUnitId = TryResolveGuid(assignment.OrganizationUnitId);
            if (resolvedUnitId.HasValue && resolvedUnitId.Value != Guid.Empty)
            {
                unitIds.Add(resolvedUnitId.Value);
            }
        }

        return unitIds;
    }

    private Guid? TryResolveGuid(string? rawOrEncrypted)
    {
        if (string.IsNullOrWhiteSpace(rawOrEncrypted))
        {
            return null;
        }

        var decrypted = _idEncryption?.TryDecrypt(rawOrEncrypted);
        if (decrypted.HasValue && decrypted.Value != Guid.Empty)
        {
            return decrypted.Value;
        }

        return Guid.TryParse(rawOrEncrypted.Trim(), out var parsed) && parsed != Guid.Empty
            ? parsed
            : null;
    }
}
