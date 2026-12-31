using System.Collections.Concurrent;
using Core.Application.Abstractions.Connections;
using Microsoft.Extensions.Logging;

namespace Core.Application.Services.Connections;

/// <summary>
/// Contract for enforcing the 5 pre-adapter execution gates before invoking any external connector.
/// </summary>
public interface IConnectorPreCallGate
{
    /// <summary>
    /// Evaluates capability/version, tenant/account/purpose authority, scoped use-only custody,
    /// single-flight refresh revalidation, and historical account continuity before returning
    /// an authorized <see cref="IConnectorCredentialVaultHandle"/>.
    /// </summary>
    Task<ConnectorOperationResult<IConnectorCredentialVaultHandle>> AuthorizeAsync(
        IConnectorAdapter adapter,
        ConnectorOperationContext context,
        CancellationToken ct = default
    );
}

/// <summary>
/// Process-wide single-flight coordinator keyed by <c>(TenantId, ConnectionId)</c>
/// ensuring concurrent credential refreshes serialize safely per connection without blocking
/// unrelated tenants or connections.
/// </summary>
public sealed class ConnectorRefreshCoordinator
{
    private readonly ConcurrentDictionary<(Guid TenantId, Guid ConnectionId), SemaphoreSlim> _locks =
        new();

    internal SemaphoreSlim GetLock(Guid tenantId, Guid connectionId) =>
        _locks.GetOrAdd((tenantId, connectionId), static _ => new SemaphoreSlim(1, 1));
}

/// <summary>
/// Enforces the 5 mandatory pre-adapter safety gates for connector execution:
/// 1. Capability and contract version check BEFORE any credential retrieval.
/// 2. Active tenant, verified external account, and purpose-bound use-grant authorization.
/// 3. Scoped use-only credential custody handle retrieval.
/// 4. Single-flight concurrent token refresh with post-refresh grant and version revalidation.
/// 5. Historical operation external-account continuity check requiring reconciliation on mismatch.
/// </summary>
public sealed partial class ConnectorPreCallGate : IConnectorPreCallGate
{
    private readonly IConnectionBindingResolver _bindingResolver;
    private readonly IConnectorCredentialVault _credentialVault;
    private readonly ConnectorRefreshCoordinator _refreshCoordinator;
    private readonly IDateTimeProvider _clock;
    private readonly ILogger<ConnectorPreCallGate> _logger;

    public ConnectorPreCallGate(
        IConnectionBindingResolver bindingResolver,
        IConnectorCredentialVault credentialVault,
        ConnectorRefreshCoordinator refreshCoordinator,
        IDateTimeProvider clock,
        ILogger<ConnectorPreCallGate> logger
    )
    {
        ArgumentNullException.ThrowIfNull(bindingResolver);
        ArgumentNullException.ThrowIfNull(credentialVault);
        ArgumentNullException.ThrowIfNull(refreshCoordinator);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(logger);

        _bindingResolver = bindingResolver;
        _credentialVault = credentialVault;
        _refreshCoordinator = refreshCoordinator;
        _clock = clock;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task<ConnectorOperationResult<IConnectorCredentialVaultHandle>> AuthorizeAsync(
        IConnectorAdapter adapter,
        ConnectorOperationContext context,
        CancellationToken ct = default
    )
    {
        ArgumentNullException.ThrowIfNull(adapter);
        ArgumentNullException.ThrowIfNull(context);

        // Gate 1: Capability & contract version check BEFORE credential or binding retrieval.
        var capabilityFailure = ValidateCapabilityAndVersion(adapter, context);
        if (capabilityFailure is not null)
        {
            LogGateRejected(
                _logger,
                context.TenantId,
                context.ConnectionId,
                context.ProviderKey,
                context.RequiredCapability,
                context.CorrelationId,
                capabilityFailure.Outcome
            );
            return capabilityFailure;
        }

        // Gate 2 (+ Gate 5 pre-flight continuity): Active tenant, verified external account,
        // deterministic connection binding, and purpose-bound use grant.
        var bindingResult = await AuthorizeBindingAsync(context, ct);
        if (bindingResult.Failure is not null)
        {
            LogGateRejected(
                _logger,
                context.TenantId,
                context.ConnectionId,
                context.ProviderKey,
                context.RequiredCapability,
                context.CorrelationId,
                bindingResult.Failure.Outcome
            );
            return bindingResult.Failure;
        }

        // Gate 3: Scoped use-only credential handle retrieval (no raw secrets).
        var acquireResult = await _credentialVault.AcquireUseOnlyHandleAsync(context, ct);
        var acquiredValidation = ValidateHandleAgainstContext(acquireResult, context);
        if (acquiredValidation.Failure is not null)
        {
            LogGateRejected(
                _logger,
                context.TenantId,
                context.ConnectionId,
                context.ProviderKey,
                context.RequiredCapability,
                context.CorrelationId,
                acquiredValidation.Failure.Outcome
            );
            return acquiredValidation.Failure;
        }

        var handle = acquiredValidation.Handle!;
        var nowUtc = new DateTimeOffset(DateTime.SpecifyKind(_clock.UtcNow, DateTimeKind.Utc));
        if (!handle.IsExpiredAt(nowUtc))
        {
            return ConnectorOperationResult.Success(handle);
        }

        // Gate 4: Single-flight concurrent refresh keyed by (TenantId, ConnectionId),
        // rechecking capability, contract version, and live binding/grant AFTER refresh.
        var connectionLock = _refreshCoordinator.GetLock(context.TenantId, context.ConnectionId);
        await connectionLock.WaitAsync(ct);
        try
        {
            // Re-check vault after waiting in case a concurrent caller already completed the refresh.
            var reacquire = await _credentialVault.AcquireUseOnlyHandleAsync(context, ct);
            var reacquireValidation = ValidateHandleAgainstContext(reacquire, context);
            if (reacquireValidation.Failure is not null)
            {
                return reacquireValidation.Failure;
            }

            var currentHandle = reacquireValidation.Handle!;
            var refreshedNow = new DateTimeOffset(
                DateTime.SpecifyKind(_clock.UtcNow, DateTimeKind.Utc)
            );
            if (!currentHandle.IsExpiredAt(refreshedNow))
            {
                var postCacheGrantFailure = await RevalidateGrantAndVersionAsync(
                    adapter,
                    context,
                    currentHandle,
                    refreshedNow,
                    ct
                );
                return postCacheGrantFailure
                    ?? ConnectorOperationResult.Success(currentHandle);
            }

            var refreshResult = await _credentialVault.RefreshUseOnlyHandleAsync(
                context,
                currentHandle,
                ct
            );
            var refreshValidation = ValidateHandleAgainstContext(refreshResult, context);
            if (refreshValidation.Failure is not null)
            {
                return refreshValidation.Failure;
            }

            var refreshedHandle = refreshValidation.Handle!;
            var postRefreshTime = new DateTimeOffset(
                DateTime.SpecifyKind(_clock.UtcNow, DateTimeKind.Utc)
            );
            var postRefreshFailure = await RevalidateGrantAndVersionAsync(
                adapter,
                context,
                refreshedHandle,
                postRefreshTime,
                ct
            );
            if (postRefreshFailure is not null)
            {
                LogGateRejected(
                    _logger,
                    context.TenantId,
                    context.ConnectionId,
                    context.ProviderKey,
                    context.RequiredCapability,
                    context.CorrelationId,
                    postRefreshFailure.Outcome
                );
                return postRefreshFailure;
            }

            return ConnectorOperationResult.Success(refreshedHandle);
        }
        finally
        {
            connectionLock.Release();
        }
    }

    private static ConnectorOperationResult<IConnectorCredentialVaultHandle>? ValidateCapabilityAndVersion(
        IConnectorAdapter adapter,
        ConnectorOperationContext context
    )
    {
        if (
            string.IsNullOrWhiteSpace(context.ProviderKey)
            || !string.Equals(
                adapter.ProviderKey,
                context.ProviderKey,
                StringComparison.OrdinalIgnoreCase
            )
        )
        {
            return ConnectorOperationResult.Failure<IConnectorCredentialVaultHandle>(
                ConnectorOperationOutcome.UnsupportedCapability,
                Error.Validation(
                    "Connector.ProviderMismatch",
                    "The selected connector adapter does not match the requested provider."
                )
            );
        }

        if (!ConnectorContractVersion.IsCompatible(adapter.ContractVersion, context.ContractVersion))
        {
            return ConnectorOperationResult.Failure<IConnectorCredentialVaultHandle>(
                ConnectorOperationOutcome.UnsupportedCapability,
                Error.Validation(
                    "Connector.IncompatibleContractVersion",
                    "The connector adapter contract version is incompatible with the requested operation."
                )
            );
        }

        if (
            string.IsNullOrWhiteSpace(context.RequiredCapability)
            || !adapter.Supports(context.RequiredCapability)
        )
        {
            return ConnectorOperationResult.Failure<IConnectorCredentialVaultHandle>(
                ConnectorOperationOutcome.UnsupportedCapability,
                Error.Validation(
                    "Connector.UnsupportedCapability",
                    "The connector adapter does not support the requested capability."
                )
            );
        }

        return null;
    }

    private async Task<(
        ConnectionBindingDescriptor? Binding,
        ConnectorOperationResult<IConnectorCredentialVaultHandle>? Failure
    )> AuthorizeBindingAsync(ConnectorOperationContext context, CancellationToken ct)
    {
        if (
            context.TenantId == Guid.Empty
            || context.ConnectionId == Guid.Empty
            || context.ActorPrincipalId == Guid.Empty
            || string.IsNullOrWhiteSpace(context.ExternalAccountId)
            || string.IsNullOrWhiteSpace(context.Purpose)
        )
        {
            return (
                null,
                ConnectorOperationResult.Failure<IConnectorCredentialVaultHandle>(
                    ConnectorOperationOutcome.UnauthorizedBinding,
                    Error.Forbidden(
                        "Connector.InvalidContext",
                        "Tenant, connection, external account, purpose, and actor principal are required."
                    )
                )
            );
        }

        var resolution = await _bindingResolver.ResolveUseBindingAsync(
            context.TenantId,
            context.ProviderKey,
            context.ConnectionId,
            context.ExternalAccountId,
            context.Purpose,
            context.ActorPrincipalId,
            ct
        );

        switch (resolution.Status)
        {
            case ConnectionBindingResolutionStatus.AmbiguousSelection:
                return (
                    null,
                    ConnectorOperationResult.Failure<IConnectorCredentialVaultHandle>(
                        ConnectorOperationOutcome.UnauthorizedBinding,
                        Error.Conflict(
                            "Connector.AmbiguousBinding",
                            "Multiple matching connection bindings exist; explicit disambiguation is required."
                        )
                    )
                );

            case ConnectionBindingResolutionStatus.AccountMismatch:
                return (
                    null,
                    ConnectorOperationResult.Failure<IConnectorCredentialVaultHandle>(
                        ConnectorOperationOutcome.AccountMismatch,
                        Error.Conflict(
                            "Connector.AccountMismatch",
                            "The connection binding no longer matches the expected external account and requires reconciliation."
                        )
                    )
                );

            case ConnectionBindingResolutionStatus.Unavailable:
                return (
                    null,
                    ConnectorOperationResult.Failure<IConnectorCredentialVaultHandle>(
                        ConnectorOperationOutcome.UnknownOutcome,
                        Error.ServiceUnavailable(
                            "Connector.BindingUnavailable",
                            "Connection binding authority could not be verified."
                        )
                    )
                );

            case ConnectionBindingResolutionStatus.NotFound:
            case ConnectionBindingResolutionStatus.Revoked:
            case ConnectionBindingResolutionStatus.PurposeDenied:
                return (
                    null,
                    ConnectorOperationResult.Failure<IConnectorCredentialVaultHandle>(
                        ConnectorOperationOutcome.UnauthorizedBinding,
                        Error.Forbidden(
                            "Connector.UnauthorizedBinding",
                            "No active, purpose-authorized connection binding exists for this request."
                        )
                    )
                );
        }

        var binding = resolution.Binding;
        if (
            binding is null
            || binding.TenantId != context.TenantId
            || binding.ConnectionId != context.ConnectionId
            || !string.Equals(
                binding.ProviderKey,
                context.ProviderKey,
                StringComparison.OrdinalIgnoreCase
            )
            || !binding.IsActive
            || !binding.IsVerified
            || !binding.AllowsUse
            || !binding.AllowedPurposes.Contains(context.Purpose)
        )
        {
            return (
                null,
                ConnectorOperationResult.Failure<IConnectorCredentialVaultHandle>(
                    ConnectorOperationOutcome.UnauthorizedBinding,
                    Error.Forbidden(
                        "Connector.UnauthorizedBinding",
                        "Connection binding is inactive, unverified, or lacks operational use permission."
                    )
                )
            );
        }

        if (
            !string.Equals(
                binding.ExternalAccountId,
                context.ExternalAccountId,
                StringComparison.Ordinal
            )
        )
        {
            return (
                null,
                ConnectorOperationResult.Failure<IConnectorCredentialVaultHandle>(
                    ConnectorOperationOutcome.AccountMismatch,
                    Error.Conflict(
                        "Connector.AccountMismatch",
                        "Connection external account does not match the authorized target account."
                    )
                )
            );
        }

        // Gate 5: Historical operation continuity check — detect merchant/account replacement
        // on an existing connection before replaying or continuing prior business operations.
        if (
            !string.IsNullOrWhiteSpace(context.ExpectedPriorExternalAccountId)
            && !string.Equals(
                binding.ExternalAccountId,
                context.ExpectedPriorExternalAccountId,
                StringComparison.Ordinal
            )
        )
        {
            return (
                null,
                ConnectorOperationResult.Failure<IConnectorCredentialVaultHandle>(
                    ConnectorOperationOutcome.AccountMismatch,
                    Error.Conflict(
                        "Connector.HistoricalAccountMismatch",
                        "The configured external account changed since the original operation; reconciliation is required."
                    )
                )
            );
        }

        return (binding, null);
    }

    private static (
        IConnectorCredentialVaultHandle? Handle,
        ConnectorOperationResult<IConnectorCredentialVaultHandle>? Failure
    ) ValidateHandleAgainstContext(
        ConnectorCredentialAcquireResult result,
        ConnectorOperationContext context
    )
    {
        switch (result.Status)
        {
            case ConnectorCredentialAcquireStatus.TransientFailure:
                return (
                    null,
                    ConnectorOperationResult.Failure<IConnectorCredentialVaultHandle>(
                        ConnectorOperationOutcome.TransientFailure,
                        Error.ServiceUnavailable(
                            "Connector.CredentialTransientFailure",
                            "Temporary failure acquiring connector credential handle."
                        )
                    )
                );

            case ConnectorCredentialAcquireStatus.Unavailable:
                return (
                    null,
                    ConnectorOperationResult.Failure<IConnectorCredentialVaultHandle>(
                        ConnectorOperationOutcome.UnknownOutcome,
                        Error.ServiceUnavailable(
                            "Connector.CredentialVaultUnavailable",
                            "Connector credential vault is unavailable."
                        )
                    )
                );

            case ConnectorCredentialAcquireStatus.NotFound:
            case ConnectorCredentialAcquireStatus.Revoked:
            case ConnectorCredentialAcquireStatus.ScopeDenied:
                return (
                    null,
                    ConnectorOperationResult.Failure<IConnectorCredentialVaultHandle>(
                        ConnectorOperationOutcome.UnauthorizedBinding,
                        Error.Forbidden(
                            "Connector.CredentialUnauthorized",
                            "Connector credential is missing, revoked, or lacks requested scope."
                        )
                    )
                );
        }

        var handle = result.Handle;
        if (
            handle is null
            || !handle.IsUseOnly
            || handle.TenantId != context.TenantId
            || handle.ConnectionId != context.ConnectionId
            || !string.Equals(
                handle.ProviderKey,
                context.ProviderKey,
                StringComparison.OrdinalIgnoreCase
            )
            || !ConnectorContractVersion.IsCompatible(handle.ContractVersion, context.ContractVersion)
            || !handle.AllowedCapabilities.Contains(context.RequiredCapability)
            || !handle.AllowedPurposes.Contains(context.Purpose)
        )
        {
            return (
                null,
                ConnectorOperationResult.Failure<IConnectorCredentialVaultHandle>(
                    ConnectorOperationOutcome.UnauthorizedBinding,
                    Error.Forbidden(
                        "Connector.InvalidCredentialHandle",
                        "Credential handle does not satisfy tenant, use-only custody, capability, version, or purpose constraints."
                    )
                )
            );
        }

        if (
            !string.Equals(
                handle.ExternalAccountId,
                context.ExternalAccountId,
                StringComparison.Ordinal
            )
            || (
                !string.IsNullOrWhiteSpace(context.ExpectedPriorExternalAccountId)
                && !string.Equals(
                    handle.ExternalAccountId,
                    context.ExpectedPriorExternalAccountId,
                    StringComparison.Ordinal
                )
            )
        )
        {
            return (
                null,
                ConnectorOperationResult.Failure<IConnectorCredentialVaultHandle>(
                    ConnectorOperationOutcome.AccountMismatch,
                    Error.Conflict(
                        "Connector.AccountMismatch",
                        "Credential handle external account continuity check failed."
                    )
                )
            );
        }

        return (handle, null);
    }

    private async Task<ConnectorOperationResult<IConnectorCredentialVaultHandle>?> RevalidateGrantAndVersionAsync(
        IConnectorAdapter adapter,
        ConnectorOperationContext context,
        IConnectorCredentialVaultHandle refreshedHandle,
        DateTimeOffset utcNow,
        CancellationToken ct
    )
    {
        var capabilityFailure = ValidateCapabilityAndVersion(adapter, context);
        if (capabilityFailure is not null)
            return capabilityFailure;

        var bindingCheck = await AuthorizeBindingAsync(context, ct);
        if (bindingCheck.Failure is not null)
            return bindingCheck.Failure;

        if (refreshedHandle.IsExpiredAt(utcNow))
        {
            return ConnectorOperationResult.Failure<IConnectorCredentialVaultHandle>(
                ConnectorOperationOutcome.StaleCredential,
                Error.Unauthorized(
                    "Connector.StaleCredential",
                    "Refreshed connector credential is still expired."
                )
            );
        }

        return null;
    }

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "ConnectorPreCallGate rejected operation: Tenant={TenantId} Connection={ConnectionId} Provider={Provider} Capability={Capability} Correlation={CorrelationId} Outcome={Outcome}"
    )]
    private static partial void LogGateRejected(
        ILogger logger,
        Guid tenantId,
        Guid connectionId,
        string provider,
        string capability,
        string correlationId,
        ConnectorOperationOutcome outcome
    );
}

/// <summary>
/// Fail-closed default <see cref="IConnectionBindingResolver"/> used when no module-specific
/// binding resolver is registered in the host container.
/// </summary>
public sealed class FailClosedConnectionBindingResolver : IConnectionBindingResolver
{
    public Task<ConnectionBindingResolution> ResolveUseBindingAsync(
        Guid tenantId,
        string providerKey,
        Guid? explicitConnectionId,
        string externalAccountId,
        string purpose,
        Guid actorPrincipalId,
        CancellationToken ct = default
    ) =>
        Task.FromResult(
            new ConnectionBindingResolution(
                ConnectionBindingResolutionStatus.Unavailable,
                DiagnosticCode: "Connector.NoBindingResolverRegistered"
            )
        );
}

/// <summary>
/// Fail-closed default <see cref="IConnectorCredentialVault"/> used when no module-specific
/// credential vault is registered in the host container.
/// </summary>
public sealed class FailClosedConnectorCredentialVault : IConnectorCredentialVault
{
    public Task<ConnectorCredentialAcquireResult> AcquireUseOnlyHandleAsync(
        ConnectorOperationContext context,
        CancellationToken ct = default
    ) =>
        Task.FromResult(
            new ConnectorCredentialAcquireResult(
                ConnectorCredentialAcquireStatus.Unavailable,
                DiagnosticCode: "Connector.NoCredentialVaultRegistered"
            )
        );

    public Task<ConnectorCredentialAcquireResult> RefreshUseOnlyHandleAsync(
        ConnectorOperationContext context,
        IConnectorCredentialVaultHandle staleHandle,
        CancellationToken ct = default
    ) =>
        Task.FromResult(
            new ConnectorCredentialAcquireResult(
                ConnectorCredentialAcquireStatus.Unavailable,
                DiagnosticCode: "Connector.NoCredentialVaultRegistered"
            )
        );
}
