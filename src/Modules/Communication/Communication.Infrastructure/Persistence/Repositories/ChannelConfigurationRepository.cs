using Communication.Domain.Entities;
using Communication.Domain.Enums;
using Communication.Domain.Interfaces;
using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Communication.Infrastructure.Persistence.Repositories;

/// <summary>
/// Represents the ChannelConfigurationRepository type.
/// </summary>
public class ChannelConfigurationRepository
    : Repository<ChannelConfiguration, Guid>,
        IChannelConfigurationRepository
{
    public ChannelConfigurationRepository(CommunicationDbContext context)
        : base(context) { }

    public async Task<ChannelConfiguration?> GetActiveConfigAsync(
        Guid tenantId,
        MessageChannel channel,
        CancellationToken ct = default
    )
    {
        return await AsQueryable()
            .FirstOrDefaultAsync(
                c => c.TenantId == tenantId && c.Channel == channel && c.IsActive,
                ct
            );
    }
}
