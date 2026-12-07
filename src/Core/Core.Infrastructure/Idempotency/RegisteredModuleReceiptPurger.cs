using Core.Application.Idempotency;
using Core.Domain.Entities;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.Database;
using Core.Infrastructure.RowLevelSecurity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Core.Infrastructure.Idempotency;

/// <summary>
/// Generic <see cref="IIdempotencyReceiptPurger"/> driven by <see cref="ModuleReceiptContextRegistry"/>.
/// Automatically purges expired <see cref="ModuleIdempotencyReceipt"/> rows across every module
/// registered via <c>AddModuleReceiptContext&lt;TDbContext&gt;(...)</c> so new modules such as
/// Academy never need custom duplicate purger implementations.
/// </summary>
public sealed class RegisteredModuleReceiptPurger : IIdempotencyReceiptPurger
{
    private readonly ModuleReceiptContextRegistry _registry;
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<RegisteredModuleReceiptPurger> _logger;

    /// <summary>
    /// Initializes a new instance of <see cref="RegisteredModuleReceiptPurger"/>.
    /// </summary>
    public RegisteredModuleReceiptPurger(
        ModuleReceiptContextRegistry registry,
        IServiceProvider serviceProvider,
        ILogger<RegisteredModuleReceiptPurger> logger
    )
    {
        _registry = registry;
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    /// <inheritdoc />
    public string ModuleName => "RegisteredModules";

    /// <inheritdoc />
    public async Task<int> PurgeExpiredReceiptsAsync(
        DateTime cutoffUtc,
        CancellationToken ct = default
    )
    {
        using var _ = RlsElevationScope.BeginAmbient(
            RlsElevationReason.BackgroundJob,
            "RegisteredModuleReceiptPurger.PurgeExpiredReceipts",
            _logger
        );
        var totalPurged = 0;

        foreach (var (moduleName, contextType) in _registry.RegisteredContexts)
        {
            if (_serviceProvider.GetService(contextType) is not DbContext dbContext)
            {
                continue;
            }

            if (dbContext.Model.FindEntityType(typeof(ModuleIdempotencyReceipt)) is null)
            {
                continue;
            }

            try
            {
                var expiredQuery = dbContext
                    .Set<ModuleIdempotencyReceipt>()
                    .IgnoreQueryFilters()
                    .Where(r => r.ExpiresAtUtc < cutoffUtc);

                int deleted;
                if (dbContext.Database.IsRelational())
                {
                    deleted = await expiredQuery.ExecuteDeleteAsync(ct);
                }
                else
                {
                    var expired = await expiredQuery.ToListAsync(ct);
                    deleted = expired.Count;
                    if (deleted > 0)
                    {
                        dbContext.Set<ModuleIdempotencyReceipt>().RemoveRange(expired);
                        await dbContext.SaveChangesAsync(ct);
                    }
                }

                totalPurged += deleted;

                if (deleted > 0)
                {
                    _logger.LogInformation(
                        "Purged {Count} expired idempotency receipt(s) for module {Module} older than {CutoffUtc:O}.",
                        deleted,
                        moduleName,
                        cutoffUtc
                    );
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogError(
                    ex,
                    "Failed to purge expired idempotency receipts for module {Module}.",
                    moduleName
                );
            }
        }

        return totalPurged;
    }
}
