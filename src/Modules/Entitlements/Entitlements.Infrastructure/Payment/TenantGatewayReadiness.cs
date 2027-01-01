using System.Collections.Frozen;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Connections;
using Core.Application.Authorization;
using Core.Application.Services.Connections;
using Core.Domain.Enums;
using Entitlements.Application.Abstractions;
using Entitlements.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Entitlements.Infrastructure.Payment;

/// <summary>
/// Read-only owner adapter. The merchant is the one recorded by Entitlements. The
/// configuration verification flag does not attest a provider-side merchant identity.
/// Availability of encrypted fields is checked in SQL without reading their values.
/// </summary>
public sealed class TenantGatewayReadiness(
    EntitlementsDbContext db,
    ICurrentUser actor,
    IPermissionChecker permissions,
    IDateTimeProvider clock,
    ConnectorRefreshCoordinator coordinator,
    ILogger<ConnectorPreCallGate> logger
) : ITenantGatewayReadiness
{
    private const string Permission = "tenant_payment_gateways.verify";
    private const string Capability = "gateway.readiness";
    private const string Version = "1.0.0";
    private static readonly FrozenSet<string> Purposes = new[] { Permission }.ToFrozenSet(
        StringComparer.Ordinal
    );
    private static readonly FrozenSet<string> Capabilities = new[] { Capability }.ToFrozenSet(
        StringComparer.Ordinal
    );

    /// <inheritdoc />
    public async Task<ConnectorOperationResult> CheckAsync(
        ConnectorOperationContext context,
        CancellationToken ct = default
    )
    {
        var adapter = context.ProviderKey switch
        {
            "paypal.sandbox" => new Adapter("paypal.sandbox", PaymentGatewayType.PayPal, true),
            "paypal.live" => new Adapter("paypal.live", PaymentGatewayType.PayPal, false),
            "paymob.sandbox" => new Adapter("paymob.sandbox", PaymentGatewayType.Paymob, true),
            "paymob.live" => new Adapter("paymob.live", PaymentGatewayType.Paymob, false),
            _ => null,
        };
        if (adapter is null)
        {
            return ConnectorOperationResult.Failure(
                ConnectorOperationOutcome.UnsupportedCapability,
                Core.Application.Common.Error.Validation(
                    "Connector.UnsupportedGateway",
                    "The gateway or environment is unsupported."
                )
            );
        }

        // Keep these ports local to this adapter. Never replace fail-closed Core defaults.
        var owner = new OwnerBinding(db, actor, permissions, clock, adapter);
        var gate = new ConnectorPreCallGate(owner, owner, coordinator, clock, logger);
        var result = await gate.AuthorizeAsync(adapter, context, ct);
        return result.IsSuccess
            ? ConnectorOperationResult.Success()
            : ConnectorOperationResult.Failure(result.Outcome, result.Error);
    }

    private sealed record Adapter(string ProviderKey, PaymentGatewayType Gateway, bool Sandbox)
        : IConnectorAdapter
    {
        public string ContractVersion => Version;
        public IReadOnlySet<string> SupportedCapabilities => Capabilities;

        public bool Supports(string capability) => Capabilities.Contains(capability);
    }

    private sealed class OwnerBinding(
        EntitlementsDbContext db,
        ICurrentUser actor,
        IPermissionChecker permissions,
        IDateTimeProvider clock,
        Adapter adapter
    ) : IConnectionBindingResolver, IConnectorCredentialVault
    {
        public async Task<ConnectionBindingResolution> ResolveUseBindingAsync(
            Guid tenantId,
            string providerKey,
            Guid? explicitConnectionId,
            string externalAccountId,
            string purpose,
            Guid actorPrincipalId,
            CancellationToken ct = default
        )
        {
            if (
                !actor.IsAuthenticated
                || actor.Id != actorPrincipalId
                || actor.TenantId != tenantId
                || actor.EffectiveTenantId != tenantId
                || providerKey != adapter.ProviderKey
                || purpose != Permission
                || !permissions.HasPermission(Permission)
                || explicitConnectionId is not Guid id
                || id == Guid.Empty
            )
                return new(ConnectionBindingResolutionStatus.PurposeDenied);

            var account = await db
                .TenantPaymentGateways.AsNoTracking()
                .Where(x =>
                    x.TenantId == tenantId
                    && x.Id == id
                    && !x.IsDeleted
                    && x.Gateway == adapter.Gateway
                    && x.IsTestMode == adapter.Sandbox
                    && x.IsEnabled
                    && x.IsVerified
                    && x.EncryptedApiKey != null
                    && x.EncryptedApiKey.Trim().Length > 0
                    && (
                        x.Gateway != PaymentGatewayType.PayPal
                        || (x.EncryptedSecretKey != null && x.EncryptedSecretKey.Trim().Length > 0)
                    )
                )
                .Select(x => x.MerchantId)
                .SingleOrDefaultAsync(ct);
            if (string.IsNullOrWhiteSpace(account))
                return new(ConnectionBindingResolutionStatus.NotFound);

            // Compare outside SQL to avoid provider-specific case and padding rules.
            if (!string.Equals(account, externalAccountId, StringComparison.Ordinal))
                return new(ConnectionBindingResolutionStatus.AccountMismatch);

            return new(
                ConnectionBindingResolutionStatus.Resolved,
                new ConnectionBindingDescriptor(
                    id,
                    tenantId,
                    providerKey,
                    account,
                    "Tenant",
                    IsActive: true,
                    IsVerified: true,
                    AllowsUse: true,
                    AllowsAdministration: false,
                    AllowedPurposes: Purposes,
                    ObservedAtUtc: new DateTimeOffset(clock.UtcNow, TimeSpan.Zero)
                )
            );
        }

        public async Task<ConnectorCredentialAcquireResult> AcquireUseOnlyHandleAsync(
            ConnectorOperationContext context,
            CancellationToken ct = default
        )
        {
            // Re-read current owner state at acquisition to catch revocation and replacement.
            var current = await ResolveUseBindingAsync(
                context.TenantId,
                context.ProviderKey,
                context.ConnectionId,
                context.ExternalAccountId,
                context.Purpose,
                context.ActorPrincipalId,
                ct
            );
            return current.Status == ConnectionBindingResolutionStatus.Resolved
                ? new(ConnectorCredentialAcquireStatus.Acquired, new ReadinessHandle(context))
                : new(ConnectorCredentialAcquireStatus.Revoked);
        }

        // The readiness capability owns no OAuth token or refresh grant.
        public Task<ConnectorCredentialAcquireResult> RefreshUseOnlyHandleAsync(
            ConnectorOperationContext context,
            IConnectorCredentialVaultHandle staleHandle,
            CancellationToken ct = default
        ) =>
            Task.FromResult(
                new ConnectorCredentialAcquireResult(ConnectorCredentialAcquireStatus.ScopeDenied)
            );
    }

    private sealed class ReadinessHandle(ConnectorOperationContext context)
        : IConnectorCredentialVaultHandle
    {
        public Guid ConnectionId => context.ConnectionId;
        public Guid TenantId => context.TenantId;
        public string ProviderKey => context.ProviderKey;
        public string ContractVersion => Version;
        public string ExternalAccountId => context.ExternalAccountId;
        public DateTimeOffset? ExpiresAtUtc => null;
        public bool IsUseOnly => true;
        public IReadOnlySet<string> AllowedCapabilities => Capabilities;
        public IReadOnlySet<string> AllowedPurposes => Purposes;

        public bool IsExpiredAt(DateTimeOffset utcNow) => false;
    }
}
