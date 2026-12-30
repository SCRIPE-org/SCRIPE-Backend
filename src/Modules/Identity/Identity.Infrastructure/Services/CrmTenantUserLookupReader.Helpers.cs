using Core.Application.Abstractions.Crm;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Private read-only query candidate builders for <see cref="CrmTenantUserLookupReader"/>.
/// </summary>
public sealed partial class CrmTenantUserLookupReader
{
    private async Task AppendUserCandidatesAsync(
        Guid tenantId,
        string[] searchTokens,
        bool includeEmailInSearch,
        int clampedLimit,
        HashSet<Guid> seenIds,
        List<CrmAssigneeCandidateDto> results,
        CancellationToken ct
    )
    {
        var userQuery = _dbContext
            .Users.AsNoTracking()
            .Where(a => a.TenantId != null && a.TenantId == tenantId && !a.IsDeleted && a.IsActive);

        foreach (var tok in searchTokens)
        {
            var token = tok;
            userQuery = userQuery.Where(a =>
                (a.FirstName != null && a.FirstName.ToLower().Contains(token))
                || (a.LastName != null && a.LastName.ToLower().Contains(token))
                || a.Username.ToLower().Contains(token)
                || (includeEmailInSearch && a.Email != null && a.Email.ToLower().Contains(token))
                || a.UserRoles.Any(ar =>
                    !ar.IsDeleted
                    && (
                        ar.Role.NameEn.ToLower().Contains(token)
                        || ar.Role.Code.ToLower().Contains(token)
                    )
                )
            );
        }

        var userRows = await userQuery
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
                    .UserRoles.Where(ar => !ar.IsDeleted)
                    .Select(ar => ar.Role.NameEn)
                    .FirstOrDefault(),
            })
            .ToListAsync(ct);

        foreach (var a in userRows)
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
        var customerAccountQuery = _dbContext
            .CustomerAccounts.AsNoTracking()
            .Where(u => u.TenantId == tenantId && !u.IsDeleted && u.IsActive);

        foreach (var tok in searchTokens)
        {
            var token = tok;
            customerAccountQuery = customerAccountQuery.Where(u =>
                (u.FirstName != null && u.FirstName.ToLower().Contains(token))
                || (u.LastName != null && u.LastName.ToLower().Contains(token))
                || u.Username.ToLower().Contains(token)
                || (includeEmailInSearch && u.Email != null && u.Email.ToLower().Contains(token))
            );
        }

        var customerAccountRows = await customerAccountQuery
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

        foreach (var u in customerAccountRows)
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
