using System.Collections.ObjectModel;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Microsoft.EntityFrameworkCore;
using Contacts.Domain.Interfaces;

namespace Contacts.Infrastructure.Services;

/// <summary>
/// Default <see cref="IContactReader"/>: delegates to <see cref="IContactRepository"/>,
/// which is already tenant-filtered at the DbContext level. The explicit
/// <c>contact.TenantId != tenantId</c> check below is defense in depth — the loaded row's
/// tenant is verified rather than trusted as the only authorization, so a caller-supplied
/// <paramref name="tenantId"/>/<c>contactId</c> mismatch can never appear valid even if the
/// ambient query filter were ever bypassed.
/// </summary>
public sealed class ContactReader : IContactReader
{
    private readonly IContactRepository _repository;

    public ContactReader(IContactRepository repository)
    {
        _repository = repository;
    }

    public async Task<Result<ContactSummary>> GetByIdAsync(
        Guid tenantId,
        Guid contactId,
        CancellationToken ct = default
    )
    {
        var contact = await _repository.GetByIdAsync(contactId, ct);

        // Identical outcome for "does not exist" and "exists in a different tenant" —
        // never let a foreign reference be distinguishable from an absent one.
        if (contact is null || contact.TenantId != tenantId)
        {
            return Error.NotFound(ErrorCodes.NotFound, "The referenced contact was not found.");
        }

        return new ContactSummary(contact.Id, tenantId, contact.DisplayName);
    }

    public async Task<IReadOnlyDictionary<Guid, string>> GetDisplayNamesByIdsAsync(
        Guid tenantId,
        IReadOnlyCollection<Guid> contactIds,
        CancellationToken ct = default
    )
    {
        if (tenantId == Guid.Empty || contactIds is null || contactIds.Count == 0)
        {
            return ReadOnlyDictionary<Guid, string>.Empty;
        }

        var distinctIds = contactIds.Where(id => id != Guid.Empty).Distinct().ToArray();
        if (distinctIds.Length == 0)
        {
            return ReadOnlyDictionary<Guid, string>.Empty;
        }

        var result = new Dictionary<Guid, string>(distinctIds.Length);
        foreach (var batch in distinctIds.Chunk(500))
        {
            var rows = await _repository
                .AsNoTracking()
                .Where(contact =>
                    contact.TenantId == tenantId && !contact.IsDeleted && batch.Contains(contact.Id)
                )
                .Select(contact => new { contact.Id, contact.DisplayName })
                .ToListAsync(ct);

            foreach (var row in rows)
            {
                if (!string.IsNullOrWhiteSpace(row.DisplayName))
                {
                    result[row.Id] = row.DisplayName;
                }
            }
        }

        return result.Count == 0 ? ReadOnlyDictionary<Guid, string>.Empty : result;
    }
}
