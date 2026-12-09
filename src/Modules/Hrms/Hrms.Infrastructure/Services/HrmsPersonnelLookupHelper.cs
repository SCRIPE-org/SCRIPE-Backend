using Core.Application.Abstractions;
using Hrms.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Infrastructure.Services;

/// <summary>
/// Branch-assignment resolution and display-name normalization helpers for <see cref="HrmsPersonnelDirectoryReader"/>.
/// </summary>
internal static class HrmsPersonnelLookupHelper
{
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
