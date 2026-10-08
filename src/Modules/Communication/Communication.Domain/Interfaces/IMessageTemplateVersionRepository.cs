using Core.Domain.Abstractions;
using Communication.Domain.Entities;

namespace Communication.Domain.Interfaces;

/// <summary>
/// Represents the IMessageTemplateVersionRepository type.
/// </summary>
public interface IMessageTemplateVersionRepository : IRepository<MessageTemplateVersion, Guid>
{
    Task<MessageTemplateVersion?> GetLatestVersionAsync(Guid templateId, CancellationToken ct = default);
}
