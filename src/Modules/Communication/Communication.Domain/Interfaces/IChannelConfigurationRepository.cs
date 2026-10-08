using Core.Domain.Abstractions;
using Communication.Domain.Entities;
using Communication.Domain.Enums;

namespace Communication.Domain.Interfaces;

/// <summary>
/// Represents the IChannelConfigurationRepository type.
/// </summary>
public interface IChannelConfigurationRepository : IRepository<ChannelConfiguration, Guid>
{
    Task<ChannelConfiguration?> GetActiveConfigAsync(Guid tenantId, MessageChannel channel, CancellationToken ct = default);
}
