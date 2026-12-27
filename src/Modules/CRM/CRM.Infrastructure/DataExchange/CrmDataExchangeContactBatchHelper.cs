using Core.Application.Abstractions.Crm;
using Core.Application.DataExchange;
using CRM.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CRM.Infrastructure.DataExchange;

/// <summary>
/// Batch Contacts and CRM display-name resolution helpers extracted from <see cref="CrmDataExchangeHelpers"/>.
/// </summary>
internal static class CrmDataExchangeContactBatchHelper
{
    public static async Task<
        Dictionary<Guid, CrmContactMaskedSummaryDto>
    > BatchResolveContactSummariesAsync(
        ICrmContactDirectoryReadService? contactReadService,
        IEnumerable<Guid> canonicalContactIds,
        CancellationToken ct
    )
    {
        var result = new Dictionary<Guid, CrmContactMaskedSummaryDto>();
        if (contactReadService is null)
            return result;

        var distinctIds = canonicalContactIds.Where(id => id != Guid.Empty).Distinct().ToList();
        if (distinctIds.Count == 0)
            return result;

        var batch = await contactReadService.GetContactSummariesBatchAsync(distinctIds, ct);
        if (batch is not null)
        {
            foreach (var (pid, summary) in batch)
            {
                if (summary is not null)
                    result[pid] = summary;
            }
            return result;
        }

        foreach (var pid in distinctIds)
        {
            var summary = await contactReadService.GetContactSummaryAsync(pid, ct);
            if (summary is not null)
                result[pid] = summary;
        }

        return result;
    }

    public static async Task<Dictionary<Guid, string>> BatchResolveContactNamesAsync(
        ICrmContactDirectoryReadService? contactReadService,
        IEnumerable<Guid> canonicalContactIds,
        CancellationToken ct
    )
    {
        var summaries = await BatchResolveContactSummariesAsync(contactReadService, canonicalContactIds, ct);
        var names = new Dictionary<Guid, string>(summaries.Count);
        foreach (var (pid, summary) in summaries)
        {
            if (!string.IsNullOrWhiteSpace(summary.LegalNameEn))
                names[pid] = summary.LegalNameEn;
        }
        return names;
    }

    public static async Task<Dictionary<Guid, string>> BatchResolveAccountNamesAsync(
        CRMDbContext db,
        ICrmContactDirectoryReadService? contactReadService,
        Guid tenantId,
        IEnumerable<Guid> accountIds,
        CancellationToken ct
    )
    {
        var result = new Dictionary<Guid, string>();
        if (contactReadService is null)
            return result;

        var distinctAccountIds = accountIds.Where(id => id != Guid.Empty).Distinct().ToList();
        if (distinctAccountIds.Count == 0)
            return result;

        var accountContacts = await db
            .AccountContactRefs.AsNoTracking()
            .Where(a => a.TenantId == tenantId && !a.IsDeleted && distinctAccountIds.Contains(a.Id))
            .Select(a => new { a.Id, a.CanonicalContactId })
            .ToListAsync(ct);

        if (accountContacts.Count == 0)
            return result;

        var contactNames = await BatchResolveContactNamesAsync(
            contactReadService,
            accountContacts.Select(a => a.CanonicalContactId),
            ct
        );
        foreach (var item in accountContacts)
        {
            if (contactNames.TryGetValue(item.CanonicalContactId, out var name))
                result[item.Id] = name;
        }

        return result;
    }

    public static async Task<
        Dictionary<Guid, (string? Email, string? Phone)>
    > BatchResolveContactPrimaryContactsAsync(
        ICrmContactDirectoryReadService? contactReadService,
        IEnumerable<Guid> canonicalContactIds,
        CancellationToken ct
    )
    {
        var result = new Dictionary<Guid, (string? Email, string? Phone)>();
        if (contactReadService is null)
            return result;

        var distinctIds = canonicalContactIds.Where(id => id != Guid.Empty).Distinct().ToList();
        if (distinctIds.Count == 0)
            return result;

        var batch = await contactReadService.GetContactPointsBatchAsync(distinctIds, ct);
        if (batch is not null)
        {
            foreach (var (pid, cps) in batch)
            {
                result[pid] = ExtractPrimaryEmailAndPhone(cps);
            }
            return result;
        }

        foreach (var pid in distinctIds)
        {
            var cps = await contactReadService.GetContactPointsAsync(pid, ct);
            result[pid] = ExtractPrimaryEmailAndPhone(cps);
        }

        return result;
    }

    public static async Task<Dictionary<Guid, string>> BatchResolveLeadDisplayNamesAsync(
        CRMDbContext db,
        Guid tenantId,
        IEnumerable<Guid> leadIds,
        CancellationToken ct
    )
    {
        var distinctLeadIds = leadIds.Where(id => id != Guid.Empty).Distinct().ToList();
        if (distinctLeadIds.Count == 0)
            return new Dictionary<Guid, string>();

        var rows = await db
            .Leads.AsNoTracking()
            .Where(l => l.TenantId == tenantId && !l.IsDeleted && distinctLeadIds.Contains(l.Id))
            .Select(l => new
            {
                l.Id,
                l.Title,
                l.CompanyName,
                l.FirstName,
                l.LastName,
                l.Email,
            })
            .ToListAsync(ct);

        var result = new Dictionary<Guid, string>(rows.Count);
        foreach (var l in rows)
        {
            var fullName = string.Join(
                " ",
                new[] { l.FirstName, l.LastName }.Where(s => !string.IsNullOrWhiteSpace(s))
            );
            var display =
                !string.IsNullOrWhiteSpace(l.Title) ? l.Title
                : !string.IsNullOrWhiteSpace(l.CompanyName) ? l.CompanyName
                : !string.IsNullOrWhiteSpace(fullName) ? fullName
                : l.Email;

            if (!string.IsNullOrWhiteSpace(display))
                result[l.Id] = display;
        }

        return result;
    }

    private static (string? Email, string? Phone) ExtractPrimaryEmailAndPhone(
        IReadOnlyList<CrmContactPointDto> cps
    )
    {
        var email = cps.Where(cp =>
                string.Equals(cp.Kind, "Email", StringComparison.OrdinalIgnoreCase)
            )
            .OrderByDescending(cp => cp.IsPrimary)
            .FirstOrDefault()
            ?.Value;
        var phone = cps.Where(cp =>
                string.Equals(cp.Kind, "Phone", StringComparison.OrdinalIgnoreCase)
            )
            .OrderByDescending(cp => cp.IsPrimary)
            .FirstOrDefault()
            ?.Value;
        return (email, phone);
    }
}
