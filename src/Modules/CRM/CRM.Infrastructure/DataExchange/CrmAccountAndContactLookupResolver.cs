using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using Core.Application.DataExchange;
using CRM.Application.Abstractions;
using CRM.Domain.Enums;
using CRM.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CRM.Infrastructure.DataExchange;

/// <summary>
/// Batch natural-key resolver for CRM Accounts and Contacts backing <see cref="CrmEntityLookupProvider"/>.
/// </summary>
internal static class CrmAccountAndContactLookupResolver
{
    public static async Task ResolveAccountsAsync(
        CRMDbContext db,
        ICrmContactDirectoryReadService contactReadService,
        IRestrictedFieldsResolver restrictedFields,
        ICurrentUser? currentUser,
        ICrmRecordVisibilityPolicy? visibilityPolicy,
        IReadOnlyList<string> cleanKeys,
        EntityLookupScope scope,
        Dictionary<string, EntityLookupRow> result,
        CancellationToken ct
    )
    {
        var fls = CrmExportVisibilityHelper.ExpandRestrictedFields(
            await restrictedFields.GetRestrictedFieldsAsync("crm.accounts", ct),
            CrmDataExchangeSecurityHelper.AccountAliases
        );
        var canSearchName =
            !fls.Contains("OrganizationNameEn") && !fls.Contains("OrganizationNameAr");
        if (!canSearchName)
            return;

        var q = await CrmDataExchangeSecurityHelper.TryApplyLookupVisibilityAsync(
            db.AccountContactRefs.AsNoTracking().Where(x => !x.IsDeleted && x.TenantId != null),
            scope,
            CrmGrantEntityType.Account,
            currentUser,
            visibilityPolicy,
            ct
        );
        if (q is null)
            return;

        var resolvedContacts = await contactReadService.ResolveContactIdsBatchAsync(
            "Organization",
            cleanKeys,
            Array.Empty<string>(),
            ct
        );

        List<Domain.Entities.CrmAccountContactRef> tenantAccs;
        if (resolvedContacts is not null)
        {
            var candidateContactIds = resolvedContacts
                .ByName.Values.Where(id => id != Guid.Empty)
                .Distinct()
                .ToList();
            tenantAccs = [];
            foreach (var idChunk in candidateContactIds.Chunk(200))
            {
                var idList = idChunk.ToList();
                tenantAccs.AddRange(await q.Where(x => idList.Contains(x.CanonicalContactId)).ToListAsync(ct));
            }
        }
        else
        {
            tenantAccs = await q.OrderByDescending(x => x.CreatedAt).Take(2000).ToListAsync(ct);
        }

        var summaries = await CrmDataExchangeHelpers.BatchResolveContactSummariesAsync(
            contactReadService,
            tenantAccs.Select(a => a.CanonicalContactId),
            ct
        );

        var byName = new Dictionary<string, EntityLookupRow>(StringComparer.OrdinalIgnoreCase);
        var rowByContactId = new Dictionary<Guid, EntityLookupRow>();
        foreach (var acc in tenantAccs)
        {
            if (!summaries.TryGetValue(acc.CanonicalContactId, out var summary))
                continue;

            var row = new EntityLookupRow(
                new EntityLookupItem(
                    acc.Id,
                    summary.LegalNameEn,
                    fls.Contains("CommercialTierCode") ? null : acc.CommercialTierCode,
                    summary.IsActive
                ),
                acc.TenantId
            );
            rowByContactId.TryAdd(acc.CanonicalContactId, row);
            if (
                !fls.Contains("OrganizationNameEn")
                && !string.IsNullOrWhiteSpace(summary.LegalNameEn)
            )
                byName.TryAdd(summary.LegalNameEn.Trim(), row);
            if (
                !fls.Contains("OrganizationNameAr")
                && !string.IsNullOrWhiteSpace(summary.LegalNameAr)
            )
                byName.TryAdd(summary.LegalNameAr.Trim(), row);
        }

        if (resolvedContacts is not null)
        {
            foreach (var kv in resolvedContacts.ByName)
            {
                if (rowByContactId.TryGetValue(kv.Value, out var row))
                    byName.TryAdd(kv.Key.Trim(), row);
            }
        }

        foreach (var k in cleanKeys)
        {
            if (byName.TryGetValue(k, out var matched))
                result[k] = matched;
        }
    }

    public static async Task ResolveContactsAsync(
        CRMDbContext db,
        ICrmContactDirectoryReadService contactReadService,
        IRestrictedFieldsResolver restrictedFields,
        ICurrentUser? currentUser,
        ICrmRecordVisibilityPolicy? visibilityPolicy,
        IReadOnlyList<string> cleanKeys,
        EntityLookupScope scope,
        Dictionary<string, EntityLookupRow> result,
        CancellationToken ct
    )
    {
        var fls = CrmExportVisibilityHelper.ExpandRestrictedFields(
            await restrictedFields.GetRestrictedFieldsAsync("crm.contacts", ct),
            CrmDataExchangeSecurityHelper.ContactAliases
        );
        var canSearchEmail = !fls.Contains("Email");
        var canSearchName = !fls.Contains("FullNameEn") && !fls.Contains("FullNameAr");
        if (!canSearchEmail && !canSearchName)
            return;

        var q = await CrmDataExchangeSecurityHelper.TryApplyLookupVisibilityAsync(
            db.PersonContactRefs.AsNoTracking().Where(x => !x.IsDeleted && x.TenantId != null),
            scope,
            CrmGrantEntityType.Contact,
            currentUser,
            visibilityPolicy,
            ct
        );
        if (q is null)
            return;

        var resolvedContacts = await contactReadService.ResolveContactIdsBatchAsync(
            "Person",
            canSearchName ? cleanKeys : Array.Empty<string>(),
            canSearchEmail ? cleanKeys : Array.Empty<string>(),
            ct
        );

        List<Domain.Entities.CrmPersonContactRef> tenantContacts;
        if (resolvedContacts is not null)
        {
            var candidateContactIds = resolvedContacts
                .ByEmail.Values.Concat(resolvedContacts.ByName.Values)
                .Where(id => id != Guid.Empty)
                .Distinct()
                .ToList();
            tenantContacts = [];
            foreach (var idChunk in candidateContactIds.Chunk(200))
            {
                var idList = idChunk.ToList();
                tenantContacts.AddRange(
                    await q.Where(x => idList.Contains(x.PersonContactId))
                        .OrderByDescending(x => x.CreatedAt)
                        .ToListAsync(ct)
                );
            }
            tenantContacts = tenantContacts.OrderByDescending(x => x.CreatedAt).ToList();
        }
        else
        {
            tenantContacts = await q.OrderByDescending(x => x.CreatedAt).Take(2000).ToListAsync(ct);
        }

        var canonicalContactIds = tenantContacts.Select(c => c.PersonContactId).Distinct().ToList();
        var summaries = await CrmDataExchangeHelpers.BatchResolveContactSummariesAsync(
            contactReadService,
            canonicalContactIds,
            ct
        );
        var contacts = canSearchEmail
            ? await CrmDataExchangeHelpers.BatchResolveContactPrimaryContactsAsync(
                contactReadService,
                canonicalContactIds,
                ct
            )
            : new Dictionary<Guid, (string? Email, string? Phone)>();

        var contactEntries = new List<(
            EntityLookupRow Row,
            Guid CanonicalContactId,
            string? Email,
            string? LegalNameEn,
            string? LegalNameAr
        )>(tenantContacts.Count);
        var rowByContactId = new Dictionary<Guid, EntityLookupRow>();
        foreach (var contact in tenantContacts)
        {
            if (!summaries.TryGetValue(contact.PersonContactId, out var summary))
                continue;
            contacts.TryGetValue(contact.PersonContactId, out var cp);
            var email = canSearchEmail ? cp.Email : null;

            var row = new EntityLookupRow(
                new EntityLookupItem(
                    contact.Id,
                    (canSearchName ? summary.LegalNameEn : email) ?? contact.Id.ToString(),
                    email ?? (fls.Contains("JobTitleSnapshot") ? null : contact.JobTitleSnapshot),
                    summary.IsActive
                ),
                contact.TenantId
            );
            rowByContactId.TryAdd(contact.PersonContactId, row);
            contactEntries.Add(
                (row, contact.PersonContactId, email, summary.LegalNameEn, summary.LegalNameAr)
            );
        }

        var byKey = new Dictionary<string, EntityLookupRow>(StringComparer.OrdinalIgnoreCase);
        if (canSearchEmail)
        {
            foreach (var entry in contactEntries)
            {
                if (!string.IsNullOrWhiteSpace(entry.Email))
                    byKey.TryAdd(entry.Email.Trim(), entry.Row);
            }
            if (resolvedContacts is not null)
            {
                foreach (var kv in resolvedContacts.ByEmail)
                {
                    if (rowByContactId.TryGetValue(kv.Value, out var row))
                        byKey.TryAdd(kv.Key.Trim(), row);
                }
            }
        }

        foreach (var entry in contactEntries)
        {
            if (!fls.Contains("FullNameEn") && !string.IsNullOrWhiteSpace(entry.LegalNameEn))
                byKey.TryAdd(entry.LegalNameEn.Trim(), entry.Row);
            if (!fls.Contains("FullNameAr") && !string.IsNullOrWhiteSpace(entry.LegalNameAr))
                byKey.TryAdd(entry.LegalNameAr.Trim(), entry.Row);
        }

        if (canSearchName && resolvedContacts is not null)
        {
            foreach (var kv in resolvedContacts.ByName)
            {
                if (rowByContactId.TryGetValue(kv.Value, out var row))
                    byKey.TryAdd(kv.Key.Trim(), row);
            }
        }

        foreach (var k in cleanKeys)
        {
            if (byKey.TryGetValue(k, out var matched))
                result[k] = matched;
        }
    }
}
