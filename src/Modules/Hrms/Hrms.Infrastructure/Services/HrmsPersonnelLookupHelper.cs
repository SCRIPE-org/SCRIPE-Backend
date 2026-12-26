using Core.Application.Abstractions;
using Hrms.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Infrastructure.Services;

/// <summary>
/// Branch-assignment resolution and display-name normalization helpers for <see cref="HrmsPersonnelDirectoryReader"/>.
/// </summary>
internal static class HrmsPersonnelLookupHelper
{
    internal static async Task<
        IReadOnlyDictionary<Guid, IReadOnlySet<Guid>>
    > LoadActiveBranchIdsAsync(
        IStaffMemberRepository staffRepository,
        IStaffAssignmentRepository? assignmentRepository,
        IIdEncryptionService? idEncryption,
        Guid tenantId,
        IReadOnlyCollection<Guid> personnelIds,
        CancellationToken ct
    )
    {
        var branches = new Dictionary<Guid, HashSet<Guid>>();
        if (tenantId == Guid.Empty || personnelIds.Count == 0)
            return new Dictionary<Guid, IReadOnlySet<Guid>>();

        foreach (var batch in personnelIds.Where(id => id != Guid.Empty).Distinct().Chunk(500))
        {
            var staff = await staffRepository
                .AsNoTracking()
                .Where(s =>
                    s.TenantId == tenantId && s.IsActive && !s.IsDeleted && batch.Contains(s.Id)
                )
                .Select(s => new { s.Id, s.HomeBranchId })
                .ToListAsync(ct);
            foreach (var member in staff)
            {
                branches[member.Id] =
                    member.HomeBranchId is Guid home && home != Guid.Empty ? [home] : [];
            }
        }

        if (branches.Count != 0 && assignmentRepository is not null)
        {
            var utcNow = DateTime.UtcNow;
            var assignments = assignmentRepository
                .AsNoTracking()
                .Where(a =>
                    a.TenantId == tenantId
                    && !a.IsDeleted
                    && a.ValidFrom <= utcNow
                    && (a.ValidTo == null || a.ValidTo >= utcNow)
                )
                .Select(a => new { a.StaffMemberId, a.OrganizationUnitId })
                .AsAsyncEnumerable();
            await foreach (var row in assignments.WithCancellation(ct))
            {
                if (
                    TryParseIdentifier(idEncryption, row.StaffMemberId, out var staffId)
                    && branches.TryGetValue(staffId, out var units)
                    && TryParseIdentifier(idEncryption, row.OrganizationUnitId, out var unitId)
                )
                    units.Add(unitId);
            }
        }
        return branches.ToDictionary(pair => pair.Key, pair => (IReadOnlySet<Guid>)pair.Value);
    }

    internal static async Task<HashSet<Guid>> LoadAssignedStaffIdsForBranchAsync(
        IStaffAssignmentRepository? assignmentRepository,
        IIdEncryptionService? idEncryption,
        Guid tenantId,
        Guid branchId,
        CancellationToken ct
    )
    {
        if (assignmentRepository is null)
        {
            return new HashSet<Guid>();
        }

        var utcNow = DateTime.UtcNow;
        var rows = await assignmentRepository
            .AsNoTracking()
            .Where(a =>
                a.TenantId == tenantId
                && !a.IsDeleted
                && a.ValidFrom <= utcNow
                && (a.ValidTo == null || a.ValidTo >= utcNow)
            )
            .Select(a => new { a.StaffMemberId, a.OrganizationUnitId })
            .ToListAsync(ct);

        var staffIds = new HashSet<Guid>();
        foreach (var row in rows)
        {
            if (
                TryParseIdentifier(idEncryption, row.OrganizationUnitId, out var unitId)
                && unitId == branchId
                && TryParseIdentifier(idEncryption, row.StaffMemberId, out var staffId)
            )
            {
                staffIds.Add(staffId);
            }
        }

        return staffIds;
    }

    internal static string ResolveDisplayName(
        string? fullName,
        string firstName,
        string lastName
    ) => !string.IsNullOrWhiteSpace(fullName) ? fullName.Trim() : $"{firstName} {lastName}".Trim();

    private static bool TryParseIdentifier(
        IIdEncryptionService? idEncryption,
        string? raw,
        out Guid parsed
    )
    {
        parsed = Guid.Empty;
        if (string.IsNullOrWhiteSpace(raw))
        {
            return false;
        }

        var trimmed = raw.Trim();
        if (Guid.TryParse(trimmed, out parsed))
        {
            return parsed != Guid.Empty;
        }

        if (idEncryption is not null)
        {
            var decrypted = idEncryption.TryDecrypt(trimmed);
            if (decrypted.HasValue && decrypted.Value != Guid.Empty)
            {
                parsed = decrypted.Value;
                return true;
            }
        }

        return false;
    }
}
