using Core.Domain.Abstractions;
using Communication.Domain.Entities;

namespace Communication.Domain.Interfaces;

public interface IMessageTemplateVersionRepository : IRepository<MessageTemplateVersion, Guid>
{
    Task<MessageTemplateVersion?> GetLatestVersionAsync(Guid templateId, CancellationToken ct = default);
}
