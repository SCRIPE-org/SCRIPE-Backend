using Contacts.Domain.Enums;
using Contacts.Infrastructure.DataExchange;
using Contacts.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Contacts.Infrastructure.Services;

/// <summary>
/// Email contact-point batch resolution helpers for <see cref="ContactNaturalKeyBatchResolver"/>.
/// </summary>
internal static partial class ContactNaturalKeyBatchResolver
{
    private static async Task ResolveByEmailsAsync(
        ContactsDbContext dbContext,
        Guid tenantId,
        ContactType targetType,
        IReadOnlyCollection<string> emails,
        Dictionary<string, Guid> byEmail,
        CancellationToken cancellationToken
    )
    {
        var emailVariants = new HashSet<string>(StringComparer.Ordinal);
        foreach (var rawEmail in emails)
        {
            if (string.IsNullOrWhiteSpace(rawEmail))
                continue;
            var trimmed = rawEmail.Trim();
            emailVariants.Add(trimmed);
            emailVariants.Add(trimmed.ToLowerInvariant());
            if (
                ContactDataExchangeHelpers.NormalizeContactValue(ContactPointType.Email, trimmed) is
                { } norm
            )
                emailVariants.Add(norm);
        }

        await QueryEmailChunksAsync(
            dbContext,
            tenantId,
            targetType,
            emailVariants,
            useLower: false,
            byEmail,
            cancellationToken
        );

        var remaining = emails
            .Where(e => !string.IsNullOrWhiteSpace(e))
            .Select(e => e.Trim())
            .Where(e => !byEmail.ContainsKey(e))
            .Select(e => e.ToLowerInvariant())
            .Distinct(StringComparer.Ordinal)
            .ToList();
        if (remaining.Count > 0)
            await QueryEmailChunksAsync(
                dbContext,
                tenantId,
                targetType,
                remaining,
                useLower: true,
                byEmail,
                cancellationToken
            );
    }

    private static async Task QueryEmailChunksAsync(
        ContactsDbContext dbContext,
        Guid tenantId,
        ContactType targetType,
        IReadOnlyCollection<string> probes,
        bool useLower,
        Dictionary<string, Guid> byEmail,
        CancellationToken cancellationToken
    )
    {
        foreach (var chunk in probes.Chunk(200))
        {
            var chunkList = chunk.ToList();
            var foundCps = await dbContext
                .ContactPoints.AsNoTracking()
                .Where(cp =>
                    cp.TenantId == tenantId
                    && !cp.IsDeleted
                    && cp.Type == ContactPointType.Email
                    && (
                        useLower
                            ? chunkList.Contains(cp.Value.ToLower())
                            : chunkList.Contains(cp.Value)
                    )
                )
                .Select(cp => new { cp.Value, cp.ContactId })
                .ToListAsync(cancellationToken);
            if (foundCps.Count == 0)
                continue;

            var validContactIds = new HashSet<Guid>();
            foreach (var pChunk in foundCps.Select(c => c.ContactId).Distinct().Chunk(200))
            {
                var pChunkIds = pChunk.ToList();
                var ids = await dbContext
                    .Contacts.AsNoTracking()
                    .Where(p =>
                        p.TenantId == tenantId
                        && !p.IsDeleted
                        && p.Type == targetType
                        && pChunkIds.Contains(p.Id)
                    )
                    .Select(p => p.Id)
                    .ToListAsync(cancellationToken);
                foreach (var id in ids)
                    validContactIds.Add(id);
            }

            foreach (var cp in foundCps)
            {
                if (validContactIds.Contains(cp.ContactId))
                    byEmail.TryAdd(cp.Value.Trim(), cp.ContactId);
            }
        }
    }
}
