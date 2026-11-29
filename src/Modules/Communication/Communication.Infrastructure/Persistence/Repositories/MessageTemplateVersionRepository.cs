using Communication.Domain.Entities;
using Communication.Domain.Interfaces;
using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Communication.Infrastructure.Persistence.Repositories;

/// <summary>
/// Represents the MessageTemplateVersionRepository type.
/// </summary>
public class MessageTemplateVersionRepository
    : Repository<MessageTemplateVersion, Guid>,
        IMessageTemplateVersionRepository
{
    public MessageTemplateVersionRepository(CommunicationDbContext context)
        : base(context) { }

    public async Task<MessageTemplateVersion?> GetLatestVersionAsync(
        Guid templateId,
        CancellationToken ct = default
    )
    {
        return await AsQueryable()
            .Where(v => v.TemplateId == templateId)
            .OrderByDescending(v => v.VersionNumber)
            .FirstOrDefaultAsync(ct);
    }
}
