using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Hrms.Domain.Entities;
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
    private readonly IUserReader _userReader;
    private readonly IStaffAssignmentRepository? _assignmentRepository;
    private readonly IIdEncryptionService? _idEncryption;

    public StaffReader(
        IStaffMemberRepository repository,
        IUserReader userReader,
        IStaffAssignmentRepository? assignmentRepository = null,
        IIdEncryptionService? idEncryption = null
    )
    {
        _repository = repository;
        _userReader = userReader;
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

        Guid? linkedUserId = null;
        if (
            staff is { IsActive: true, IsDeleted: false, IdentityUserId: Guid candidateUserId }
            && await GetActiveStaffIdForUserAsync(tenantId, candidateUserId, ct) == staff.Id
        )
        {
            linkedUserId = candidateUserId;
        }

        return new StaffSummary(
            staff.Id,
            tenantId,
            staff.DisplayName,
            staff.Email,
            staff.IsActive,
            linkedUserId
        );
    }

    public async Task<Guid?> GetActiveStaffIdForUserAsync(
        Guid tenantId,
        Guid identityUserId,
        CancellationToken ct = default
    ) => (await GetUniqueOperationalStaffLinkAsync(tenantId, identityUserId, ct))?.Id;

    public async Task<IReadOnlyCollection<Guid>> GetAssignedOrganizationUnitIdsForUserAsync(
        Guid tenantId,
        Guid identityUserId,
        CancellationToken ct = default
    )
    {
        var staff = await GetUniqueOperationalStaffLinkAsync(tenantId, identityUserId, ct);
        if (staff is null)
        {
            return Array.Empty<Guid>();
        }

        var unitIds = new HashSet<Guid>();
        if (staff.HomeBranchId is Guid homeBranchId && homeBranchId != Guid.Empty)
        {
            unitIds.Add(homeBranchId);
        }

        if (_assignmentRepository is null)
        {
            return unitIds;
        }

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
            if (resolvedStaffId != staff.Id)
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

    public async Task<IReadOnlySet<Guid>> GetAssignedDepartmentIdsForUserAsync(
        Guid tenantId,
        Guid identityUserId,
        CancellationToken ct = default
    )
    {
        var staff = await GetUniqueOperationalStaffLinkAsync(tenantId, identityUserId, ct);
        if (staff is null)
        {
            return new HashSet<Guid>();
        }

        var departments =
            staff.AdditionalDepartmentIds?.Where(id => id != Guid.Empty).ToHashSet()
            ?? new HashSet<Guid>();
        if (
            staff.PrimaryDepartmentId is Guid primaryDepartmentId
            && primaryDepartmentId != Guid.Empty
        )
        {
            departments.Add(primaryDepartmentId);
        }

        return departments;
    }

    public async Task<IReadOnlySet<Guid>> GetSubordinateUserIdsAsync(
        Guid tenantId,
        Guid managerIdentityUserId,
        int maxDepth = 1,
        CancellationToken ct = default
    )
    {
        if (maxDepth <= 0)
        {
            return new HashSet<Guid>();
        }

        var managerStaffId = await GetActiveStaffIdForUserAsync(
            tenantId,
            managerIdentityUserId,
            ct
        );
        if (!managerStaffId.HasValue)
        {
            return new HashSet<Guid>();
        }

        var activeStaff = TenantActiveStaff(tenantId);
        var boundedDepth = Math.Clamp(maxDepth, 1, 10);
        var visitedStaff = new HashSet<Guid> { managerStaffId.Value };
        var subordinateUsers = new HashSet<(Guid StaffId, Guid UserId)>();
        var frontier = new List<Guid> { managerStaffId.Value };
        for (var depth = 0; depth < boundedDepth && frontier.Count > 0; depth++)
        {
            var reports = await activeStaff
                .Where(staff =>
                    staff.DirectManagerId.HasValue && frontier.Contains(staff.DirectManagerId.Value)
                )
                .Select(staff => new { staff.Id, staff.IdentityUserId })
                .ToListAsync(ct);
            var nextFrontier = new List<Guid>();
            foreach (var report in reports)
            {
                if (!visitedStaff.Add(report.Id))
                {
                    continue;
                }

                if (report.IdentityUserId is Guid userId && userId != managerIdentityUserId)
                {
                    subordinateUsers.Add((report.Id, userId));
                }

                nextFrontier.Add(report.Id);
            }

            frontier = nextFrontier;
        }

        return (
            await RetainUniqueOperationalUsersAsync(
                _userReader,
                tenantId,
                activeStaff,
                subordinateUsers,
                ct
            )
        )
            .Select(pair => pair.UserId)
            .ToHashSet();
    }

    public async Task<Guid?> GetManagerUserIdForUserAsync(
        Guid tenantId,
        Guid identityUserId,
        CancellationToken ct = default
    )
    {
        var staff = await GetUniqueOperationalStaffLinkAsync(tenantId, identityUserId, ct);
        if (
            staff is null
            || staff.DirectManagerId is not Guid managerStaffId
            || managerStaffId == Guid.Empty
            || managerStaffId == staff.Id
        )
        {
            return null;
        }

        var managerUserId = await TenantActiveStaff(tenantId)
            .Where(candidate => candidate.Id == managerStaffId)
            .Select(candidate => candidate.IdentityUserId)
            .FirstOrDefaultAsync(ct);
        if (managerUserId is not Guid candidateUserId || candidateUserId == identityUserId)
        {
            return null;
        }

        var activeManagerStaffId = await GetActiveStaffIdForUserAsync(
            tenantId,
            candidateUserId,
            ct
        );
        return activeManagerStaffId == managerStaffId ? candidateUserId : null;
    }

    public async Task<IReadOnlySet<Guid>> GetColleagueUserIdsInSameBranchesAsync(
        Guid tenantId,
        Guid identityUserId,
        CancellationToken ct = default
    )
    {
        if (tenantId == Guid.Empty || identityUserId == Guid.Empty)
        {
            return new HashSet<Guid>();
        }

        var callerBranches = (
            await GetAssignedOrganizationUnitIdsForUserAsync(tenantId, identityUserId, ct)
        ).ToHashSet();

        if (callerBranches.Count == 0)
        {
            return new HashSet<Guid>();
        }

        var assignedStaffIds = new HashSet<Guid>();
        if (_assignmentRepository is not null)
        {
            var utcNow = DateTime.UtcNow;
            var activeAssignments = _assignmentRepository
                .AsNoTracking()
                .Where(assignment =>
                    assignment.TenantId == tenantId
                    && !assignment.IsDeleted
                    && assignment.ValidFrom <= utcNow
                    && (!assignment.ValidTo.HasValue || assignment.ValidTo.Value >= utcNow)
                )
                .Select(assignment => new
                {
                    assignment.StaffMemberId,
                    assignment.OrganizationUnitId,
                })
                .AsAsyncEnumerable();

            await foreach (var assignment in activeAssignments.WithCancellation(ct))
            {
                if (
                    TryResolveGuid(assignment.OrganizationUnitId) is Guid unitId
                    && callerBranches.Contains(unitId)
                    && TryResolveGuid(assignment.StaffMemberId) is Guid staffId
                )
                {
                    assignedStaffIds.Add(staffId);
                }
            }
        }

        var activeStaff = TenantActiveStaff(tenantId);
        var branchIds = callerBranches.ToArray();
        var assignmentIds = assignedStaffIds.ToArray();
        var peers = activeStaff.Where(staff =>
            staff.IdentityUserId.HasValue && staff.IdentityUserId != identityUserId
        );
        var branchPeers =
            assignmentIds.Length == 0
                ? peers.Where(staff =>
                    staff.HomeBranchId.HasValue && branchIds.Contains(staff.HomeBranchId.Value)
                )
                : peers.Where(staff =>
                    (staff.HomeBranchId.HasValue && branchIds.Contains(staff.HomeBranchId.Value))
                    || assignmentIds.Contains(staff.Id)
                );
        var colleagueUserIds = await branchPeers
            .Select(staff => new { staff.Id, UserId = staff.IdentityUserId!.Value })
            .ToArrayAsync(ct);

        return (
            await RetainUniqueOperationalUsersAsync(
                _userReader,
                tenantId,
                activeStaff,
                colleagueUserIds.Select(row => (row.Id, row.UserId)).ToHashSet(),
                ct
            )
        )
            .Select(pair => pair.UserId)
            .ToHashSet();
    }

    public async Task<IReadOnlySet<Guid>> GetColleagueUserIdsInSameDepartmentsAsync(
        Guid tenantId,
        Guid identityUserId,
        CancellationToken ct = default
    )
    {
        if (tenantId == Guid.Empty || identityUserId == Guid.Empty)
        {
            return new HashSet<Guid>();
        }

        var callerDepts = await GetAssignedDepartmentIdsForUserAsync(tenantId, identityUserId, ct);
        if (callerDepts.Count == 0)
        {
            return new HashSet<Guid>();
        }

        var activeStaff = TenantActiveStaff(tenantId);
        // Additional departments use a serialized column. Stream its narrow projection to
        // evaluate membership without provider-specific SQL or loading the tenant roster.
        var departmentLinks = activeStaff
            .Where(staff => staff.IdentityUserId.HasValue && staff.IdentityUserId != identityUserId)
            .Select(staff => new
            {
                staff.Id,
                UserId = staff.IdentityUserId!.Value,
                staff.PrimaryDepartmentId,
                staff.AdditionalDepartmentIds,
            })
            .AsAsyncEnumerable();

        var colleagueUserIds = new HashSet<(Guid StaffId, Guid UserId)>();
        await foreach (var staff in departmentLinks.WithCancellation(ct))
        {
            if (
                (staff.PrimaryDepartmentId is Guid primaryId && callerDepts.Contains(primaryId))
                || (staff.AdditionalDepartmentIds?.Any(callerDepts.Contains) ?? false)
            )
            {
                colleagueUserIds.Add((staff.Id, staff.UserId));
            }
        }

        return (
            await RetainUniqueOperationalUsersAsync(
                _userReader,
                tenantId,
                activeStaff,
                colleagueUserIds,
                ct
            )
        )
            .Select(pair => pair.UserId)
            .ToHashSet();
    }

    private IQueryable<StaffMember> TenantActiveStaff(Guid tenantId) =>
        _repository
            .AsNoTracking()
            .Where(staff => staff.TenantId == tenantId && staff.IsActive && !staff.IsDeleted);

    private async Task<bool> IsEligibleOperationalUserAsync(
        Guid tenantId,
        Guid identityUserId,
        CancellationToken ct
    )
    {
        if (tenantId == Guid.Empty || identityUserId == Guid.Empty)
        {
            return false;
        }

        var eligibleUsers = await _userReader.GetUnambiguousOperationalUserIdsAsync(
            tenantId,
            [identityUserId],
            ct
        );
        return eligibleUsers.Contains(identityUserId);
    }

    private async Task<StaffScopeLink?> GetUniqueOperationalStaffLinkAsync(
        Guid tenantId,
        Guid identityUserId,
        CancellationToken ct
    )
    {
        if (!await IsEligibleOperationalUserAsync(tenantId, identityUserId, ct))
        {
            return null;
        }

        var links = await TenantActiveStaff(tenantId)
            .Where(staff => staff.IdentityUserId == identityUserId)
            .Select(staff => new StaffScopeLink(
                staff.Id,
                staff.HomeBranchId,
                staff.PrimaryDepartmentId,
                staff.AdditionalDepartmentIds,
                staff.DirectManagerId
            ))
            .Take(2)
            .ToListAsync(ct);
        return links.Count == 1 ? links[0] : null;
    }

    internal static async Task<
        IReadOnlySet<(Guid StaffId, Guid UserId)>
    > RetainUniqueOperationalUsersAsync(
        IUserReader userReader,
        Guid tenantId,
        IQueryable<StaffMember> activeStaff,
        IReadOnlySet<(Guid StaffId, Guid UserId)> candidates,
        CancellationToken ct
    )
    {
        var eligiblePairs = new HashSet<(Guid StaffId, Guid UserId)>();
        if (tenantId == Guid.Empty)
            return eligiblePairs;

        foreach (
            var batch in candidates
                .Select(pair => pair.UserId)
                .Where(id => id != Guid.Empty)
                .Distinct()
                .Chunk(500)
        )
        {
            var eligibleUsers = await userReader.GetUnambiguousOperationalUserIdsAsync(
                tenantId,
                batch,
                ct
            );
            if (eligibleUsers.Count == 0)
                continue;

            // Re-read after identity qualification and retain only the original staff/user pair.
            var current = await activeStaff
                .Where(staff =>
                    staff.IdentityUserId.HasValue && batch.Contains(staff.IdentityUserId.Value)
                )
                .Select(staff => new { staff.Id, UserId = staff.IdentityUserId!.Value })
                .ToArrayAsync(ct);
            foreach (var group in current.GroupBy(row => row.UserId))
            {
                if (group.Count() != 1 || !eligibleUsers.Contains(group.Key))
                    continue;
                var row = group.Single();
                var pair = (row.Id, row.UserId);
                if (candidates.Contains(pair))
                    eligiblePairs.Add(pair);
            }
        }
        return eligiblePairs;
    }

    private sealed record StaffScopeLink(
        Guid Id,
        Guid? HomeBranchId,
        Guid? PrimaryDepartmentId,
        List<Guid>? AdditionalDepartmentIds,
        Guid? DirectManagerId
    );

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
