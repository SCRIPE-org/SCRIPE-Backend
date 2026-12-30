using Contacts.Domain.Entities;
using Contacts.Domain.Enums;
using Contacts.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Contacts.Infrastructure.Services;

/// <summary>
/// Single-record relationship upsert helper for <see cref="CrmContactDirectoryWriteFacade"/>.
/// </summary>
internal static class ContactRelationshipUpsertHelper
{
    public static async Task EnsureRelationshipInternalAsync(
        ContactsDbContext dbContext,
        Guid tenantId,
        Guid? actorId,
        Guid sourceContactId,
        Guid targetContactId,
        string relationshipKind,
        CancellationToken cancellationToken
    )
    {
        var expectedContacts = sourceContactId == targetContactId ? 1 : 2;
        var ownedCount = await dbContext
            .Contacts.AsNoTracking()
            .CountAsync(
                p =>
                    !p.IsDeleted
                    && p.TenantId == tenantId
                    && (p.Id == sourceContactId || p.Id == targetContactId),
                cancellationToken
            );
        if (ownedCount != expectedContacts)
            return;

        var relType = Enum.TryParse<ContactRelationshipType>(
            relationshipKind,
            true,
            out var parsedRel
        )
            ? parsedRel
            : ContactRelationshipType.PrimaryContact;

        var existing = await dbContext.ContactRelationships.FirstOrDefaultAsync(
            r =>
                r.SourceContactId == sourceContactId
                && r.TargetContactId == targetContactId
                && r.RelationshipType == relType
                && r.TenantId == tenantId
                && !r.IsDeleted,
            cancellationToken
        );

        if (existing is null)
        {
            var utcNow = DateTime.UtcNow;
            dbContext.ContactRelationships.Add(
                new ContactRelationship
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    SourceContactId = sourceContactId,
                    TargetContactId = targetContactId,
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
