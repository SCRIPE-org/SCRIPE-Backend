using System.Data.Common;
using System.Reflection;
using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using Core.Application.Localization;
using Core.Application.RowLevelSecurity;
using Core.Domain.Entities;
using Core.Domain.Exceptions;
using Core.Domain.RowLevelSecurity;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Core.Application.Behaviors;

/// <summary>
/// Unified AstraFlow Mediator pipeline behavior that enforces platform-wide CQRS idempotency:
/// <list type="number">
/// <item>
/// <description>
/// <b>Ambient Key Hydration (Pre-Validation):</b> Automatically populates <c>IdempotencyKey</c>
/// on commands from the request-scoped <see cref="IIdempotencyContext"/> when the command
/// property was not explicitly set by the caller.
/// </description>
/// </item>
/// <item>
/// <description>
/// <b>Universal Command Idempotency (CRM-Grade Deduplication):</b> For commands that do not
/// maintain a dedicated module-specific database receipt table, enforces SHA-256 key hashing,
/// canonical SHA-256 payload fingerprinting, constant-time payload comparison (<c>409 Conflict</c>
/// on payload mismatch), in-flight distributed locking (<c>409 Conflict</c> on concurrent duplicate),
/// and 24-hour cached response replay when an <c>Idempotency-Key</c> is supplied.
/// </description>
/// </item>
/// <item>
/// <description>
/// <b>Replay Signaling Normalization (Post-Handler):</b> Inspects <see cref="Result"/> and response
/// DTOs for replay markers (<see cref="Result.IsIdempotentReplay"/>, <see cref="IIdempotentReplayResult"/>,
/// <c>IsReplay</c>, <c>WasIdempotentReplay</c>) and synchronizes <see cref="IIdempotencyContext.MarkReplay"/>
/// so the HTTP layer always emits <c>Idempotency-Replayed: true</c> in one place.
/// </description>
/// </item>
/// </list>
/// </summary>
public sealed class IdempotencyBehavior<TRequest, TResponse>
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<IdempotencyBehavior<TRequest, TResponse>> _logger;

    public IdempotencyBehavior(
        IServiceProvider serviceProvider,
        ILogger<IdempotencyBehavior<TRequest, TResponse>> logger
    )
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken
    )
    {
        if (
            !RequestMetadata.IsCommand
            || !ResponseMetadata.IsResultType
            || RequestMetadata.IsIdempotencyExempt
        )
        {
            return await next();
        }

        var idempotencyContext = _serviceProvider.GetService<IIdempotencyContext>()
            ?? IdempotencyContext.Current;

        // 1. Hydrate IdempotencyKey between request and ambient IIdempotencyContext before ValidationBehavior
        var effectiveKey = SynchronizeAndResolveKey(request, idempotencyContext);

        // 2. Determine whether this command delegates receipt persistence to a module-owned DB store
        var usesModuleReceiptStore = ResolveUsesModuleReceiptStore(request);

        // Check explicit key enforcement policy: if the command requires an idempotency key and none was supplied
        if (
            request is IIdempotentCommand { RequiresIdempotencyKey: true }
            && string.IsNullOrWhiteSpace(effectiveKey)
        )
        {
            return CreateFailureResponse(
                Error.Validation(
                    ErrorCodes.Required,
                    "An Idempotency-Key header or property is required for this operation."
                )
            );
        }

        // 3. If no Idempotency-Key was provided, execute pipeline and synchronize replay state
        if (string.IsNullOrWhiteSpace(effectiveKey))
        {
            var passthroughResponse = await next();
            SynchronizeReplayState(passthroughResponse, idempotencyContext);
            return passthroughResponse;
        }

        // 4. Validate the client-supplied idempotency key format/length (max 255 chars, non-empty)
        var normalizedKey = effectiveKey.Trim();
        if (normalizedKey.Length > IdempotencyConstants.MaxKeyLength)
        {
            return CreateFailureResponse(
                Error.Validation(
                    ErrorCodes.MaxLength,
                    $"Idempotency-Key must not exceed {IdempotencyConstants.MaxKeyLength} characters."
                )
            );
        }

        // 5. Check if a module DbContext is registered for durable receipt persistence
        var moduleResolver = _serviceProvider.GetService<IModuleDbContextResolver>();
        var moduleContext = moduleResolver?.ResolveContextForCommand(request);

        if (
            moduleContext is not null
            && request is not IIdempotentCommand { UsesModuleReceiptStore: true }
        )
        {
            return await ExecuteDurableModuleReceiptAsync(
                moduleContext,
                request,
                next,
                normalizedKey,
                idempotencyContext,
                cancellationToken
            );
        }

        // 6. If the command uses a legacy module-owned receipt store, execute handler directly
        if (usesModuleReceiptStore)
        {
            var moduleResponse = await next();
            SynchronizeReplayState(moduleResponse, idempotencyContext);
            return moduleResponse;
        }

        var cacheService = _serviceProvider.GetService<ICacheService>();
        if (cacheService is null)
        {
            var passthroughResponse = await next();
            SynchronizeReplayState(passthroughResponse, idempotencyContext);
            return passthroughResponse;
        }

        var currentUser = _serviceProvider.GetService<ICurrentUser>();
        var tenantScope = (currentUser?.EffectiveTenantId ?? currentUser?.TenantId)?.ToString("N")
            ?? "global";
        var actorScope = currentUser?.Id?.ToString("N") ?? "anonymous";
        var operationScope = RequestMetadata.OperationName;
        var keyHash = IdempotencyReceiptHelper.ComputeKeyHash(normalizedKey);
        var payloadHash = request is ICustomIdempotencyFingerprint customFingerprint
            ? customFingerprint.ComputePayloadHash()
            : IdempotencyReceiptHelper.ComputePayloadHash(request);

        var receiptCacheKey =
            $"idempotency:receipt:{tenantScope}:{actorScope}:{operationScope}:{keyHash}";
        var inFlightLockKey =
            $"idempotency:lock:{tenantScope}:{actorScope}:{operationScope}:{keyHash}";

        // 5. Fast-path check for an existing committed receipt (L1 Cache)
        var existingReceipt = await cacheService.GetAsync<PipelineIdempotencyReceipt>(
            receiptCacheKey,
            cancellationToken
        );

        // 5b. Fallback to durable L2 store on L1 cache miss (survives cache eviction/restart)
        var rlsElevation = _serviceProvider.GetService<IRlsElevationScope>();
        var isAnonymous = currentUser?.IsAuthenticated != true;
        if (existingReceipt is null)
        {
            var durableStore = _serviceProvider.GetService<IDurableIdempotencyReceiptStore>();
            if (durableStore is not null)
            {
                using (
                    BeginAnonymousReceiptScope(
                        rlsElevation,
                        isAnonymous,
                        "IdempotencyBehavior.DurableGetReceipt"
                    )
                )
                {
                    existingReceipt = await durableStore.GetReceiptAsync(
                        tenantScope,
                        operationScope,
                        keyHash,
                        cancellationToken
                    );
                }

                if (
                    existingReceipt is not null
                    && !string.IsNullOrEmpty(existingReceipt.ActorScope)
                    && !string.Equals(
                        existingReceipt.ActorScope,
                        actorScope,
                        StringComparison.Ordinal
                    )
                )
                {
                    existingReceipt = null;
                }

                if (existingReceipt is not null)
                {
                    // Backfill L1 cache for subsequent fast replay
                    await cacheService.SetAsync(
                        receiptCacheKey,
                        existingReceipt,
                        IdempotencyConstants.DefaultTtl,
                        cancellationToken
                    );
                }
            }
        }

        if (existingReceipt is not null)
        {
            return ResolveReplayOrMismatch(existingReceipt, payloadHash, idempotencyContext);
        }

        // 6. Acquire in-flight lock to guard against concurrent duplicate executions
        var distributedLock = _serviceProvider.GetService<IDistributedLock>();
        IAsyncDisposable? lockHandle = null;
        var cacheLockAcquired = false;

        if (distributedLock is not null)
        {
            lockHandle = await distributedLock.TryAcquireAsync(
                inFlightLockKey,
                IdempotencyConstants.DefaultInFlightLockExpiry,
                cancellationToken
            );

            if (lockHandle is null)
            {
                var racedReceipt = await cacheService.GetAsync<PipelineIdempotencyReceipt>(
                    receiptCacheKey,
                    cancellationToken
                );
                if (racedReceipt is not null)
                {
                    return ResolveReplayOrMismatch(racedReceipt, payloadHash, idempotencyContext);
                }

                return CreateFailureResponse(IdempotencyReceiptHelper.InProgressConflictError);
            }
        }
        else
        {
            cacheLockAcquired = await cacheService.TryAddAsync(
                inFlightLockKey,
                "in-flight",
                IdempotencyConstants.DefaultInFlightLockExpiry,
                cancellationToken
            );

            if (!cacheLockAcquired)
            {
                var racedReceipt = await cacheService.GetAsync<PipelineIdempotencyReceipt>(
                    receiptCacheKey,
                    cancellationToken
                );
                if (racedReceipt is not null)
                {
                    return ResolveReplayOrMismatch(racedReceipt, payloadHash, idempotencyContext);
                }

                return CreateFailureResponse(IdempotencyReceiptHelper.InProgressConflictError);
            }
        }

        try
        {
            await using (lockHandle)
            {
                // Double-check receipt cache after acquiring the in-flight lock
                existingReceipt = await cacheService.GetAsync<PipelineIdempotencyReceipt>(
                    receiptCacheKey,
                    cancellationToken
                );
                if (existingReceipt is not null)
                {
                    return ResolveReplayOrMismatch(
                        existingReceipt,
                        payloadHash,
                        idempotencyContext
                    );
                }

                var response = await next();
                SynchronizeReplayState(response, idempotencyContext);

                var isCacheable =
                    request is not IIdempotentCommand { IsResponseCacheable: false }
                    && request is not IContainsSecretsInResponse;
                if (
                    response is Result { IsSuccess: true } successResult
                    && !successResult.IsReplay()
                )
                {
                    var snapshotJson = isCacheable ? SerializeResponseValue(response) : null;
                    var receipt = new PipelineIdempotencyReceipt
                    {
                        KeyHash = keyHash,
                        PayloadHash = payloadHash,
                        OperationName = operationScope,
                        ActorScope = actorScope,
                        SnapshotJson = snapshotJson,
                        IsNonReplayableSecret = !isCacheable,
                        CreatedAtUtc = DateTime.UtcNow,
                    };

                    await cacheService.SetAsync(
                        receiptCacheKey,
                        receipt,
                        IdempotencyConstants.DefaultTtl,
                        cancellationToken
                    );

                    var durableStore =
                        _serviceProvider.GetService<IDurableIdempotencyReceiptStore>();
                    if (durableStore is not null)
                    {
                        try
                        {
                            using var saveRlsScope = BeginAnonymousReceiptScope(
                                rlsElevation,
                                isAnonymous,
                                "IdempotencyBehavior.DurableSaveReceipt"
                            );
                            await durableStore.SaveReceiptAsync(
                                tenantScope,
                                receipt,
                                cancellationToken
                            );
                        }
                        catch (Exception ex)
                        {
                            if (IsRlsOrPermissionViolation(ex))
                            {
                                throw;
                            }

                            // Unique constraint violation or concurrency collision on durable store
                            // Fallback race recovery: receipt is safely in L1 cache, log diagnostic warning (matching CRM SaveWithRaceRecovery pattern)
                            _logger.LogWarning(
                                ex,
                                "Durable idempotency receipt race recovery for operation {Operation}",
                                operationScope
                            );
                        }
                    }

                    _logger.LogDebug(
                        "Stored pipeline idempotency receipt for {Operation} (NonReplayableSecret: {IsSecret}, Tenant: {TenantScope})",
                        operationScope,
                        !isCacheable,
                        tenantScope
                    );
                }

                return response;
            }
        }
        finally
        {
            if (cacheLockAcquired)
            {
                await cacheService.RemoveAsync(inFlightLockKey, CancellationToken.None);
            }
        }
    }

    // ══════════════════════════════════════════════════════════════
    // Generic Durable Module Receipt Store (3-Transaction Protocol)
    // ══════════════════════════════════════════════════════════════

    private async Task<TResponse> ExecuteDurableModuleReceiptAsync(
        DbContext moduleContext,
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        string normalizedKey,
        IIdempotencyContext? idempotencyContext,
        CancellationToken cancellationToken
    )
    {
        var currentUser = _serviceProvider.GetService<ICurrentUser>();
        var encryptionService = _serviceProvider.GetService<IIdEncryptionService>();
        var cacheService = _serviceProvider.GetService<ICacheService>();
        var rlsElevation = _serviceProvider.GetService<IRlsElevationScope>();
        var isAnonymous = currentUser?.IsAuthenticated != true;

        var tenantId = currentUser?.EffectiveTenantId ?? currentUser?.TenantId ?? Guid.Empty;
        var (actorKey, hasStableSubject) = ResolveActorScope(
            request,
            currentUser,
            idempotencyContext,
            _serviceProvider
        );
        var operation = RequestMetadata.OperationName;
        var keyHash = IdempotencyReceiptHelper.ComputeKeyHash(normalizedKey);
        var payloadHash = request is ICustomIdempotencyFingerprint customFingerprint
            ? customFingerprint.ComputePayloadHash()
            : IdempotencyReceiptHelper.ComputePayloadHash(request);

        var receiptSet = moduleContext.Set<ModuleIdempotencyReceipt>();

        // 1. Fast-path check via L1 Cache
        var receiptCacheKey = $"idempotency:receipt:{tenantId:N}:{actorKey}:{operation}:{keyHash}";
        if (cacheService is not null)
        {
            var cached = await cacheService.GetAsync<PipelineIdempotencyReceipt>(
                receiptCacheKey,
                cancellationToken
            );
            if (cached is not null)
            {
                return ResolveReplayOrMismatch(cached, payloadHash, idempotencyContext);
            }
        }

        // 2. Transaction 1: Claim-First Insert (Autonomous short Claim TX)
        ModuleIdempotencyReceipt? existing;
        using (
            BeginAnonymousReceiptScope(rlsElevation, isAnonymous, "IdempotencyBehavior.ClaimLookup")
        )
        {
            existing = await receiptSet
                .IgnoreQueryFilters()
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    r =>
                        r.TenantId == tenantId
                        && r.ActorKey == actorKey
                        && r.Operation == operation
                        && r.KeyHash == keyHash,
                    cancellationToken
                );
        }

        if (existing is not null)
        {
            if (existing.Status == IdempotencyReceiptStatus.InProgress)
            {
                if (
                    existing.LeaseExpiresAtUtc.HasValue
                    && existing.LeaseExpiresAtUtc.Value > DateTime.UtcNow
                )
                {
                    return CreateFailureResponse(IdempotencyReceiptHelper.InProgressConflictError);
                }

                // Stale lease: takeover expired claim
                ModuleIdempotencyReceipt? staleClaim;
                using (
                    BeginAnonymousReceiptScope(
                        rlsElevation,
                        isAnonymous,
                        "IdempotencyBehavior.StaleLeaseTakeover"
                    )
                )
                {
                    staleClaim = await receiptSet.FindAsync([existing.Id], cancellationToken);
                    if (
                        staleClaim is not null
                        && staleClaim.Status == IdempotencyReceiptStatus.InProgress
                    )
                    {
                        staleClaim.LeaseExpiresAtUtc = DateTime.UtcNow.AddMinutes(2);
                        staleClaim.PayloadHash = payloadHash;
                        await moduleContext.SaveChangesAsync(cancellationToken);
                    }
                    else
                    {
                        staleClaim = null;
                    }
                }

                if (staleClaim is not null)
                {
                    return await ExecuteBusinessTransactionAsync(
                        moduleContext,
                        receiptSet,
                        staleClaim,
                        request,
                        next,
                        hasStableSubject,
                        encryptionService,
                        cacheService,
                        idempotencyContext,
                        rlsElevation,
                        isAnonymous,
                        cancellationToken
                    );
                }
            }

            return HandleExistingReceipt(
                existing,
                payloadHash,
                hasStableSubject,
                encryptionService,
                idempotencyContext
            );
        }

        var claim = new ModuleIdempotencyReceipt
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            ActorKey = actorKey,
            Operation = operation,
            KeyHash = keyHash,
            PayloadHash = payloadHash,
            Status = IdempotencyReceiptStatus.InProgress,
            CreatedAtUtc = DateTime.UtcNow,
            LeaseExpiresAtUtc = DateTime.UtcNow.AddMinutes(2),
            ExpiresAtUtc = DateTime.UtcNow.AddDays(30),
        };

        receiptSet.Add(claim);
        try
        {
            using var claimScope = BeginAnonymousReceiptScope(
                rlsElevation,
                isAnonymous,
                "IdempotencyBehavior.ClaimInsert"
            );
            await moduleContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex)
        {
            if (IsRlsOrPermissionViolation(ex))
            {
                moduleContext.Entry(claim).State = EntityState.Detached;
                throw;
            }

            moduleContext.Entry(claim).State = EntityState.Detached;

            ModuleIdempotencyReceipt? raced;
            using (
                BeginAnonymousReceiptScope(
                    rlsElevation,
                    isAnonymous,
                    "IdempotencyBehavior.ClaimRaceLookup"
                )
            )
            {
                raced = await receiptSet
                    .IgnoreQueryFilters()
                    .AsNoTracking()
                    .FirstOrDefaultAsync(
                        r =>
                            r.TenantId == tenantId
                            && r.ActorKey == actorKey
                            && r.Operation == operation
                            && r.KeyHash == keyHash,
                        cancellationToken
                    );
            }

            if (raced is not null)
            {
                return HandleExistingReceipt(
                    raced,
                    payloadHash,
                    hasStableSubject,
                    encryptionService,
                    idempotencyContext
                );
            }

            return CreateFailureResponse(IdempotencyReceiptHelper.InProgressConflictError);
        }

        return await ExecuteBusinessTransactionAsync(
            moduleContext,
            receiptSet,
            claim,
            request,
            next,
            hasStableSubject,
            encryptionService,
            cacheService,
            idempotencyContext,
            rlsElevation,
            isAnonymous,
            cancellationToken
        );
    }

    private async Task<TResponse> ExecuteBusinessTransactionAsync(
        DbContext moduleContext,
        DbSet<ModuleIdempotencyReceipt> receiptSet,
        ModuleIdempotencyReceipt claim,
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        bool hasStableSubject,
        IIdEncryptionService? encryptionService,
        ICacheService? cacheService,
        IIdempotencyContext? idempotencyContext,
        IRlsElevationScope? rlsElevation,
        bool isAnonymous,
        CancellationToken cancellationToken
    )
    {
        if (request is IIdempotentCommand { BypassBusinessTransaction: true })
        {
            try
            {
                var response = await next();
                SynchronizeReplayState(response, idempotencyContext);

                if (
                    response is Result { IsSuccess: true } successResult
                    && !successResult.IsReplay()
                )
                {
                    await CommitCompletionAsync(
                        moduleContext,
                        receiptSet,
                        claim,
                        request,
                        response,
                        hasStableSubject,
                        encryptionService,
                        cacheService,
                        rlsElevation,
                        isAnonymous,
                        cancellationToken
                    );
                }
                else if (response is Result { IsSuccess: false })
                {
                    await ReleaseClaimAsync(
                        moduleContext,
                        claim.Id,
                        rlsElevation,
                        isAnonymous,
                        cancellationToken
                    );
                }

                return response;
            }
            catch (Exception)
            {
                await ReleaseClaimAsync(
                    moduleContext,
                    claim.Id,
                    rlsElevation,
                    isAnonymous,
                    CancellationToken.None
                );
                throw;
            }
        }

        var isRelational =
            moduleContext.Database.ProviderName?.Contains(
                "InMemory",
                StringComparison.OrdinalIgnoreCase
            ) != true;
        if (isRelational)
        {
            var strategy = moduleContext.Database.CreateExecutionStrategy();
            return await strategy.ExecuteAsync(async () =>
            {
                var ownsTransaction = moduleContext.Database.CurrentTransaction is null;
                var transaction = ownsTransaction
                    ? await moduleContext.Database.BeginTransactionAsync(cancellationToken)
                    : moduleContext.Database.CurrentTransaction!;
                var transactionId = transaction.TransactionId;
                var transactionEnded = false;
                var transactionCommitted = false;

                try
                {
                    var response = await next();
                    SynchronizeReplayState(response, idempotencyContext);

                    if (
                        response is Result { IsSuccess: true } successResult
                        && !successResult.IsReplay()
                    )
                    {
                        await CommitCompletionAsync(
                            moduleContext,
                            receiptSet,
                            claim,
                            request,
                            response,
                            hasStableSubject,
                            encryptionService,
                            cacheService,
                            rlsElevation,
                            isAnonymous,
                            cancellationToken
                        );

                        if (ownsTransaction)
                        {
                            await transaction.CommitAsync(cancellationToken);
                            transactionCommitted = true;
                            try
                            {
                                await transaction.DisposeAsync();
                            }
                            finally
                            {
                                transactionEnded = true;
                            }

                            await TransactionCompletionRegistry.CompleteCommittedAsync(
                                moduleContext,
                                cancellationToken,
                                _logger,
                                transactionId
                            );
                        }
                    }
                    else
                    {
                        if (ownsTransaction)
                        {
                            await transaction.RollbackAsync(CancellationToken.None);
                            try
                            {
                                await transaction.DisposeAsync();
                            }
                            finally
                            {
                                transactionEnded = true;
                                await TransactionCompletionRegistry.CompleteRolledBackAsync(
                                    moduleContext,
                                    _logger,
                                    transactionId
                                );
                            }
                        }

                        if (response is Result { IsSuccess: false })
                        {
                            await ReleaseClaimAsync(
                                moduleContext,
                                claim.Id,
                                rlsElevation,
                                isAnonymous,
                                CancellationToken.None
                            );
                        }
                    }

                    return response;
                }
                catch (Exception)
                {
                    if (ownsTransaction && !transactionEnded && !transactionCommitted)
                    {
                        try
                        {
                            await transaction.RollbackAsync(CancellationToken.None);
                        }
                        catch (Exception rollbackEx)
                        {
                            _logger.LogError(
                                rollbackEx,
                                "Transaction rollback failed while cleaning up idempotent execution."
                            );
                        }
                        finally
                        {
                            try
                            {
                                await transaction.DisposeAsync();
                            }
                            catch (Exception disposeEx)
                            {
                                _logger.LogError(
                                    disposeEx,
                                    "Transaction disposal failed while cleaning up idempotent execution."
                                );
                            }
                            finally
                            {
                                transactionEnded = true;
                                await TransactionCompletionRegistry.CompleteRolledBackAsync(
                                    moduleContext,
                                    _logger,
                                    transactionId
                                );
                            }
                        }
                    }

                    await ReleaseClaimAsync(
                        moduleContext,
                        claim.Id,
                        rlsElevation,
                        isAnonymous,
                        CancellationToken.None
                    );
                    throw;
                }
                finally
                {
                    if (ownsTransaction && !transactionEnded)
                    {
                        await transaction.DisposeAsync();
                    }
                }
            });
        }
        else
        {
            try
            {
                var response = await next();
                SynchronizeReplayState(response, idempotencyContext);

                if (
                    response is Result { IsSuccess: true } successResult
                    && !successResult.IsReplay()
                )
                {
                    await CommitCompletionAsync(
                        moduleContext,
                        receiptSet,
                        claim,
                        request,
                        response,
                        hasStableSubject,
                        encryptionService,
                        cacheService,
                        rlsElevation,
                        isAnonymous,
                        cancellationToken
                    );
                }
                else
                {
                    if (response is Result { IsSuccess: false })
                    {
                        await ReleaseClaimAsync(
                            moduleContext,
                            claim.Id,
                            rlsElevation,
                            isAnonymous,
                            cancellationToken
                        );
                    }
                }

                return response;
            }
            catch (Exception)
            {
                await ReleaseClaimAsync(
                    moduleContext,
                    claim.Id,
                    rlsElevation,
                    isAnonymous,
                    CancellationToken.None
                );
                throw;
            }
        }
    }

    private static async Task CommitCompletionAsync(
        DbContext moduleContext,
        DbSet<ModuleIdempotencyReceipt> receiptSet,
        ModuleIdempotencyReceipt claim,
        TRequest request,
        TResponse response,
        bool hasStableSubject,
        IIdEncryptionService? encryptionService,
        ICacheService? cacheService,
        IRlsElevationScope? rlsElevation,
        bool isAnonymous,
        CancellationToken cancellationToken
    )
    {
        var isCacheable =
            hasStableSubject
            && request is not IIdempotentCommand { IsResponseCacheable: false }
            && request is not IContainsSecretsInResponse;

        var rawSnapshotJson = isCacheable ? SerializeResponseValue(response) : null;
        if (isCacheable && rawSnapshotJson is not null && rawSnapshotJson.Length > 64 * 1024)
        {
            isCacheable = false;
            rawSnapshotJson = null;
        }

        var snapshotJsonToStore = rawSnapshotJson;
        var isEncrypted = false;
        if (isCacheable && !string.IsNullOrWhiteSpace(snapshotJsonToStore))
        {
            if (encryptionService is not null)
            {
                snapshotJsonToStore = encryptionService.EncryptString(snapshotJsonToStore);
                isEncrypted = true;
            }
        }

        claim.Status = isCacheable
            ? IdempotencyReceiptStatus.Completed
            : IdempotencyReceiptStatus.NonReplayable;
        claim.SnapshotJson = snapshotJsonToStore;
        claim.IsEncrypted = isEncrypted;
        claim.CompletedAtUtc = DateTime.UtcNow;
        claim.ExpiresAtUtc = DateTime.UtcNow.AddDays(30);

        if (moduleContext.Entry(claim).State == EntityState.Detached)
        {
            receiptSet.Attach(claim);
        }
        moduleContext.Entry(claim).State = EntityState.Modified;

        using (
            BeginAnonymousReceiptScope(
                rlsElevation,
                isAnonymous,
                "IdempotencyBehavior.CommitCompletion"
            )
        )
        {
            await moduleContext.SaveChangesAsync(cancellationToken);
        }

        if (cacheService is not null && isCacheable && !string.IsNullOrWhiteSpace(rawSnapshotJson))
        {
            var cachedReceipt = new PipelineIdempotencyReceipt
            {
                KeyHash = claim.KeyHash,
                PayloadHash = claim.PayloadHash,
                OperationName = claim.Operation,
                SnapshotJson = rawSnapshotJson,
                IsNonReplayableSecret = false,
                CreatedAtUtc = claim.CreatedAtUtc,
            };

            var receiptCacheKey =
                $"idempotency:receipt:{claim.TenantId:N}:{claim.ActorKey}:{claim.Operation}:{claim.KeyHash}";
            _ = cacheService.SetAsync(
                receiptCacheKey,
                cachedReceipt,
                IdempotencyConstants.DefaultTtl,
                cancellationToken
            );
        }
    }

    private static async Task ReleaseClaimAsync(
        DbContext context,
        Guid claimId,
        IRlsElevationScope? rlsElevation,
        bool isAnonymous,
        CancellationToken cancellationToken
    )
    {
        try
        {
            using var releaseScope = BeginAnonymousReceiptScope(
                rlsElevation,
                isAnonymous,
                "IdempotencyBehavior.ReleaseClaim"
            );
            context.ChangeTracker.Clear();
            var receiptSet = context.Set<ModuleIdempotencyReceipt>();
            var existing = await receiptSet.FindAsync([claimId], cancellationToken);
            if (existing is not null)
            {
                receiptSet.Remove(existing);
                await context.SaveChangesAsync(cancellationToken);
            }
        }
        catch
        {
            // Suppress release exception to preserve original error
        }
    }

    private static IDisposable? BeginAnonymousReceiptScope(
        IRlsElevationScope? rlsElevation,
        bool isAnonymous,
        string operation
    ) => isAnonymous ? rlsElevation?.Begin(RlsElevationReason.PreAuthLookup, operation) : null;

    internal static bool IsRlsOrPermissionViolation(Exception exception)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            if (current is TenantIsolationViolationException)
                return true;

            if (
                current is DbException dbEx
                && string.Equals(dbEx.SqlState, "42501", StringComparison.Ordinal)
            )
            {
                return true;
            }

            // SQL Server RLS BLOCK predicate (33504) or Oracle VPD policy violation (ORA-28115)
            var numberProp = current.GetType().GetProperty("Number");
            if (
                numberProp?.PropertyType == typeof(int)
                && numberProp.GetValue(current) is int providerErrorNumber
                && providerErrorNumber is 33504 or 28115
            )
            {
                return true;
            }

            if (
                !string.IsNullOrEmpty(current.Message)
                && (
                    current.Message.Contains(
                        "row-level security policy",
                        StringComparison.OrdinalIgnoreCase
                    ) || current.Message.Contains("ORA-28115", StringComparison.OrdinalIgnoreCase)
                )
            )
            {
                return true;
            }
        }

        return false;
    }

    private static TResponse HandleExistingReceipt(
        ModuleIdempotencyReceipt existing,
        string incomingPayloadHash,
        bool hasStableSubject,
        IIdEncryptionService? encryptionService,
        IIdempotencyContext? idempotencyContext
    )
    {
        if (existing.Status == IdempotencyReceiptStatus.Completed)
        {
            if (!IdempotencyReceiptHelper.HashesMatch(existing.PayloadHash, incomingPayloadHash))
            {
                return CreateFailureResponse(IdempotencyReceiptHelper.PayloadMismatchError);
            }

            if (!hasStableSubject || string.IsNullOrWhiteSpace(existing.SnapshotJson))
            {
                return CreateFailureResponse(
                    IdempotencyReceiptHelper.NonReplayableSecretConflictError
                );
            }

            var replayJson =
                existing.IsEncrypted && !string.IsNullOrWhiteSpace(existing.SnapshotJson)
                    ? encryptionService?.DecryptString(existing.SnapshotJson)
                        ?? existing.SnapshotJson
                    : existing.SnapshotJson;

            idempotencyContext?.MarkReplay(true);
            return CreateReplayResponse(replayJson);
        }

        if (existing.Status == IdempotencyReceiptStatus.NonReplayable)
        {
            if (!IdempotencyReceiptHelper.HashesMatch(existing.PayloadHash, incomingPayloadHash))
            {
                return CreateFailureResponse(IdempotencyReceiptHelper.PayloadMismatchError);
            }

            return CreateFailureResponse(IdempotencyReceiptHelper.NonReplayableSecretConflictError);
        }

        if (existing.Status == IdempotencyReceiptStatus.InProgress)
        {
            if (
                existing.LeaseExpiresAtUtc.HasValue
                && existing.LeaseExpiresAtUtc.Value > DateTime.UtcNow
            )
            {
                return CreateFailureResponse(IdempotencyReceiptHelper.InProgressConflictError);
            }
        }

        return CreateFailureResponse(IdempotencyReceiptHelper.InProgressConflictError);
    }

    private static (string ActorKey, bool HasStableSubject) ResolveActorScope(
        TRequest request,
        ICurrentUser? currentUser,
        IIdempotencyContext? idempotencyContext,
        IServiceProvider serviceProvider
    )
    {
        if (currentUser?.IsAuthenticated == true && currentUser.Id.HasValue)
        {
            var userKey = IdempotencyReceiptHelper.ComputeKeyHash(
                "user:" + currentUser.Id.Value.ToString("D")
            );
            return (userKey, true);
        }

        var subjectFromRequest = ExtractSubjectFromRequest(request);
        if (!string.IsNullOrWhiteSpace(subjectFromRequest))
        {
            var subjectKey = IdempotencyReceiptHelper.ComputeKeyHash(
                "subject:" + subjectFromRequest.Trim()
            );
            return (subjectKey, true);
        }

        var subjectFromHeaders = ExtractSubjectFromHttpHeaders(serviceProvider);
        if (!string.IsNullOrWhiteSpace(subjectFromHeaders))
        {
            var headerKey = IdempotencyReceiptHelper.ComputeKeyHash(
                "header:" + subjectFromHeaders.Trim()
            );
            // Client HTTP headers (e.g. X-Session-Id) are unvalidated client-controlled inputs.
            // Provide caller isolation but mark hasStableSubject = false to ensure Status = NonReplayable
            // and SnapshotJson = null, preventing forged headers from replaying or leaking responses.
            return (headerKey, false);
        }

        if (!string.IsNullOrWhiteSpace(idempotencyContext?.RequestNonce))
        {
            var nonceKey = IdempotencyReceiptHelper.ComputeKeyHash(
                "nonce:" + idempotencyContext.RequestNonce.Trim()
            );
            return (nonceKey, true);
        }

        var ephemeralKey = IdempotencyReceiptHelper.ComputeKeyHash(
            "anon:unbound:" + Guid.NewGuid().ToString("N")
        );
        return (ephemeralKey, false);
    }

    private static string? ExtractSubjectFromRequest(TRequest request)
    {
        var type = typeof(TRequest);
        string[] candidateProps =
        [
            "SubjectId",
            "GuestSessionId",
            "SessionId",
            "VerificationToken",
            "Token",
            "ClientNonce",
            "GuestToken",
            "Email",
            "UserId",
        ];

        foreach (var propName in candidateProps)
        {
            var prop = type.GetProperty(
                propName,
                BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase
            );
            if (prop is not null)
            {
                var val = prop.GetValue(request);
                if (val is not null)
                {
                    var strVal = val.ToString();
                    if (!string.IsNullOrWhiteSpace(strVal) && strVal != Guid.Empty.ToString())
                    {
                        return strVal;
                    }
                }
            }
        }
        return null;
    }

    private static string? ExtractSubjectFromHttpHeaders(IServiceProvider serviceProvider)
    {
        try
        {
            var accessor = serviceProvider.GetService<IHttpContextAccessor>();
            if (accessor?.HttpContext?.Request?.Headers is not null)
            {
                var headers = accessor.HttpContext.Request.Headers;
                string[] headerNames =
                [
                    "X-Session-Id",
                    "X-Guest-Session",
                    "X-Flow-Id",
                    "X-Client-Nonce",
                    "X-Verification-Token",
                ];

                foreach (var headerName in headerNames)
                {
                    if (headers.TryGetValue(headerName, out var val))
                    {
                        var str = val.ToString();
                        if (!string.IsNullOrWhiteSpace(str))
                            return str;
                    }
                }
            }
        }
        catch
        {
            // Ignore if HttpContext is not available
        }
        return null;
    }

    public static string? SynchronizeAndResolveKey(
        TRequest request,
        IIdempotencyContext? idempotencyContext
    ) => IdempotencyKeyHydrator<TRequest>.SynchronizeAndResolveKey(request, idempotencyContext);

    private static bool ResolveUsesModuleReceiptStore(TRequest request)
    {
        if (request is IIdempotentCommand idempotentCommand)
        {
            return idempotentCommand.UsesModuleReceiptStore;
        }

        // Commands that declare an explicit IdempotencyKey property are handled by their module's
        // transactional idempotency store (e.g., CRM, Venue, Finance, PartyKernel, WorkManagement, Entitlements).
        return RequestMetadata.IdempotencyKeyProperty is not null;
    }

    private static TResponse ResolveReplayOrMismatch(
        PipelineIdempotencyReceipt receipt,
        string currentPayloadHash,
        IIdempotencyContext? idempotencyContext
    )
    {
        if (!IdempotencyReceiptHelper.HashesMatch(receipt.PayloadHash, currentPayloadHash))
        {
            return CreateFailureResponse(IdempotencyReceiptHelper.PayloadMismatchError);
        }

        idempotencyContext?.MarkReplay(true);

        if (receipt.IsNonReplayableSecret)
        {
            return CreateFailureResponse(IdempotencyReceiptHelper.NonReplayableSecretConflictError);
        }

        return CreateReplayResponse(receipt.SnapshotJson);
    }

    private static void SynchronizeReplayState(
        TResponse response,
        IIdempotencyContext? idempotencyContext
    )
    {
        if (response is not Result result || !result.IsSuccess)
        {
            return;
        }

        var isReplay = result.IsReplay();

        if (!isReplay && ResponseMetadata.ValueProperty is { } valueProperty)
        {
            var innerValue = valueProperty.GetValue(response);
            if (innerValue is IIdempotentReplayResult replayResult)
            {
                isReplay = replayResult.IsReplay;
            }
            else if (
                innerValue is not null
                && ResponseMetadata.InnerReplayFlagGetter is { } replayGetter
            )
            {
                isReplay = replayGetter(innerValue);
            }
        }

        if (isReplay)
        {
            result.WithIdempotentReplay(true);
            idempotencyContext?.MarkReplay(true);
        }
    }

    private static string? SerializeResponseValue(TResponse response)
    {
        if (!ResponseMetadata.IsGenericResult || ResponseMetadata.ValueProperty is null)
        {
            return null;
        }

        if (
            ResponseMetadata.ResultValueType is not null
            && (
                typeof(System.IO.Stream).IsAssignableFrom(ResponseMetadata.ResultValueType)
                || ResponseMetadata
                    .ResultValueType.GetProperties(BindingFlags.Public | BindingFlags.Instance)
                    .Any(p => typeof(System.IO.Stream).IsAssignableFrom(p.PropertyType))
            )
        )
        {
            return null;
        }

        var value = ResponseMetadata.ValueProperty.GetValue(response);
        return value is null ? null : IdempotencyReceiptHelper.SerializeSnapshot(value);
    }

    private static TResponse CreateReplayResponse(string? snapshotJson)
    {
        if (!ResponseMetadata.IsGenericResult)
        {
            return (TResponse)(object)Result.Replay();
        }

        object? deserializedValue = null;
        if (
            !string.IsNullOrWhiteSpace(snapshotJson) && ResponseMetadata.ResultValueType is not null
        )
        {
            deserializedValue = JsonSerializer.Deserialize(
                snapshotJson,
                ResponseMetadata.ResultValueType,
                SnapshotJsonOptions
            );
        }

        var replayResult = (Result)
            ResponseMetadata.GenericReplayFactory!.Invoke(null, [deserializedValue])!;
        return (TResponse)(object)replayResult;
    }

    private static TResponse CreateFailureResponse(Error error)
    {
        if (!ResponseMetadata.IsGenericResult)
        {
            return (TResponse)(object)Result.Failure(error);
        }

        var failureResult = ResponseMetadata.GenericFailureFactory!.Invoke(null, [error])!;
        return (TResponse)failureResult;
    }

    private static readonly JsonSerializerOptions SnapshotJsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    private static class RequestMetadata
    {
        public static readonly PropertyInfo? IdempotencyKeyProperty =
            typeof(TRequest).GetProperty(
                nameof(IIdempotentCommand.IdempotencyKey),
                BindingFlags.Public | BindingFlags.Instance
            )
                is { PropertyType: var propType } prop
            && propType == typeof(string)
                ? prop
                : null;

        public static readonly bool IsCommand = DetermineIsCommand();

        public static readonly bool IsIdempotencyExempt = typeof(TRequest).IsDefined(
            typeof(IdempotencyExemptAttribute),
            inherit: true
        );

        public static readonly string OperationName = IdempotencyReceiptHelper.NormalizeOperation(
            typeof(TRequest).FullName ?? typeof(TRequest).Name
        );

        private static bool DetermineIsCommand()
        {
            var type = typeof(TRequest);
            if (
                typeof(IIdempotentCommand).IsAssignableFrom(type)
                || IdempotencyKeyProperty is not null
            )
            {
                return true;
            }

            foreach (var iface in type.GetInterfaces())
            {
                if (iface == typeof(ICommand))
                {
                    return true;
                }

                if (iface.IsGenericType)
                {
                    var genericDef = iface.GetGenericTypeDefinition();
                    if (genericDef == typeof(ICommand<>))
                    {
                        return true;
                    }

                    if (genericDef == typeof(IQuery<>))
                    {
                        return false;
                    }
                }
            }

            return type.Name.EndsWith("Command", StringComparison.Ordinal);
        }
    }

    private static class ResponseMetadata
    {
        public static readonly bool IsResultType = typeof(Result).IsAssignableFrom(
            typeof(TResponse)
        );

        public static readonly bool IsGenericResult =
            typeof(TResponse).IsGenericType
            && typeof(TResponse).GetGenericTypeDefinition() == typeof(Result<>);

        public static readonly Type? ResultValueType = IsGenericResult
            ? typeof(TResponse).GetGenericArguments()[0]
            : null;

        public static readonly PropertyInfo? ValueProperty = IsGenericResult
            ? typeof(TResponse).GetProperty(
                nameof(Result<object>.Value),
                BindingFlags.Public | BindingFlags.Instance
            )
            : null;

        public static readonly MethodInfo? GenericReplayFactory = ResultValueType is not null
            ? typeof(Result)
                .GetMethods(BindingFlags.Public | BindingFlags.Static)
                .First(m => m.Name == nameof(Result.Replay) && m.IsGenericMethodDefinition)
                .MakeGenericMethod(ResultValueType)
            : null;

        public static readonly MethodInfo? GenericFailureFactory = ResultValueType is not null
            ? typeof(Result)
                .GetMethods(BindingFlags.Public | BindingFlags.Static)
                .First(m =>
                    m.Name == nameof(Result.Failure)
                    && m.IsGenericMethodDefinition
                    && m.GetParameters().Length == 1
                    && m.GetParameters()[0].ParameterType == typeof(Error)
                )
                .MakeGenericMethod(ResultValueType)
            : null;

        public static readonly Func<object, bool>? InnerReplayFlagGetter =
            BuildInnerReplayFlagGetter();

        private static Func<object, bool>? BuildInnerReplayFlagGetter()
        {
            if (ResultValueType is null)
            {
                return null;
            }

            var prop = ResultValueType.GetProperty(
                "IsReplay",
                BindingFlags.Public | BindingFlags.Instance
            )
                ?? ResultValueType.GetProperty(
                    "WasIdempotentReplay",
                    BindingFlags.Public | BindingFlags.Instance
                );

            if (prop is null || prop.PropertyType != typeof(bool))
            {
                return null;
            }

            return instance => prop.GetValue(instance) is true;
        }
    }
}

/// <summary>
/// Serializable receipt envelope stored by <see cref="IdempotencyBehavior{TRequest,TResponse}"/>
/// for pipeline-managed idempotent commands.
/// </summary>
public sealed class PipelineIdempotencyReceipt
{
    public string KeyHash { get; set; } = string.Empty;

    public string PayloadHash { get; set; } = string.Empty;

    public string OperationName { get; set; } = string.Empty;

    public string? ActorScope { get; set; }

    public string? SnapshotJson { get; set; }

    public bool IsNonReplayableSecret { get; set; }

    public DateTime CreatedAtUtc { get; set; }
}

/// <summary>
/// Pre-processor that hydrates <c>IdempotencyKey</c> on commands from the ambient
/// <see cref="IIdempotencyContext"/> before <see cref="ValidationBehavior{TRequest,TResponse}"/> runs.
/// </summary>
public sealed class IdempotencyPreProcessor<TRequest> : IRequestPreProcessor<TRequest>
    where TRequest : notnull
{
    private readonly IServiceProvider _serviceProvider;

    public IdempotencyPreProcessor(IServiceProvider serviceProvider)
    {
        _serviceProvider = serviceProvider;
    }

    public Task Process(TRequest request, CancellationToken cancellationToken)
    {
        var idempotencyContext = _serviceProvider.GetService<IIdempotencyContext>();
        IdempotencyKeyHydrator<TRequest>.SynchronizeAndResolveKey(request, idempotencyContext);
        return Task.CompletedTask;
    }
}

/// <summary>
/// Zero-overhead cached reflection helper that synchronizes <c>IdempotencyKey</c> between
/// a command instance and the ambient <see cref="IIdempotencyContext"/>.
/// </summary>
public static class IdempotencyKeyHydrator<TRequest>
    where TRequest : notnull
{
    private static readonly PropertyInfo? IdempotencyKeyProperty =
        typeof(TRequest).GetProperty(
            nameof(IIdempotentCommand.IdempotencyKey),
            BindingFlags.Public | BindingFlags.Instance
        )
            is { PropertyType: var propType } prop
        && propType == typeof(string)
            ? prop
            : null;

    public static string? SynchronizeAndResolveKey(
        TRequest request,
        IIdempotencyContext? idempotencyContext
    )
    {
        idempotencyContext ??= IdempotencyContext.Current;
        var allowNonceFallback = request is IIdempotentCommand { AllowNonceFallback: true };
        string? explicitKey = null;

        if (IdempotencyKeyProperty is not null)
        {
            explicitKey = IdempotencyKeyProperty.GetValue(request) as string;
        }
        else if (request is IIdempotentCommand idempotentCommand)
        {
            explicitKey = idempotentCommand.IdempotencyKey;
        }

        var headerKey = idempotencyContext?.IdempotencyKey;
        if (!string.IsNullOrWhiteSpace(headerKey))
        {
            var trimmedHeader = headerKey.Trim();
            if (IdempotencyKeyProperty is { CanWrite: true } headerProp)
            {
                headerProp.SetValue(request, trimmedHeader);
            }

            return trimmedHeader;
        }

        if (!string.IsNullOrWhiteSpace(explicitKey))
        {
            var trimmed = explicitKey.Trim();
            if (
                IdempotencyKeyProperty is { CanWrite: true } explicitProp
                && !string.Equals(explicitKey, trimmed, StringComparison.Ordinal)
            )
            {
                explicitProp.SetValue(request, trimmed);
            }

            idempotencyContext?.SetIdempotencyKey(trimmed);
            return trimmed;
        }

        var ambientKey = idempotencyContext?.ResolveKey(null, allowNonceFallback);
        if (
            !string.IsNullOrWhiteSpace(ambientKey)
            && IdempotencyKeyProperty is { CanWrite: true } prop
        )
        {
            prop.SetValue(request, ambientKey);
        }

        return ambientKey;
    }
}
