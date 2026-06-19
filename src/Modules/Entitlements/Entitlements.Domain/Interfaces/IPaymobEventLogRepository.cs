using Core.Domain.Abstractions;

namespace Entitlements.Domain.Interfaces;

public interface IPaymobEventLogRepository : IRepository<Entities.PaymobEventLog, Guid>
{
    Task<Entities.PaymobEventLog?> GetByEventIdAsync(
        string paymobEventId,
        CancellationToken ct = default);

    Task<int> CountByStatusAsync(string status, CancellationToken ct = default);

    Task<int> CountProcessingOlderThanAsync(
        DateTime cutoffUtc,
        CancellationToken ct = default);
}
