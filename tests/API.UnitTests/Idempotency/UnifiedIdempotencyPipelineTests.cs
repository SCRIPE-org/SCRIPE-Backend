using API.Filters;
using API.Middleware;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.Idempotency;
using FluentValidation;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace API.UnitTests.Idempotency;

/// <summary>
/// Unit tests verifying the unified platform idempotency architecture across:
/// 1. <see cref="IdempotencyMiddleware"/> (transport header extraction and response header emission)
/// 2. <see cref="IdempotencyResultFilter"/> (automatic 201 -> 200 status normalization and replay header emission)
/// 3. <see cref="IdempotencyBehavior{TRequest,TResponse}"/> (ambient key hydration, SHA-256 payload fingerprint verification,
///    concurrent in-flight lock protection, and cached replay short-circuiting)
/// </summary>
public class UnifiedIdempotencyPipelineTests
{
    private sealed record SampleMutatingCommand(string Name, decimal Amount)
        : ICommand<Result<Guid>>;

    private sealed class SampleHydratedCommand : ICommand<Result<Guid>>, IIdempotentCommand
    {
        public string Name { get; init; } = string.Empty;
        public decimal Amount { get; init; }
        public string? IdempotencyKey { get; set; }
        public bool UsesModuleReceiptStore => false;
    }

    private sealed class InMemoryCacheService : ICacheService
    {
        private readonly Dictionary<string, object> _store = new(StringComparer.Ordinal);

        public Task<T?> GetAsync<T>(string key, CancellationToken ct = default)
            where T : class
        {
            if (_store.TryGetValue(key, out var val) && val is T typed)
                return Task.FromResult<T?>(typed);
            return Task.FromResult<T?>(default);
        }

        public Task SetAsync<T>(
            string key,
            T value,
            TimeSpan? expiration = null,
            CancellationToken ct = default
        )
            where T : class
        {
            _store[key] = value;
            return Task.CompletedTask;
        }

        public Task<bool> TryAddAsync<T>(
            string key,
            T value,
            TimeSpan? expiration = null,
            CancellationToken ct = default
        )
            where T : class
        {
            if (_store.ContainsKey(key))
                return Task.FromResult(false);

            _store[key] = value;
            return Task.FromResult(true);
        }

        public Task<long> SetMaxAsync(
            string key,
            long value,
            TimeSpan? expiration = null,
            CancellationToken ct = default
        )
        {
            _store[key] = value;
            return Task.FromResult(value);
        }

        public Task<long?> GetLongAsync(string key, CancellationToken ct = default)
        {
            if (_store.TryGetValue(key, out var val) && val is long l)
                return Task.FromResult<long?>(l);
            return Task.FromResult<long?>(null);
        }

        public Task RemoveAsync(string key, CancellationToken ct = default)
        {
            _store.Remove(key);
            return Task.CompletedTask;
        }

        public Task RemoveByPrefixAsync(string prefix, CancellationToken ct = default)
        {
            var keys = _store
                .Keys.Where(k => k.StartsWith(prefix, StringComparison.Ordinal))
                .ToList();
            foreach (var key in keys)
                _store.Remove(key);
            return Task.CompletedTask;
        }

        public Task<bool> ExistsAsync(string key, CancellationToken ct = default) =>
            Task.FromResult(_store.ContainsKey(key));

        public async Task<T> GetOrCreateAsync<T>(
            string key,
            Func<Task<T>> factory,
            TimeSpan? expiration = null,
            CancellationToken ct = default
        )
            where T : class
        {
            var existing = await GetAsync<T>(key, ct);
            if (existing is not null)
                return existing;
            var created = await factory();
            await SetAsync(key, created, expiration, ct);
            return created;
        }
    }

    private sealed class StubCurrentUser : ICurrentUser
    {
        public Guid? Id { get; init; } = Guid.Parse("11111111-1111-1111-1111-111111111111");
        public string? Username => "test@scripe.io";
        public bool IsAuthenticated => true;
        public bool IsOperationalUser => true;
        public bool IsSuperUser => false;
        public bool IsSystemProtectedUser => false;
        public Guid? TenantId { get; init; } = Guid.Parse("22222222-2222-2222-2222-222222222222");
        public Guid? ClaimTenantId => TenantId;
        public string? TenantHierarchyPath => $"/{TenantId}/";
        public bool IncludeChildTenants => false;
        public Guid? ContextTenantId => null;
        public IEnumerable<string> Roles => ["User"];
        public IEnumerable<string> Permissions => [];
        public IReadOnlyDictionary<string, List<string>> RestrictedFields =>
            new Dictionary<string, List<string>>();
        public IReadOnlyDictionary<string, string> PermissionScopes =>
            new Dictionary<string, string>();
        public string? IpAddress => "127.0.0.1";
        public string? UserAgent => "UnitTest";

        public bool HasPermission(string permission) => true;

        public bool HasPermissionForTenant(string permission, Guid? targetTenantId) => true;

        public bool CanAccessTenant(Guid? targetTenantId) => true;

        public bool HasRole(string role) => true;

        public string? GetClaim(string claimType) => null;
    }

    private static IServiceProvider CreateBehaviorServiceProvider(
        IIdempotencyContext idempotencyContext,
        ICacheService cacheService,
        ICurrentUser currentUser
    )
    {
        var services = new ServiceCollection();
        services.AddSingleton(idempotencyContext);
        services.AddSingleton(cacheService);
        services.AddSingleton(currentUser);
        return services.BuildServiceProvider();
    }

    [Fact]
    public async Task IdempotencyMiddleware_ExtractsStandardHeader_HydratesAmbientContext_AndEmitsReplayHeader()
    {
        var context = new DefaultHttpContext();
        context.Request.Headers[IdempotencyConstants.HeaderName] = "  idem-key-123  ";
        context.Request.Headers[IdempotencyConstants.NonceHeaderName] = "nonce-456";
        var idempotencyContext = new IdempotencyContext();

        var middleware = new IdempotencyMiddleware(hc =>
        {
            idempotencyContext.IdempotencyKey.Should().Be("idem-key-123");
            idempotencyContext.RequestNonce.Should().Be("nonce-456");
            hc.Items[IdempotencyConstants.HttpContextKeyItem].Should().Be("idem-key-123");

            // Simulate handler/pipeline marking this execution as an idempotent replay
            idempotencyContext.MarkReplay(true);
            return Task.CompletedTask;
        });

        await middleware.InvokeAsync(context, idempotencyContext);

        context.Items[IdempotencyConstants.HttpContextReplayedItem].Should().Be(true);
        context
            .Response.Headers[IdempotencyConstants.ReplayedHeaderName]
            .ToString()
            .Should()
            .Be("true");
    }

    [Fact]
    public void IdempotencyResultFilter_NormalizesCreated201To200Ok_AndEmitsReplayHeader_WhenReplayMarked()
    {
        var idempotencyContext = new IdempotencyContext();
        idempotencyContext.SetIdempotencyKey("idem-filter-test");
        idempotencyContext.MarkReplay(true);

        var httpContext = new DefaultHttpContext();
        var actionContext = new ActionContext(httpContext, new RouteData(), new ActionDescriptor());
        var createdResult = new CreatedAtActionResult(
            "GetById",
            "Leads",
            new { id = "enc_1" },
            new { id = "enc_1" }
        );
        var resultExecutingContext = new ResultExecutingContext(
            actionContext,
            new List<IFilterMetadata>(),
            createdResult,
            controller: new object()
        );

        var filter = new IdempotencyResultFilter(idempotencyContext);
        filter.OnResultExecuting(resultExecutingContext);

        var normalized = resultExecutingContext
            .Result.Should()
            .BeOfTypeAndWhich<OkObjectResult>()
            .Subject;
        normalized.StatusCode.Should().Be(StatusCodes.Status200OK);
        httpContext
            .Response.Headers[IdempotencyConstants.ReplayedHeaderName]
            .ToString()
            .Should()
            .Be("true");
    }

    [Fact]
    public async Task IdempotencyBehavior_HydratesKeyFromAmbientContext_DedupesReplay_AndDetectsPayloadMismatch()
    {
        var cache = new InMemoryCacheService();
        var currentUser = new StubCurrentUser();
        var idempotencyContext = new IdempotencyContext();
        idempotencyContext.SetIdempotencyKey("idem-behavior-key-001");

        var behavior = new IdempotencyBehavior<SampleHydratedCommand, Result<Guid>>(
            CreateBehaviorServiceProvider(idempotencyContext, cache, currentUser),
            NullLogger<IdempotencyBehavior<SampleHydratedCommand, Result<Guid>>>.Instance
        );

        var createdEntityId = Guid.NewGuid();
        var handlerExecutionCount = 0;

        // 1. First execution with ambient Idempotency-Key (command.IdempotencyKey is null before behavior runs)
        var firstCommand = new SampleHydratedCommand
        {
            Name = "Al-Ahly Pitch Booking",
            Amount = 1500m,
            IdempotencyKey = null,
        };
        var firstResult = await behavior.Handle(
            firstCommand,
            () =>
            {
                handlerExecutionCount++;
                return Task.FromResult(Result.Success(createdEntityId));
            },
            CancellationToken.None
        );

        firstCommand.IdempotencyKey.Should().Be("idem-behavior-key-001");
        firstResult.IsSuccess.Should().BeTrue();
        firstResult.Value.Should().Be(createdEntityId);
        firstResult.IsReplay().Should().BeFalse();
        handlerExecutionCount.Should().Be(1);
        idempotencyContext.IsReplay.Should().BeFalse();

        // 2. Identical retry with same ambient Idempotency-Key -> short-circuits handler and returns cached replay
        var secondIdempotencyContext = new IdempotencyContext();
        secondIdempotencyContext.SetIdempotencyKey("idem-behavior-key-001");
        var secondBehavior = new IdempotencyBehavior<SampleHydratedCommand, Result<Guid>>(
            CreateBehaviorServiceProvider(secondIdempotencyContext, cache, currentUser),
            NullLogger<IdempotencyBehavior<SampleHydratedCommand, Result<Guid>>>.Instance
        );

        var replayCommand = new SampleHydratedCommand
        {
            Name = "Al-Ahly Pitch Booking",
            Amount = 1500m,
            IdempotencyKey = null,
        };
        var replayResult = await secondBehavior.Handle(
            replayCommand,
            () =>
            {
                handlerExecutionCount++;
                return Task.FromResult(Result.Success(Guid.NewGuid()));
            },
            CancellationToken.None
        );

        replayResult.IsSuccess.Should().BeTrue();
        replayResult.Value.Should().Be(createdEntityId);
        replayResult.IsReplay().Should().BeTrue();
        handlerExecutionCount.Should().Be(1); // Handler was NOT invoked a second time
        secondIdempotencyContext.IsReplay.Should().BeTrue();

        // 3. Same Idempotency-Key with mutated payload -> returns 409 Conflict (idempotency.payload_mismatch)
        var thirdIdempotencyContext = new IdempotencyContext();
        thirdIdempotencyContext.SetIdempotencyKey("idem-behavior-key-001");
        var thirdBehavior = new IdempotencyBehavior<SampleHydratedCommand, Result<Guid>>(
            CreateBehaviorServiceProvider(thirdIdempotencyContext, cache, currentUser),
            NullLogger<IdempotencyBehavior<SampleHydratedCommand, Result<Guid>>>.Instance
        );

        var mutatedCommand = new SampleHydratedCommand
        {
            Name = "Al-Ahly Pitch Booking",
            Amount = 9999m,
            IdempotencyKey = null,
        };
        var conflictResult = await thirdBehavior.Handle(
            mutatedCommand,
            () =>
            {
                handlerExecutionCount++;
                return Task.FromResult(Result.Success(Guid.NewGuid()));
            },
            CancellationToken.None
        );

        conflictResult.IsFailure.Should().BeTrue();
        conflictResult.Error.Type.Should().Be(ErrorType.Conflict);
        conflictResult.Error.Code.Should().Be("idempotency.payload_mismatch");
        handlerExecutionCount.Should().Be(1);
    }

    private sealed class SampleValidatedCommandValidator
        : FluentValidation.AbstractValidator<SampleHydratedCommand>
    {
        public SampleValidatedCommandValidator()
        {
            RuleFor(x => x.IdempotencyKey)
                .NotEmpty()
                .MaximumLength(IdempotencyConstants.MaxKeyLength);
            RuleFor(x => x.Name).NotEmpty();
        }
    }

    [Fact]
    public async Task ValidationBehavior_HydratesIdempotencyKeyFromAmbientContext_BeforeValidatorsRun()
    {
        var cache = new InMemoryCacheService();
        var currentUser = new StubCurrentUser();
        var idempotencyContext = new IdempotencyContext();
        idempotencyContext.SetIdempotencyKey("ambient-header-key-999");

        var sp = CreateBehaviorServiceProvider(idempotencyContext, cache, currentUser);
        var validators = new FluentValidation.IValidator<SampleHydratedCommand>[]
        {
            new SampleValidatedCommandValidator(),
        };

        var validationBehavior = new ValidationBehavior<SampleHydratedCommand, Result<Guid>>(
            validators,
            sp
        );
        var command = new SampleHydratedCommand
        {
            Name = "Clean Controller Action",
            Amount = 250m,
            IdempotencyKey = null,
        };

        var expectedId = Guid.NewGuid();
        var result = await validationBehavior.Handle(
            command,
            () => Task.FromResult(Result.Success(expectedId)),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(expectedId);
        command.IdempotencyKey.Should().Be("ambient-header-key-999");
    }

    [Fact]
    public async Task IdempotencyBehavior_ConcurrentInFlightDuplicate_Returns409InProgressConflict()
    {
        var cache = new InMemoryCacheService();
        var currentUser = new StubCurrentUser();
        var idempotencyContext = new IdempotencyContext();
        idempotencyContext.SetIdempotencyKey("concurrent-idem-key-777");

        var sp = CreateBehaviorServiceProvider(idempotencyContext, cache, currentUser);
        var behavior = new IdempotencyBehavior<SampleHydratedCommand, Result<Guid>>(
            sp,
            NullLogger<IdempotencyBehavior<SampleHydratedCommand, Result<Guid>>>.Instance
        );

        var tcs = new TaskCompletionSource<Result<Guid>>();
        var cmd1 = new SampleHydratedCommand { Name = "Concurrent Op", Amount = 500m };

        // Start first execution and hold it in flight
        var inFlightTask = behavior.Handle(cmd1, () => tcs.Task, CancellationToken.None);

        // Concurrent duplicate with same key while first is still in flight
        var cmd2 = new SampleHydratedCommand { Name = "Concurrent Op", Amount = 500m };
        var concurrentResult = await behavior.Handle(
            cmd2,
            () => Task.FromResult(Result.Success(Guid.NewGuid())),
            CancellationToken.None
        );

        concurrentResult.IsFailure.Should().BeTrue();
        concurrentResult.Error.Type.Should().Be(ErrorType.Conflict);
        concurrentResult.Error.Code.Should().Be("idempotency.in_progress");

        // Complete first execution
        var finalId = Guid.NewGuid();
        tcs.SetResult(Result.Success(finalId));
        var firstCompleted = await inFlightTask;
        firstCompleted.IsSuccess.Should().BeTrue();
        firstCompleted.Value.Should().Be(finalId);
    }

    private sealed record SampleFingerprintedCommand(
        string Name,
        decimal Amount,
        string? IdempotencyKey,
        string? ExpectedRowVersion
    );

    [Fact]
    public void IdempotencyFingerprint_ComputeFromJson_ExcludesIdempotencyKeyAndExpectedRowVersion()
    {
        var cmdA = new SampleFingerprintedCommand("Deal A", 1200m, "key-1", "AAAA==");
        var cmdB = new SampleFingerprintedCommand("Deal A", 1200m, "key-2", "BBBB==");
        var cmdMutated = new SampleFingerprintedCommand("Deal B", 1200m, "key-1", "AAAA==");

        var hashA = IdempotencyFingerprint.ComputeFromJson(cmdA);
        var hashB = IdempotencyFingerprint.ComputeFromJson(cmdB);
        var hashMutated = IdempotencyFingerprint.ComputeFromJson(cmdMutated);

        hashA.Should().Be(hashB);
        hashA.Should().NotBe(hashMutated);
    }

    [Fact]
    public void IdempotencyKeyHydrator_EnforcesHttpHeaderPrecedenceOverBodyFallback_AndTrimsKeyOnCommand()
    {
        // 1. Header key wins over body key on command
        var ctxWithHeader = new IdempotencyContext();
        ctxWithHeader.SetIdempotencyKey("  canonical-header-key  ");
        var cmdWithBodyKey = new SampleHydratedCommand
        {
            Name = "Precedence Test",
            Amount = 100m,
            IdempotencyKey = "  body-fallback-key  ",
        };

        var resolved = IdempotencyKeyHydrator<SampleHydratedCommand>.SynchronizeAndResolveKey(
            cmdWithBodyKey,
            ctxWithHeader
        );
        resolved.Should().Be("canonical-header-key");
        cmdWithBodyKey.IdempotencyKey.Should().Be("canonical-header-key");

        // 2. Padded key on command is trimmed in-place when header is absent
        var emptyCtx = new IdempotencyContext();
        var cmdWithPaddedKey = new SampleHydratedCommand
        {
            Name = "Trim Test",
            Amount = 100m,
            IdempotencyKey = "  padded-body-key  ",
        };

        var trimmed = IdempotencyKeyHydrator<SampleHydratedCommand>.SynchronizeAndResolveKey(
            cmdWithPaddedKey,
            emptyCtx
        );
        trimmed.Should().Be("padded-body-key");
        cmdWithPaddedKey.IdempotencyKey.Should().Be("padded-body-key");
        emptyCtx.IdempotencyKey.Should().Be("padded-body-key");
    }

    [Fact]
    public void AllControllers_NeverDeclareIdempotencyFromHeaderParameters()
    {
        var apiAssembly = typeof(IdempotencyMiddleware).Assembly;
        var controllerTypes = apiAssembly
            .GetTypes()
            .Where(t => !t.IsAbstract && typeof(ControllerBase).IsAssignableFrom(t));

        var offendingParameters = new List<string>();

        foreach (var controller in controllerTypes)
        {
            foreach (
                var method in controller.GetMethods(
                    System.Reflection.BindingFlags.Public
                        | System.Reflection.BindingFlags.Instance
                        | System.Reflection.BindingFlags.DeclaredOnly
                )
            )
            {
                foreach (var param in method.GetParameters())
                {
                    var fromHeader = (FromHeaderAttribute?)
                        Attribute.GetCustomAttribute(param, typeof(FromHeaderAttribute));
                    var headerName = fromHeader?.Name ?? param.Name ?? string.Empty;
                    if (
                        fromHeader is not null
                        && headerName.Contains("idempotency", StringComparison.OrdinalIgnoreCase)
                    )
                    {
                        offendingParameters.Add(
                            $"{controller.FullName}.{method.Name}({param.Name})"
                        );
                    }
                }
            }
        }

        offendingParameters
            .Should()
            .BeEmpty(
                "all idempotency headers must be extracted centrally by IdempotencyMiddleware rather than controller [FromHeader] parameters"
            );
    }
}
