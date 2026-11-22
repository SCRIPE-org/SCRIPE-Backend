using Core.Application.Abstractions;
using Core.Domain.Abstractions;

namespace Communication.Application.Services;

/// <summary>
/// Answers existence checks for Communication's one entity type registered in
/// <see cref="CommunicationEntityTypeCatalog"/>. MessageTemplate.TenantId is
/// nullable (null = global/system template, shared across every tenant; set = a
/// tenant-specific override) -- the ambient EF tenant filter
/// (BaseDbContext.ApplyTenantFilters, applied by CommunicationDbContext) already
/// treats a null-TenantId row as visible under any tenant context, so a global
/// template correctly counts as "existing" for every tenant's custom-field value
/// reads/writes, while another tenant's private template does not. Same
/// ambient-filter reliance as every other module's checker in this codebase --
/// the explicit <c>tenantId</c> parameter is accepted for interface consistency
/// but the ambient filter already does the real enforcement.
/// </summary>
public sealed class CommunicationEntityExistenceChecker(IMessageTemplateRepository messageTemplates)
    : IEntityExistenceChecker
{
    public IReadOnlyList<string> HandledKeys { get; } = ["communication.message-template"];

    public async Task<bool> ExistsAsync(
        string entityTypeKey,
        Guid entityId,
        Guid? tenantId,
        CancellationToken ct
    )
    {
        return entityTypeKey switch
        {
            "communication.message-template" => await messageTemplates.GetByIdAsync(entityId, ct)
                is not null,
            _ => false,
        };
    }

    public async Task<IReadOnlySet<Guid>> ExistsBatchAsync(
        string entityTypeKey,
        IReadOnlyCollection<Guid> entityIds,
        Guid? tenantId,
        CancellationToken ct
    )
    {
        if (entityIds.Count == 0)
        {
            return new HashSet<Guid>();
        }

        IReadOnlyList<Guid> found = entityTypeKey switch
        {
            // IMessageTemplateRepository does not derive from IRepository<TEntity,TId> (it's a
            // hand-rolled interface), so it has no FindAsync to translate into a single
            // WHERE Id IN (...) query -- fall back to a SEQUENTIAL per-id GetByIdAsync loop
            // instead. Still N round trips, but never concurrent ones, so it does not
            // reproduce the "second operation on this context instance" bug this method
            // exists to fix.
            "communication.message-template" => await FindExistingSequentiallyAsync(
                entityIds,
                messageTemplates.GetByIdAsync,
                ct
            ),
            _ => [],
        };

        return found.ToHashSet();
    }

    private static async Task<List<Guid>> FindExistingSequentiallyAsync<T>(
        IReadOnlyCollection<Guid> entityIds,
        Func<Guid, CancellationToken, Task<T?>> getByIdAsync,
        CancellationToken ct
    )
        where T : class
    {
        var found = new List<Guid>(entityIds.Count);
        foreach (var id in entityIds)
        {
            if (await getByIdAsync(id, ct) is not null)
            {
                found.Add(id);
            }
        }
        return found;
    }
}
