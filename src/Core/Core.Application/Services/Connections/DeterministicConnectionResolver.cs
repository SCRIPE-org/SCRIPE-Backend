using Core.Application.Abstractions.Connections;
using Microsoft.Extensions.Logging;

namespace Core.Application.Services.Connections;

/// <summary>
/// Deterministic connection resolver enforcing priority-based multi-account selection
/// (<see cref="ConnectionResolutionTier"/>), ambiguity and default-conflict quarantine, and
/// immutable historical operation pinning per CON-DEC-05.
/// </summary>
public sealed partial class DeterministicConnectionResolver
    : IDeterministicConnectionResolver,
      IConnectionBindingResolver
{
    private readonly IConnectionBindingCatalog _catalog;
    private readonly IOperationConnectionPinStore _pinStore;
    private readonly IConnectionQuarantineStore _quarantineStore;
    private readonly ILogger<DeterministicConnectionResolver> _logger;
    private readonly TimeProvider _timeProvider;

    /// <summary>Initializes a new <see cref="DeterministicConnectionResolver"/>.</summary>
    public DeterministicConnectionResolver(
        IConnectionBindingCatalog catalog,
        IOperationConnectionPinStore pinStore,
        IConnectionQuarantineStore quarantineStore,
        ILogger<DeterministicConnectionResolver> logger,
        TimeProvider? timeProvider = null
    )
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(pinStore);
        ArgumentNullException.ThrowIfNull(quarantineStore);
        ArgumentNullException.ThrowIfNull(logger);

        _catalog = catalog;
        _pinStore = pinStore;
        _quarantineStore = quarantineStore;
        _logger = logger;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    /// <inheritdoc />
    public async Task<ConnectionResolutionResult> ResolveAsync(
        ConnectionResolutionRequest request,
        CancellationToken ct = default
    )
    {
        ArgumentNullException.ThrowIfNull(request);

        if (
            request.TenantId == Guid.Empty
            || string.IsNullOrWhiteSpace(request.ProviderKey)
            || string.IsNullOrWhiteSpace(request.Purpose)
        )
        {
            return new ConnectionResolutionResult(
                ConnectionBindingResolutionStatus.NotFound,
                DiagnosticCode: "Connector.ResolutionInvalidRequest"
            );
        }

        var providerKey = request.ProviderKey.Trim();
        var purpose = request.Purpose.Trim();

        return request.Mode == ConnectionResolutionMode.HistoricalPinnedOperation
            ? await ResolveHistoricalPinnedAsync(request, providerKey, purpose, ct)
                .ConfigureAwait(false)
            : await ResolveNewOperationAsync(request, providerKey, purpose, ct)
                .ConfigureAwait(false);
    }

    /// <inheritdoc />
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
        var result = await ResolveAsync(
                new ConnectionResolutionRequest(
                    TenantId: tenantId,
                    ProviderKey: providerKey,
                    Purpose: purpose,
                    ActorPrincipalId: actorPrincipalId,
                    Mode: ConnectionResolutionMode.NewOperation,
                    ExplicitConnectionId: explicitConnectionId,
                    ExplicitExternalAccountId: string.IsNullOrWhiteSpace(externalAccountId)
                        ? null
                        : externalAccountId,
                    AllowTenantDefaultFallback: true,
                    AllowPlatformManagedFallback: false
                ),
                ct
            )
            .ConfigureAwait(false);

        return new ConnectionBindingResolution(result.Status, result.Binding, result.DiagnosticCode);
    }

    private async Task<ConnectionResolutionResult> ResolveHistoricalPinnedAsync(
        ConnectionResolutionRequest request,
        string providerKey,
        string purpose,
        CancellationToken ct
    )
    {
        if (string.IsNullOrWhiteSpace(request.OperationPinKey))
        {
            var entry = await QuarantineAsync(
                    request.TenantId,
                    providerKey,
                    request.ExplicitConnectionId,
                    null,
                    ConnectionQuarantineReason.HistoricalBindingUnavailable,
                    "Connector.HistoricalPinKeyMissing",
                    ct
                )
                .ConfigureAwait(false);

            return new ConnectionResolutionResult(
                ConnectionBindingResolutionStatus.NotFound,
                QuarantineEntry: entry,
                DiagnosticCode: "Connector.HistoricalPinKeyMissing"
            );
        }

        var pinKey = request.OperationPinKey.Trim();
        var pin = await _pinStore.GetAsync(request.TenantId, pinKey, ct).ConfigureAwait(false);
        if (pin is null)
        {
            var entry = await QuarantineAsync(
                    request.TenantId,
                    providerKey,
                    request.ExplicitConnectionId,
                    pinKey,
                    ConnectionQuarantineReason.HistoricalBindingUnavailable,
                    "Connector.HistoricalPinNotFound",
                    ct
                )
                .ConfigureAwait(false);

            return new ConnectionResolutionResult(
                ConnectionBindingResolutionStatus.NotFound,
                QuarantineEntry: entry,
                DiagnosticCode: "Connector.HistoricalPinNotFound"
            );
        }

        if (
            pin.TenantId != request.TenantId
            || !string.Equals(pin.ProviderKey, providerKey, StringComparison.OrdinalIgnoreCase)
        )
        {
            var entry = await QuarantineAsync(
                    request.TenantId,
                    providerKey,
                    pin.ConnectionId,
                    pinKey,
                    ConnectionQuarantineReason.HistoricalAccountMismatch,
                    "Connector.HistoricalProviderMismatch",
                    ct
                )
                .ConfigureAwait(false);

            return new ConnectionResolutionResult(
                ConnectionBindingResolutionStatus.AccountMismatch,
                OperationPin: pin,
                QuarantineEntry: entry,
                DiagnosticCode: "Connector.HistoricalProviderMismatch"
            );
        }

        if (request.ExplicitConnectionId is Guid explicitConnId && explicitConnId != pin.ConnectionId)
        {
            var entry = await QuarantineAsync(
                    request.TenantId,
                    providerKey,
                    pin.ConnectionId,
                    pinKey,
                    ConnectionQuarantineReason.UnauthorizedFallbackAttempt,
                    "Connector.HistoricalConnectionOverrideRejected",
                    ct
                )
                .ConfigureAwait(false);

            return new ConnectionResolutionResult(
                ConnectionBindingResolutionStatus.AccountMismatch,
                OperationPin: pin,
                QuarantineEntry: entry,
                DiagnosticCode: "Connector.HistoricalConnectionOverrideRejected"
            );
        }

        if (
            !string.IsNullOrWhiteSpace(request.ExplicitExternalAccountId)
            && !string.Equals(
                request.ExplicitExternalAccountId.Trim(),
                pin.ExternalAccountId,
                StringComparison.OrdinalIgnoreCase
            )
        )
        {
            var entry = await QuarantineAsync(
                    request.TenantId,
                    providerKey,
                    pin.ConnectionId,
                    pinKey,
                    ConnectionQuarantineReason.HistoricalAccountMismatch,
                    "Connector.HistoricalAccountOverrideRejected",
                    ct
                )
                .ConfigureAwait(false);

            return new ConnectionResolutionResult(
                ConnectionBindingResolutionStatus.AccountMismatch,
                OperationPin: pin,
                QuarantineEntry: entry,
                DiagnosticCode: "Connector.HistoricalAccountOverrideRejected"
            );
        }

        var tenantCandidates = await _catalog
            .GetTenantBindingsAsync(request.TenantId, providerKey, ct)
            .ConfigureAwait(false);

        var candidate = tenantCandidates.FirstOrDefault(c => c.ConnectionId == pin.ConnectionId);
        if (candidate is null)
        {
            var platformCandidates = await _catalog
                .GetPlatformManagedBindingsAsync(providerKey, ct)
                .ConfigureAwait(false);
            candidate = platformCandidates.FirstOrDefault(c =>
                c.ConnectionId == pin.ConnectionId
                && (c.IsPlatformManaged || c.TenantId == request.TenantId)
            );
        }

        if (candidate is null)
        {
            var entry = await QuarantineAsync(
                    request.TenantId,
                    providerKey,
                    pin.ConnectionId,
                    pinKey,
                    ConnectionQuarantineReason.HistoricalBindingUnavailable,
                    "Connector.HistoricalConnectionNotFound",
                    ct
                )
                .ConfigureAwait(false);

            return new ConnectionResolutionResult(
                ConnectionBindingResolutionStatus.NotFound,
                OperationPin: pin,
                QuarantineEntry: entry,
                DiagnosticCode: "Connector.HistoricalConnectionNotFound"
            );
        }

        if (
            !string.Equals(
                candidate.ProviderKey,
                providerKey,
                StringComparison.OrdinalIgnoreCase
            )
        )
        {
            var entry = await QuarantineAsync(
                    request.TenantId,
                    providerKey,
                    pin.ConnectionId,
                    pinKey,
                    ConnectionQuarantineReason.HistoricalAccountMismatch,
                    "Connector.HistoricalCandidateProviderMismatch",
                    ct
                )
                .ConfigureAwait(false);

            return new ConnectionResolutionResult(
                ConnectionBindingResolutionStatus.AccountMismatch,
                OperationPin: pin,
                QuarantineEntry: entry,
                DiagnosticCode: "Connector.HistoricalCandidateProviderMismatch"
            );
        }

        if (!candidate.IsPlatformManaged && candidate.TenantId != request.TenantId)
        {
            var entry = await QuarantineAsync(
                    request.TenantId,
                    providerKey,
                    pin.ConnectionId,
                    pinKey,
                    ConnectionQuarantineReason.UnauthorizedFallbackAttempt,
                    "Connector.HistoricalCrossTenantBinding",
                    ct
                )
                .ConfigureAwait(false);

            return new ConnectionResolutionResult(
                ConnectionBindingResolutionStatus.Unavailable,
                OperationPin: pin,
                QuarantineEntry: entry,
                DiagnosticCode: "Connector.HistoricalCrossTenantBinding"
            );
        }

        if (
            !string.Equals(
                candidate.ExternalAccountId,
                pin.ExternalAccountId,
                StringComparison.OrdinalIgnoreCase
            )
        )
        {
            var entry = await QuarantineAsync(
                    request.TenantId,
                    providerKey,
                    pin.ConnectionId,
                    pinKey,
                    ConnectionQuarantineReason.HistoricalAccountMismatch,
                    "Connector.HistoricalExternalAccountDrifted",
                    ct
                )
                .ConfigureAwait(false);

            return new ConnectionResolutionResult(
                ConnectionBindingResolutionStatus.AccountMismatch,
                OperationPin: pin,
                QuarantineEntry: entry,
                DiagnosticCode: "Connector.HistoricalExternalAccountDrifted"
            );
        }

        if (!candidate.IsActive || !candidate.AllowsUse)
        {
            var entry = await QuarantineAsync(
                    request.TenantId,
                    providerKey,
                    pin.ConnectionId,
                    pinKey,
                    ConnectionQuarantineReason.HistoricalBindingUnavailable,
                    "Connector.HistoricalBindingRevokedOrDisabled",
                    ct
                )
                .ConfigureAwait(false);

            return new ConnectionResolutionResult(
                ConnectionBindingResolutionStatus.Revoked,
                OperationPin: pin,
                QuarantineEntry: entry,
                DiagnosticCode: "Connector.HistoricalBindingRevokedOrDisabled"
            );
        }

        if (!candidate.IsVerified)
        {
            var entry = await QuarantineAsync(
                    request.TenantId,
                    providerKey,
                    pin.ConnectionId,
                    pinKey,
                    ConnectionQuarantineReason.HistoricalBindingUnavailable,
                    "Connector.HistoricalBindingUnverified",
                    ct
                )
                .ConfigureAwait(false);

            return new ConnectionResolutionResult(
                ConnectionBindingResolutionStatus.Unavailable,
                OperationPin: pin,
                QuarantineEntry: entry,
                DiagnosticCode: "Connector.HistoricalBindingUnverified"
            );
        }

        if (!IsPurposeAllowed(candidate, purpose))
        {
            var entry = await QuarantineAsync(
                    request.TenantId,
                    providerKey,
                    pin.ConnectionId,
                    pinKey,
                    ConnectionQuarantineReason.HistoricalBindingUnavailable,
                    "Connector.HistoricalPurposeDenied",
                    ct
                )
                .ConfigureAwait(false);

            return new ConnectionResolutionResult(
                ConnectionBindingResolutionStatus.PurposeDenied,
                OperationPin: pin,
                QuarantineEntry: entry,
                DiagnosticCode: "Connector.HistoricalPurposeDenied"
            );
        }

        LogResolvedConnection(_logger, request.TenantId, providerKey, candidate.ConnectionId, ConnectionResolutionTier.PinnedOperation);
        return new ConnectionResolutionResult(
            ConnectionBindingResolutionStatus.Resolved,
            Tier: ConnectionResolutionTier.PinnedOperation,
            Binding: candidate.ToDescriptor(),
            OperationPin: pin,
            DiagnosticCode: "Connector.ResolvedPinnedOperation"
        );
    }

    private async Task<ConnectionResolutionResult> ResolveNewOperationAsync(
        ConnectionResolutionRequest request,
        string providerKey,
        string purpose,
        CancellationToken ct
    )
    {
        var rawTenantBindings = await _catalog
            .GetTenantBindingsAsync(request.TenantId, providerKey, ct)
            .ConfigureAwait(false);

        var tenantCandidates = rawTenantBindings
            .Where(c =>
                c.TenantId == request.TenantId
                && string.Equals(c.ProviderKey, providerKey, StringComparison.OrdinalIgnoreCase)
            )
            .ToList();

        var hasExplicitConnectionId = request.ExplicitConnectionId.HasValue;
        var hasExplicitAccountId = !string.IsNullOrWhiteSpace(request.ExplicitExternalAccountId);

        if (hasExplicitConnectionId || hasExplicitAccountId)
        {
            return await ResolveExplicitSelectionAsync(
                    request,
                    providerKey,
                    purpose,
                    tenantCandidates,
                    ct
                )
                .ConfigureAwait(false);
        }

        var eligibleTenant = tenantCandidates
            .Where(c => IsEligibleForUse(c, purpose))
            .ToList();

        // Any conflicting defaults among eligible bindings must quarantine immediately.
        var eligibleDefaults = eligibleTenant.Where(c => c.IsDefault).ToList();
        if (eligibleDefaults.Count > 1)
        {
            var entry = await QuarantineAsync(
                    request.TenantId,
                    providerKey,
                    null,
                    request.OperationPinKey,
                    ConnectionQuarantineReason.MultipleTenantDefaults,
                    "Connector.MultipleTenantDefaults",
                    ct
                )
                .ConfigureAwait(false);

            return new ConnectionResolutionResult(
                ConnectionBindingResolutionStatus.AmbiguousSelection,
                QuarantineEntry: entry,
                DiagnosticCode: "Connector.MultipleTenantDefaults"
            );
        }

        // Tier 2: Unique PurposeBinding
        if (eligibleTenant.Count == 1)
        {
            return await CompleteResolvedAsync(
                    request,
                    providerKey,
                    eligibleTenant[0],
                    ConnectionResolutionTier.PurposeBinding,
                    "Connector.ResolvedByPurposeBinding",
                    ct
                )
                .ConfigureAwait(false);
        }

        // Tier 3: Multiple eligible bindings -> check permitted unique TenantDefault (never FirstOrDefault)
        if (eligibleTenant.Count > 1)
        {
            if (request.AllowTenantDefaultFallback && eligibleDefaults.Count == 1)
            {
                return await CompleteResolvedAsync(
                        request,
                        providerKey,
                        eligibleDefaults[0],
                        ConnectionResolutionTier.TenantDefault,
                        "Connector.ResolvedByTenantDefault",
                        ct
                    )
                    .ConfigureAwait(false);
            }

            var reason =
                !request.AllowTenantDefaultFallback && eligibleDefaults.Count == 1
                    ? ConnectionQuarantineReason.UnauthorizedFallbackAttempt
                    : ConnectionQuarantineReason.AmbiguousMultipleAccounts;
            var code =
                reason == ConnectionQuarantineReason.UnauthorizedFallbackAttempt
                    ? "Connector.TenantDefaultFallbackDisallowed"
                    : "Connector.AmbiguousMultipleAccounts";

            var entry = await QuarantineAsync(
                    request.TenantId,
                    providerKey,
                    null,
                    request.OperationPinKey,
                    reason,
                    code,
                    ct
                )
                .ConfigureAwait(false);

            return new ConnectionResolutionResult(
                ConnectionBindingResolutionStatus.AmbiguousSelection,
                QuarantineEntry: entry,
                DiagnosticCode: code
            );
        }

        // eligibleTenant.Count == 0
        // If tenant already owns bindings for this provider that are broken/revoked/purpose-denied,
        // NEVER silently fall back to platform-managed accounts.
        if (tenantCandidates.Count > 0)
        {
            return await DiagnoseTenantBindingFailureAsync(
                    request,
                    providerKey,
                    purpose,
                    tenantCandidates,
                    ct
                )
                .ConfigureAwait(false);
        }

        // Tier 4: Explicitly allowed PlatformManaged fallback (only when tenant has zero own bindings)
        if (!request.AllowPlatformManagedFallback)
        {
            return new ConnectionResolutionResult(
                ConnectionBindingResolutionStatus.NotFound,
                DiagnosticCode: "Connector.TenantBindingNotFound"
            );
        }

        var rawPlatform = await _catalog
            .GetPlatformManagedBindingsAsync(providerKey, ct)
            .ConfigureAwait(false);

        var eligiblePlatform = rawPlatform
            .Where(c =>
                c.IsPlatformManaged
                && string.Equals(c.ProviderKey, providerKey, StringComparison.OrdinalIgnoreCase)
                && IsEligibleForUse(c, purpose)
            )
            .ToList();

        if (eligiblePlatform.Count == 0)
        {
            return new ConnectionResolutionResult(
                ConnectionBindingResolutionStatus.NotFound,
                DiagnosticCode: "Connector.PlatformManagedBindingNotFound"
            );
        }

        var platformDefaults = eligiblePlatform.Where(c => c.IsDefault).ToList();
        if (platformDefaults.Count > 1)
        {
            var entry = await QuarantineAsync(
                    request.TenantId,
                    providerKey,
                    null,
                    request.OperationPinKey,
                    ConnectionQuarantineReason.MultipleTenantDefaults,
                    "Connector.MultiplePlatformDefaults",
                    ct
                )
                .ConfigureAwait(false);

            return new ConnectionResolutionResult(
                ConnectionBindingResolutionStatus.AmbiguousSelection,
                QuarantineEntry: entry,
                DiagnosticCode: "Connector.MultiplePlatformDefaults"
            );
        }

        if (eligiblePlatform.Count == 1)
        {
            return await CompleteResolvedAsync(
                    request,
                    providerKey,
                    eligiblePlatform[0],
                    ConnectionResolutionTier.PlatformManaged,
                    "Connector.ResolvedByPlatformManaged",
                    ct
                )
                .ConfigureAwait(false);
        }

        if (platformDefaults.Count == 1)
        {
            return await CompleteResolvedAsync(
                    request,
                    providerKey,
                    platformDefaults[0],
                    ConnectionResolutionTier.PlatformManaged,
                    "Connector.ResolvedByPlatformManagedDefault",
                    ct
                )
                .ConfigureAwait(false);
        }

        var ambiguousPlatformEntry = await QuarantineAsync(
                request.TenantId,
                providerKey,
                null,
                request.OperationPinKey,
                ConnectionQuarantineReason.AmbiguousMultipleAccounts,
                "Connector.AmbiguousPlatformAccounts",
                ct
            )
            .ConfigureAwait(false);

        return new ConnectionResolutionResult(
            ConnectionBindingResolutionStatus.AmbiguousSelection,
            QuarantineEntry: ambiguousPlatformEntry,
            DiagnosticCode: "Connector.AmbiguousPlatformAccounts"
        );
    }

    private async Task<ConnectionResolutionResult> ResolveExplicitSelectionAsync(
        ConnectionResolutionRequest request,
        string providerKey,
        string purpose,
        IReadOnlyList<ConnectionBindingCandidate> tenantCandidates,
        CancellationToken ct
    )
    {
        IReadOnlyList<ConnectionBindingCandidate> searchPool = tenantCandidates;
        IReadOnlyList<ConnectionBindingCandidate>? platformPool = null;

        async Task<IReadOnlyList<ConnectionBindingCandidate>> GetPlatformPoolAsync()
        {
            if (platformPool is not null)
                return platformPool;

            var raw = await _catalog
                .GetPlatformManagedBindingsAsync(providerKey, ct)
                .ConfigureAwait(false);
            platformPool = raw.Where(c =>
                    c.IsPlatformManaged
                    && string.Equals(c.ProviderKey, providerKey, StringComparison.OrdinalIgnoreCase)
                )
                .ToList();
            return platformPool;
        }

        ConnectionBindingCandidate? selected = null;
        if (request.ExplicitConnectionId is Guid explicitConnId)
        {
            if (explicitConnId == Guid.Empty)
            {
                return new ConnectionResolutionResult(
                    ConnectionBindingResolutionStatus.NotFound,
                    DiagnosticCode: "Connector.ExplicitConnectionInvalid"
                );
            }

            selected = searchPool.FirstOrDefault(c => c.ConnectionId == explicitConnId);
            if (selected is null && request.AllowPlatformManagedFallback)
            {
                var p = await GetPlatformPoolAsync().ConfigureAwait(false);
                selected = p.FirstOrDefault(c => c.ConnectionId == explicitConnId);
            }

            if (selected is null)
            {
                return new ConnectionResolutionResult(
                    ConnectionBindingResolutionStatus.NotFound,
                    DiagnosticCode: "Connector.ExplicitConnectionNotFound"
                );
            }

            if (
                !string.IsNullOrWhiteSpace(request.ExplicitExternalAccountId)
                && !string.Equals(
                    selected.ExternalAccountId,
                    request.ExplicitExternalAccountId.Trim(),
                    StringComparison.OrdinalIgnoreCase
                )
            )
            {
                var entry = await QuarantineAsync(
                        request.TenantId,
                        providerKey,
                        selected.ConnectionId,
                        request.OperationPinKey,
                        ConnectionQuarantineReason.UnauthorizedFallbackAttempt,
                        "Connector.ExplicitAccountMismatch",
                        ct
                    )
                    .ConfigureAwait(false);

                return new ConnectionResolutionResult(
                    ConnectionBindingResolutionStatus.AccountMismatch,
                    QuarantineEntry: entry,
                    DiagnosticCode: "Connector.ExplicitAccountMismatch"
                );
            }
        }
        else if (!string.IsNullOrWhiteSpace(request.ExplicitExternalAccountId))
        {
            var requestedAccount = request.ExplicitExternalAccountId.Trim();
            var matches = searchPool
                .Where(c =>
                    string.Equals(c.ExternalAccountId, requestedAccount, StringComparison.OrdinalIgnoreCase)
                )
                .ToList();

            if (matches.Count == 0 && request.AllowPlatformManagedFallback)
            {
                var p = await GetPlatformPoolAsync().ConfigureAwait(false);
                matches = p.Where(c =>
                        string.Equals(
                            c.ExternalAccountId,
                            requestedAccount,
                            StringComparison.OrdinalIgnoreCase
                        )
                    )
                    .ToList();
            }

            if (matches.Count == 0)
            {
                return new ConnectionResolutionResult(
                    ConnectionBindingResolutionStatus.NotFound,
                    DiagnosticCode: "Connector.ExplicitAccountNotFound"
                );
            }

            if (matches.Count > 1)
            {
                var entry = await QuarantineAsync(
                        request.TenantId,
                        providerKey,
                        null,
                        request.OperationPinKey,
                        ConnectionQuarantineReason.AmbiguousMultipleAccounts,
                        "Connector.ExplicitAccountAmbiguous",
                        ct
                    )
                    .ConfigureAwait(false);

                return new ConnectionResolutionResult(
                    ConnectionBindingResolutionStatus.AmbiguousSelection,
                    QuarantineEntry: entry,
                    DiagnosticCode: "Connector.ExplicitAccountAmbiguous"
                );
            }

            selected = matches[0];
        }

        if (selected is null)
        {
            return new ConnectionResolutionResult(
                ConnectionBindingResolutionStatus.NotFound,
                DiagnosticCode: "Connector.ExplicitSelectionNotFound"
            );
        }

        if (!selected.IsActive || !selected.AllowsUse)
        {
            return new ConnectionResolutionResult(
                ConnectionBindingResolutionStatus.Revoked,
                DiagnosticCode: "Connector.ExplicitConnectionRevoked"
            );
        }

        if (!selected.IsVerified)
        {
            return new ConnectionResolutionResult(
                ConnectionBindingResolutionStatus.Unavailable,
                DiagnosticCode: "Connector.ExplicitConnectionUnverified"
            );
        }

        if (!IsPurposeAllowed(selected, purpose))
        {
            return new ConnectionResolutionResult(
                ConnectionBindingResolutionStatus.PurposeDenied,
                DiagnosticCode: "Connector.ExplicitPurposeDenied"
            );
        }

        return await CompleteResolvedAsync(
                request,
                providerKey,
                selected,
                ConnectionResolutionTier.ExplicitSelection,
                "Connector.ResolvedByExplicitSelection",
                ct
            )
            .ConfigureAwait(false);
    }

    private async Task<ConnectionResolutionResult> DiagnoseTenantBindingFailureAsync(
        ConnectionResolutionRequest request,
        string providerKey,
        string purpose,
        IReadOnlyList<ConnectionBindingCandidate> tenantCandidates,
        CancellationToken ct
    )
    {
        var anyActiveUsable = tenantCandidates.Any(c => c.IsActive && c.AllowsUse);
        var anyVerified = tenantCandidates.Any(c => c.IsActive && c.AllowsUse && c.IsVerified);
        var anyPurposeAllowed = tenantCandidates.Any(c => IsPurposeAllowed(c, purpose));

        var (status, code) =
            anyVerified && !anyPurposeAllowed
                ? (ConnectionBindingResolutionStatus.PurposeDenied, "Connector.TenantPurposeDenied")
                : anyActiveUsable && !anyVerified
                    ? (ConnectionBindingResolutionStatus.Unavailable, "Connector.TenantBindingUnverified")
                    : (ConnectionBindingResolutionStatus.Revoked, "Connector.TenantBindingsRevokedOrInactive");

        ConnectionQuarantineEntry? entry = null;
        if (request.AllowPlatformManagedFallback)
        {
            entry = await QuarantineAsync(
                    request.TenantId,
                    providerKey,
                    null,
                    request.OperationPinKey,
                    ConnectionQuarantineReason.UnauthorizedFallbackAttempt,
                    "Connector.BlockedFallbackFromBrokenTenantBinding",
                    ct
                )
                .ConfigureAwait(false);
        }

        return new ConnectionResolutionResult(status, QuarantineEntry: entry, DiagnosticCode: code);
    }

    private async Task<ConnectionResolutionResult> CompleteResolvedAsync(
        ConnectionResolutionRequest request,
        string providerKey,
        ConnectionBindingCandidate candidate,
        ConnectionResolutionTier tier,
        string diagnosticCode,
        CancellationToken ct
    )
    {
        OperationConnectionPin? pin = null;
        if (!string.IsNullOrWhiteSpace(request.OperationPinKey))
        {
            var pinKey = request.OperationPinKey.Trim();
            var proposedPin = new OperationConnectionPin(
                pinKey,
                request.TenantId,
                providerKey,
                candidate.ConnectionId,
                candidate.ExternalAccountId,
                pinKey,
                _timeProvider.GetUtcNow()
            );

            pin = await _pinStore.PinIfAbsentAsync(proposedPin, ct).ConfigureAwait(false);
            if (
                pin.ConnectionId != candidate.ConnectionId
                || !string.Equals(
                    pin.ExternalAccountId,
                    candidate.ExternalAccountId,
                    StringComparison.OrdinalIgnoreCase
                )
            )
            {
                var entry = await QuarantineAsync(
                        request.TenantId,
                        providerKey,
                        candidate.ConnectionId,
                        pinKey,
                        ConnectionQuarantineReason.UnauthorizedFallbackAttempt,
                        "Connector.OperationPinAlreadyBound",
                        ct
                    )
                    .ConfigureAwait(false);

                return new ConnectionResolutionResult(
                    ConnectionBindingResolutionStatus.AccountMismatch,
                    OperationPin: pin,
                    QuarantineEntry: entry,
                    DiagnosticCode: "Connector.OperationPinAlreadyBound"
                );
            }
        }

        LogResolvedConnection(_logger, request.TenantId, providerKey, candidate.ConnectionId, tier);
        return new ConnectionResolutionResult(
            ConnectionBindingResolutionStatus.Resolved,
            Tier: tier,
            Binding: candidate.ToDescriptor(),
            OperationPin: pin,
            DiagnosticCode: diagnosticCode
        );
    }

    private async Task<ConnectionQuarantineEntry> QuarantineAsync(
        Guid tenantId,
        string providerKey,
        Guid? connectionId,
        string? operationPinKey,
        ConnectionQuarantineReason reason,
        string diagnosticCode,
        CancellationToken ct
    )
    {
        var entry = new ConnectionQuarantineEntry(
            Guid.NewGuid(),
            tenantId,
            providerKey,
            connectionId,
            operationPinKey,
            reason,
            diagnosticCode,
            _timeProvider.GetUtcNow()
        );

        await _quarantineStore.RecordAsync(entry, ct).ConfigureAwait(false);
        LogQuarantinedResolution(_logger, tenantId, providerKey, connectionId, reason, diagnosticCode);
        return entry;
    }

    private static bool IsEligibleForUse(ConnectionBindingCandidate candidate, string purpose) =>
        candidate.IsActive
        && candidate.IsVerified
        && candidate.AllowsUse
        && IsPurposeAllowed(candidate, purpose);

    private static bool IsPurposeAllowed(ConnectionBindingCandidate candidate, string purpose) =>
        candidate.AllowedPurposes.Any(p =>
            string.Equals(p, purpose, StringComparison.OrdinalIgnoreCase)
        );

    [LoggerMessage(
        EventId = 6101,
        Level = LogLevel.Debug,
        Message = "Resolved connection {ConnectionId} for tenant {TenantId}, provider {ProviderKey} via tier {Tier}."
    )]
    private static partial void LogResolvedConnection(
        ILogger logger,
        Guid tenantId,
        string providerKey,
        Guid connectionId,
        ConnectionResolutionTier tier
    );

    [LoggerMessage(
        EventId = 6102,
        Level = LogLevel.Warning,
        Message = "Quarantined connection resolution for tenant {TenantId}, provider {ProviderKey}, connection {ConnectionId}: {Reason} ({DiagnosticCode})."
    )]
    private static partial void LogQuarantinedResolution(
        ILogger logger,
        Guid tenantId,
        string providerKey,
        Guid? connectionId,
        ConnectionQuarantineReason reason,
        string diagnosticCode
    );
}
