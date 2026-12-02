using Communication.Domain.Entities;
using Communication.Domain.Enums;
using Core.Domain.Abstractions;

namespace Communication.Domain.Interfaces;

/// <summary>
/// Represents the IChannelConfigurationRepository type.
/// </summary>
public interface IChannelConfigurationRepository : IRepository<ChannelConfiguration, Guid>
{
    Task<ChannelConfiguration?> GetActiveConfigAsync(
        Guid tenantId,
        MessageChannel channel,
        CancellationToken ct = default
    );
}
