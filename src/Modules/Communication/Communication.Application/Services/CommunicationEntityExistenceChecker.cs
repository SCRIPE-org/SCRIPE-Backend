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
public sealed class CommunicationEntityExistenceChecker(
    IMessageTemplateRepository messageTemplates
) : IEntityExistenceChecker
{
    public IReadOnlyList<string> HandledKeys { get; } = ["communication.message-template"];

    public async Task<bool> ExistsAsync(string entityTypeKey, Guid entityId, Guid? tenantId, CancellationToken ct)
    {
        return entityTypeKey switch
        {
            "communication.message-template" => await messageTemplates.GetByIdAsync(entityId, ct) is not null,
            _ => false,
        };
    }
}
