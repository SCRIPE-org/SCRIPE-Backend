using Core.Application.Abstractions.Crm;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Private read-only query candidate builders for <see cref="CrmTenantUserLookupReader"/>.
/// </summary>
public sealed partial class CrmTenantUserLookupReader
{
    private async Task AppendAdminCandidatesAsync(
        Guid tenantId,
        string[] searchTokens,
        bool includeEmailInSearch,
        int clampedLimit,
        HashSet<Guid> seenIds,
        List<CrmAssigneeCandidateDto> results,
        CancellationToken ct
    )
    {
        var adminQuery = _dbContext
            .Admins.AsNoTracking()
            .Where(a => a.TenantId != null && a.TenantId == tenantId && !a.IsDeleted && a.IsActive);

        foreach (var tok in searchTokens)
        {
            var token = tok;
            adminQuery = adminQuery.Where(a =>
                (a.FirstName != null && a.FirstName.ToLower().Contains(token))
                || (a.LastName != null && a.LastName.ToLower().Contains(token))
                || a.Username.ToLower().Contains(token)
                || (includeEmailInSearch && a.Email != null && a.Email.ToLower().Contains(token))
                || a.AdminRoles.Any(ar =>
                    !ar.IsDeleted
                    && (
                        ar.Role.NameEn.ToLower().Contains(token)
                        || ar.Role.Code.ToLower().Contains(token)
                    )
                )
            );
        }

        var adminRows = await adminQuery
            .OrderBy(a => a.FirstName)
            .ThenBy(a => a.LastName)
            .ThenBy(a => a.Username)
            .Take(clampedLimit)
            .Select(a => new
            {
                a.Id,
                a.FirstName,
                a.LastName,
                a.Username,
                a.Email,
                PrimaryRole = a
                    .AdminRoles.Where(ar => !ar.IsDeleted)
                    .Select(ar => ar.Role.NameEn)
                    .FirstOrDefault(),
            })
            .ToListAsync(ct);

        foreach (var a in adminRows)
        {
            if (!seenIds.Add(a.Id))
                continue;
            results.Add(
                new CrmAssigneeCandidateDto(
                    a.Id,
                    "user",
                    TenantUserLookupQueryHelper.BuildDisplayName(
                        a.FirstName,
                        a.LastName,
                        a.Username
                    ),
                    string.IsNullOrWhiteSpace(a.PrimaryRole) ? "Workspace Member" : a.PrimaryRole,
                    a.Email
                )
            );
        }
    }

    private async Task AppendCustomerAccountCandidatesAsync(
        Guid tenantId,
        string[] searchTokens,
        bool includeEmailInSearch,
        int remaining,
        HashSet<Guid> seenIds,
        List<CrmAssigneeCandidateDto> results,
        CancellationToken ct
    )
    {
        var userQuery = _dbContext
            .CustomerAccounts.AsNoTracking()
            .Where(u => u.TenantId == tenantId && !u.IsDeleted && u.IsActive);

        foreach (var tok in searchTokens)
        {
            var token = tok;
            userQuery = userQuery.Where(u =>
                (u.FirstName != null && u.FirstName.ToLower().Contains(token))
                || (u.LastName != null && u.LastName.ToLower().Contains(token))
                || u.Username.ToLower().Contains(token)
                || (includeEmailInSearch && u.Email != null && u.Email.ToLower().Contains(token))
            );
        }

        var userRows = await userQuery
            .OrderBy(u => u.FirstName)
            .ThenBy(u => u.LastName)
            .ThenBy(u => u.Username)
            .Take(remaining)
            .Select(u => new
            {
                u.Id,
                u.FirstName,
                u.LastName,
                u.Username,
                u.Email,
            })
            .ToListAsync(ct);

        foreach (var u in userRows)
        {
            if (!seenIds.Add(u.Id))
                continue;
            results.Add(
                new CrmAssigneeCandidateDto(
                    u.Id,
                    "user",
                    TenantUserLookupQueryHelper.BuildDisplayName(
                        u.FirstName,
                        u.LastName,
                        u.Username
                    ),
                    "Member",
                    u.Email
                )
            );
        }
    }
}
