using Core.Domain.RowLevelSecurity;

namespace Core.Infrastructure.RowLevelSecurity.Manifest;

/// <summary>
/// Composes the complete 378-table declarative RLS policy manifest across all 22 SCRIPE DbContexts
/// from bounded domain manifest catalogs and per-module shared infrastructure entities.
/// </summary>
internal static class RlsPolicyManifestCatalog
{
    public static IReadOnlyList<RlsEntityPolicySpec> BuildAll(IReadOnlyList<string> moduleNames)
    {
        var builder = new RlsManifestBuilder();

        // Shared per-DbContext infrastructure entities (22 DbContexts × 3 = 66)
        foreach (var module in moduleNames)
        {
            builder.Add(
                new RlsEntityPolicySpec(
                    "OutboxMessage",
                    module,
                    RlsTableTier.OutboxWriteAppend,
                    TenantIdColumnClrName: null,
                    Notes: "Transactional outbox message table: tenant INSERT append allowed, SELECT/UPDATE/DELETE strictly platform/bypass."
                )
            );
            builder.Add(
                new RlsEntityPolicySpec(
                    "InboxMessage",
                    module,
                    RlsTableTier.PlatformOnly,
                    TenantIdColumnClrName: null,
                    Notes: "Idempotent consumer inbox table: strictly platform/bypass for all operations."
                )
            );
            builder.Add(
                new RlsEntityPolicySpec(
                    "ModuleIdempotencyReceipt",
                    module,
                    RlsTableTier.PlatformInfraTenantScoped,
                    TenantIdColumnClrName: "TenantId",
                    PlatformEmptyGuidScoped: true,
                    Notes: "Durable idempotency receipts (Guid.Empty = platform scope)."
                )
            );
        }

        RlsCoreAndIdentityManifest.Register(builder);
        RlsCommercialAndFinanceManifest.Register(builder);
        RlsSportsAndVenueManifest.Register(builder);
        RlsPlatformServicesManifest.Register(builder);

        return builder.Build();
    }
}
