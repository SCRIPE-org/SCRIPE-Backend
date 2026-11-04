using System.Reflection;
using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using Core.Application.Localization;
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
public sealed class IdempotencyBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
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
        if (!RequestMetadata.IsCommand || !ResponseMetadata.IsResultType)
        {
            return await next();
        }

        var idempotencyContext = _serviceProvider.GetService<IIdempotencyContext>() ?? IdempotencyContext.Current;

        // 1. Hydrate IdempotencyKey between request and ambient IIdempotencyContext before ValidationBehavior
        var effectiveKey = SynchronizeAndResolveKey(request, idempotencyContext);

        // 2. Determine whether this command delegates receipt persistence to a module-owned DB store
        var usesModuleReceiptStore = ResolveUsesModuleReceiptStore(request);

        // 3. If the command uses a module-owned DB receipt store, or no Idempotency-Key was provided,
        //    execute the pipeline and synchronize replay state post-execution.
        if (usesModuleReceiptStore || string.IsNullOrWhiteSpace(effectiveKey))
        {
            var moduleResponse = await next();
            SynchronizeReplayState(moduleResponse, idempotencyContext);
            return moduleResponse;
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

        var cacheService = _serviceProvider.GetService<ICacheService>();
        if (cacheService is null)
        {
            var passthroughResponse = await next();
            SynchronizeReplayState(passthroughResponse, idempotencyContext);
            return passthroughResponse;
        }

        var currentUser = _serviceProvider.GetService<ICurrentUser>();
        var tenantScope = (currentUser?.EffectiveTenantId ?? currentUser?.TenantId)?.ToString("N") ?? "global";
        var actorScope = currentUser?.Id?.ToString("N") ?? "anonymous";
        var operationScope = RequestMetadata.OperationName;
        var keyHash = IdempotencyReceiptHelper.ComputeKeyHash(normalizedKey);
        var payloadHash = IdempotencyReceiptHelper.ComputePayloadHash(request);

        var receiptCacheKey = $"idempotency:receipt:{tenantScope}:{actorScope}:{operationScope}:{keyHash}";
        var inFlightLockKey = $"idempotency:lock:{tenantScope}:{actorScope}:{operationScope}:{keyHash}";

        // 5. Fast-path check for an existing committed receipt
        var existingReceipt = await cacheService.GetAsync<PipelineIdempotencyReceipt>(
            receiptCacheKey,
            cancellationToken
        );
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
                    return ResolveReplayOrMismatch(existingReceipt, payloadHash, idempotencyContext);
                }

                var response = await next();
                SynchronizeReplayState(response, idempotencyContext);

                if (response is Result { IsSuccess: true } successResult && !successResult.IsReplay())
                {
                    var snapshotJson = SerializeResponseValue(response);
                    var receipt = new PipelineIdempotencyReceipt
                    {
                        KeyHash = keyHash,
                        PayloadHash = payloadHash,
                        OperationName = operationScope,
                        SnapshotJson = snapshotJson,
                        CreatedAtUtc = DateTime.UtcNow,
                    };

                    await cacheService.SetAsync(
                        receiptCacheKey,
                        receipt,
                        IdempotencyConstants.DefaultTtl,
                        cancellationToken
                    );

                    _logger.LogDebug(
                        "Stored pipeline idempotency receipt for {Operation} (Tenant: {TenantScope})",
                        operationScope,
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
        if (!string.IsNullOrWhiteSpace(snapshotJson) && ResponseMetadata.ResultValueType is not null)
        {
            deserializedValue = JsonSerializer.Deserialize(
                snapshotJson,
                ResponseMetadata.ResultValueType,
                SnapshotJsonOptions
            );
        }

        var replayResult = (Result)ResponseMetadata.GenericReplayFactory!.Invoke(
            null,
            [deserializedValue]
        )!;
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
            ) is { PropertyType: var propType } prop && propType == typeof(string)
                ? prop
                : null;

        public static readonly bool IsCommand = DetermineIsCommand();

        public static readonly string OperationName =
            typeof(TRequest).FullName ?? typeof(TRequest).Name;

        private static bool DetermineIsCommand()
        {
            var type = typeof(TRequest);
            if (typeof(IIdempotentCommand).IsAssignableFrom(type) || IdempotencyKeyProperty is not null)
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
        public static readonly bool IsResultType = typeof(Result).IsAssignableFrom(typeof(TResponse));

        public static readonly bool IsGenericResult =
            typeof(TResponse).IsGenericType
            && typeof(TResponse).GetGenericTypeDefinition() == typeof(Result<>);

        public static readonly Type? ResultValueType = IsGenericResult
            ? typeof(TResponse).GetGenericArguments()[0]
            : null;

        public static readonly PropertyInfo? ValueProperty = IsGenericResult
            ? typeof(TResponse).GetProperty(nameof(Result<object>.Value), BindingFlags.Public | BindingFlags.Instance)
            : null;

        public static readonly MethodInfo? GenericReplayFactory =
            ResultValueType is not null
                ? typeof(Result)
                    .GetMethods(BindingFlags.Public | BindingFlags.Static)
                    .First(m => m.Name == nameof(Result.Replay) && m.IsGenericMethodDefinition)
                    .MakeGenericMethod(ResultValueType)
                : null;

        public static readonly MethodInfo? GenericFailureFactory =
            ResultValueType is not null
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

        public static readonly Func<object, bool>? InnerReplayFlagGetter = BuildInnerReplayFlagGetter();

        private static Func<object, bool>? BuildInnerReplayFlagGetter()
        {
            if (ResultValueType is null)
            {
                return null;
            }

            var prop =
                ResultValueType.GetProperty("IsReplay", BindingFlags.Public | BindingFlags.Instance)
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

    public string? SnapshotJson { get; set; }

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
        ) is { PropertyType: var propType } prop && propType == typeof(string)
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
            if (IdempotencyKeyProperty is { CanWrite: true } explicitProp && !string.Equals(explicitKey, trimmed, StringComparison.Ordinal))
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

