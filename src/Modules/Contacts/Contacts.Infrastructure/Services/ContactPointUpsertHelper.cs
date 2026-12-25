using Core.Application.Abstractions.Crm;
using Microsoft.EntityFrameworkCore;
using Contacts.Domain.Entities;
using Contacts.Domain.Enums;
using Contacts.Infrastructure.DataExchange;
using Contacts.Infrastructure.Persistence;

namespace Contacts.Infrastructure.Services;

/// <summary>
/// Single and batch contact-point persistence helpers for <see cref="CrmContactDirectoryWriteFacade"/>.
/// </summary>
internal static partial class PartyContactPointUpsertHelper
{
    public static async Task EnsureContactPointInternalAsync(
        ContactsDbContext dbContext,
        Guid tenantId,
        Guid? actorId,
        Guid contactId,
        string kind,
        string value,
        bool isPrimary,
        CancellationToken cancellationToken
    )
    {
        var cpType = ParseContactPointType(kind, value);
        var normalizedValue = PartyDataExchangeHelpers.NormalizeContactValue(cpType, value);
        if (normalizedValue is null)
            return;

        var ownsParty = await dbContext
            .Contacts.AsNoTracking()
            .AnyAsync(
                p => p.Id == contactId && p.TenantId == tenantId && !p.IsDeleted,
                cancellationToken
            );
        if (!ownsParty)
            return;

        var candidates = await dbContext
            .ContactPoints.Where(cp =>
                cp.ContactId == contactId
                && cp.TenantId == tenantId
                && !cp.IsDeleted
                && cp.Type == cpType
            )
            .ToListAsync(cancellationToken);

        var utcNow = DateTime.UtcNow;
        var comparer =
            cpType == ContactPointType.Email
                ? StringComparison.OrdinalIgnoreCase
                : StringComparison.Ordinal;
        var existing = candidates.FirstOrDefault(cp =>
            string.Equals(cp.Value, normalizedValue, comparer)
        );

        if (existing is not null)
        {
            if (
                PromotePrimaryFlagsIfNeeded(
                    candidates,
                    existing,
                    normalizedValue,
                    isPrimary,
                    actorId,
                    utcNow
                )
            )
            {
                existing.ModifiedAt = utcNow;
                existing.ModifiedBy = actorId;
                await dbContext.SaveChangesAsync(cancellationToken);
            }
            return;
        }

        if (isPrimary)
        {
            foreach (var otherPrimary in candidates.Where(cp => cp.IsPrimary))
            {
                otherPrimary.IsPrimary = false;
                otherPrimary.ModifiedAt = utcNow;
                otherPrimary.ModifiedBy = actorId;
            }
        }

        dbContext.ContactPoints.Add(
            new ContactPoint
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                ContactId = contactId,
                Type = cpType,
                Value = normalizedValue,
                IsPrimary = isPrimary,
                CreatedAt = utcNow,
                CreatedBy = actorId,
            }
        );
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public static async Task EnsureContactPointsBatchInternalAsync(
        ContactsDbContext dbContext,
        Guid tenantId,
        Guid? actorId,
        IReadOnlyList<BatchContactPointRequestItem> items,
        CancellationToken cancellationToken
    )
    {
        var normalized = new List<(
            Guid ContactId,
            ContactPointType Type,
            string Value,
            bool IsPrimary
        )>(items.Count);
        foreach (var item in items)
        {
            if (item.ContactId == Guid.Empty || string.IsNullOrWhiteSpace(item.Value))
                continue;

            var cpType = ParseContactPointType(item.Kind, item.Value);
            var cleanValue = PartyDataExchangeHelpers.NormalizeContactValue(cpType, item.Value);
            if (cleanValue is not null)
                normalized.Add((item.ContactId, cpType, cleanValue, item.IsPrimary));
        }

        if (normalized.Count == 0)
            return;

        var ownedPartyIds = await LoadOwnedPartyIdsAsync(
            dbContext,
            tenantId,
            normalized.Select(n => n.ContactId).Distinct().ToList(),
            cancellationToken
        );
        if (ownedPartyIds.Count == 0)
            return;

        var trackedContactsByParty = await LoadTrackedContactsByPartyAsync(
            dbContext,
            tenantId,
            ownedPartyIds,
            cancellationToken
        );
        var utcNow = DateTime.UtcNow;
        foreach (var entry in normalized)
        {
            if (!ownedPartyIds.Contains(entry.ContactId))
                continue;

            UpsertBatchContactPoint(
                dbContext,
                entry.ContactId,
                tenantId,
                entry.Type,
                entry.Value,
                entry.IsPrimary,
                actorId,
                utcNow,
                trackedContactsByParty
            );
        }

        if (dbContext.ChangeTracker.HasChanges())
            await dbContext.SaveChangesAsync(cancellationToken);
    }
}
