using Microsoft.EntityFrameworkCore;
using PartyKernel.Domain.Entities;
using PartyKernel.Domain.Enums;
using PartyKernel.Infrastructure.Persistence;

namespace PartyKernel.Infrastructure.Services;

/// <summary>
/// Single-record relationship upsert helper for <see cref="CrmPartyWriteFacade"/>.
/// </summary>
internal static class PartyRelationshipUpsertHelper
{
    public static async Task EnsureRelationshipInternalAsync(
        PartyKernelDbContext dbContext,
        Guid tenantId,
        Guid? actorId,
        Guid sourcePartyId,
        Guid targetPartyId,
        string relationshipKind,
        CancellationToken cancellationToken
    )
    {
        var expectedParties = sourcePartyId == targetPartyId ? 1 : 2;
        var ownedCount = await dbContext
            .Parties.AsNoTracking()
            .CountAsync(
                p =>
                    !p.IsDeleted
                    && p.TenantId == tenantId
                    && (p.Id == sourcePartyId || p.Id == targetPartyId),
                cancellationToken
            );
        if (ownedCount != expectedParties)
            return;

        var relType = Enum.TryParse<PartyRelationshipType>(
            relationshipKind,
            true,
            out var parsedRel
        )
            ? parsedRel
            : PartyRelationshipType.PrimaryContact;

        var existing = await dbContext.PartyRelationships.FirstOrDefaultAsync(
            r =>
                r.SourcePartyId == sourcePartyId
                && r.TargetPartyId == targetPartyId
                && r.RelationshipType == relType
                && r.TenantId == tenantId
                && !r.IsDeleted,
            cancellationToken
        );

        if (existing is null)
        {
            var utcNow = DateTime.UtcNow;
            dbContext.PartyRelationships.Add(
                new PartyRelationship
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    SourcePartyId = sourcePartyId,
                    TargetPartyId = targetPartyId,
                    RelationshipType = relType,
                    ValidFrom = utcNow,
                    CreatedAt = utcNow,
                    CreatedBy = actorId,
                }
            );
            await dbContext.SaveChangesAsync(cancellationToken);
        }
    }
}
