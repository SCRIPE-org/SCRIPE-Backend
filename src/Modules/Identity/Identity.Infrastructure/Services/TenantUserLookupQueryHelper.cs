using Core.Application.Abstractions.Crm;
using Core.Application.Search;
using Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Fuzzy post-filtering and display-name formatting helpers for <see cref="CrmTenantUserLookupReader"/>.
/// </summary>
internal static class TenantUserLookupQueryHelper
{
    public static async Task AppendFuzzyMatchesAsync(
        IdentityDbContext dbContext,
        Guid tenantId,
        string normalizedSearch,
        bool includeEmailInSearch,
        int clampedLimit,
        HashSet<Guid> seenIds,
        List<CrmAssigneeCandidateDto> results,
        CancellationToken ct
    )
    {
        var fuzzyPool = await dbContext
            .Users.AsNoTracking()
            .Where(a => a.TenantId != null && a.TenantId == tenantId && !a.IsDeleted && a.IsActive)
            .OrderBy(a => a.FirstName)
            .ThenBy(a => a.LastName)
            .Take(100)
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

        foreach (var a in fuzzyPool)
        {
            var fullText =
                $"{a.FirstName} {a.LastName} {a.Username} {a.PrimaryRole} {(includeEmailInSearch ? a.Email : null)}";
            if (IsFuzzyAssigneeMatch(fullText, normalizedSearch) && seenIds.Add(a.Id))
            {
                results.Add(
                    new CrmAssigneeCandidateDto(
                        a.Id,
                        "user",
                        BuildDisplayName(a.FirstName, a.LastName, a.Username),
                        string.IsNullOrWhiteSpace(a.PrimaryRole)
                            ? "Workspace Member"
                            : a.PrimaryRole,
                        a.Email
                    )
                );
            }
        }

        if (results.Count >= clampedLimit)
            return;

        var fuzzyCustomerAccounts = await dbContext
            .CustomerAccounts.AsNoTracking()
            .Where(u => u.TenantId == tenantId && !u.IsDeleted && u.IsActive)
            .OrderBy(u => u.FirstName)
            .ThenBy(u => u.LastName)
            .Take(100)
            .Select(u => new
            {
                u.Id,
                u.FirstName,
                u.LastName,
                u.Username,
                u.Email,
            })
            .ToListAsync(ct);

        foreach (var u in fuzzyCustomerAccounts)
        {
            var fullText =
                $"{u.FirstName} {u.LastName} {u.Username} {(includeEmailInSearch ? u.Email : null)}";
            if (IsFuzzyAssigneeMatch(fullText, normalizedSearch) && seenIds.Add(u.Id))
            {
                results.Add(
                    new CrmAssigneeCandidateDto(
                        u.Id,
                        "user",
                        BuildDisplayName(u.FirstName, u.LastName, u.Username),
                        "Member",
                        u.Email
                    )
                );
            }
        }
    }

    public static string BuildDisplayName(string? first, string? last, string? username)
    {
        var fullName = $"{first} {last}".Trim();
        if (!string.IsNullOrWhiteSpace(fullName))
            return fullName;

        return string.IsNullOrWhiteSpace(username) ? "Workspace Member" : username.Trim();
    }

    private static bool IsFuzzyAssigneeMatch(string candidateText, string normalizedQuery)
    {
        if (string.IsNullOrWhiteSpace(candidateText))
            return false;

        return MultilingualSearchNormalizer.TryNormalize(normalizedQuery, out var qNorm)
            && MultilingualSearchNormalizer.TryNormalize(candidateText, out var cNorm)
            && MultilingualSearchMatcher.TryMatch(qNorm, cNorm, out _);
    }
}
