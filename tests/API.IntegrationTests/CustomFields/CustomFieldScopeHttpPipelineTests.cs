using System.Collections.Concurrent;
using System.Net;
using System.Security.Claims;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using CustomFields.Application.Abstractions;
using CustomFields.Application.Commands;
using CustomFields.Application.DTOs;
using CustomFields.Application.Queries;
using CustomFields.Domain.Enums;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace API.IntegrationTests.CustomFields;

using Entity = global::CustomFields.Domain.Entities.CustomField;

/// <summary>
/// Exercises scope through a real in-memory ASP.NET Core host without a database. The sender is the
/// only seam: it captures the MVC-bound command and delegates all scope decisions to the production
/// <see cref="ICustomFieldScopePolicy"/>. Authentication, authorization policies, filters, request
/// localization, configured JSON options, controller mapping, ErrorResult, and response JSON are real.
/// </summary>
public sealed class CustomFieldScopeHttpPipelineTests
    : IAsyncLifetime,
        IClassFixture<CustomFieldScopeHttpPipelineTests.ScopeContractWebApplicationFactory>
{
    private const string Endpoint = "/api/v1/custom-fields";
    private readonly ScopeContractWebApplicationFactory _factory;
    private HttpClient _client = null!;
    private string _csrfToken = null!;

    public CustomFieldScopeHttpPipelineTests(ScopeContractWebApplicationFactory factory) =>
        _factory = factory;

    public async Task InitializeAsync()
    {
        _client = _factory.CreateClient(
            new WebApplicationFactoryClientOptions { AllowAutoRedirect = false }
        );

        using var bootstrap = Authenticated(HttpMethod.Get, Endpoint, tenantActor: false);
        using var response = await _client.SendAsync(bootstrap);
        response.EnsureSuccessStatusCode();
        _csrfToken = response.Headers.GetValues("X-CSRF-Token").Single();
    }

    public Task DisposeAsync()
    {
        _client.Dispose();
        return Task.CompletedTask;
    }

    [Theory]
    [InlineData("tenant", CustomFieldScope.Tenant, true)]
    [InlineData("platform", CustomFieldScope.PlatformOnly, false)]
    [InlineData("global", CustomFieldScope.Global, false)]
    public async Task Post_BindsEachExactLowercaseScope_AndGetSerializesItBack(
        string token,
        CustomFieldScope expected,
        bool tenantActor
    )
    {
        var key = $"http_{token}_{Guid.NewGuid():N}";
        using var post = Authenticated(HttpMethod.Post, Endpoint, tenantActor);
        post.Content = Json(CreateJson(key, $"\"scope\":\"{token}\""));

        var created = await _client.SendAsync(post);

        var createdBody = await created.Content.ReadAsStringAsync();
        created.StatusCode.Should().Be(HttpStatusCode.Created, createdBody);
        var captured = _factory.State.ByKey[key];
        captured
            .Command.Scope.Should()
            .Be(
                expected,
                "the value must be produced by MVC binding and forwarded by the controller"
            );
        captured
            .Decision.Scope.Should()
            .Be(expected, "the production policy must receive the MVC-bound command");

        using var get = Authenticated(HttpMethod.Get, Endpoint, tenantActor: false);
        var listed = await _client.SendAsync(get);
        listed.StatusCode.Should().Be(HttpStatusCode.OK);

        using var body = JsonDocument.Parse(await listed.Content.ReadAsStringAsync());
        var item = body
            .RootElement.GetProperty("items")
            .EnumerateArray()
            .Single(value => value.GetProperty("key").GetString() == key);

        item.GetProperty("scope").GetString().Should().Be(token);
        item.GetProperty("isGlobal").GetBoolean().Should().Be(expected == CustomFieldScope.Global);
        item.TryGetProperty("isInherited", out _).Should().BeTrue();
        item.GetProperty("canManage").GetBoolean().Should().BeTrue();

        using var detail = Authenticated(
            HttpMethod.Get,
            $"{Endpoint}/{captured.Id}",
            tenantActor: false
        );
        var detailed = await _client.SendAsync(detail);
        var detailedBody = await detailed.Content.ReadAsStringAsync();
        detailed.StatusCode.Should().Be(HttpStatusCode.OK, detailedBody);

        using var detailJson = JsonDocument.Parse(detailedBody);
        detailJson.RootElement.GetProperty("scope").GetString().Should().Be(token);
        detailJson
            .RootElement.GetProperty("isGlobal")
            .GetBoolean()
            .Should()
            .Be(expected == CustomFieldScope.Global);
        detailJson.RootElement.GetProperty("isInherited").GetBoolean().Should().BeFalse();
        detailJson.RootElement.GetProperty("canManage").GetBoolean().Should().BeTrue();
    }

    [Theory]
    [InlineData("Tenant")]
    [InlineData("PLATFORM")]
    [InlineData("Global")]
    public async Task Post_RejectsNonCanonicalScopeTokens_DuringMvcBinding(string token)
    {
        var key = $"http_bad_case_{Guid.NewGuid():N}";
        using var request = Authenticated(HttpMethod.Post, Endpoint, tenantActor: false);
        request.Content = Json(CreateJson(key, $"\"scope\":\"{token}\""));

        var response = await _client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        _factory
            .State.ByKey.Should()
            .NotContainKey(key, "a model-binding failure must not dispatch a command");
    }

    [Theory]
    [InlineData(null)]
    [InlineData(false)]
    public async Task Post_TrustedPlatformLegacySafeInput_RequiresExplicitScope(bool? isGlobal)
    {
        var legacy = isGlobal.HasValue
            ? $"\"isGlobal\":{isGlobal.Value.ToString().ToLowerInvariant()}"
            : null;
        using var request = Authenticated(HttpMethod.Post, Endpoint, tenantActor: false);
        request.Content = Json(CreateJson($"http_required_{Guid.NewGuid():N}", legacy));

        var response = await _client.SendAsync(request);

        await AssertError(
            response,
            HttpStatusCode.UnprocessableEntity,
            "SCOPE_REQUIRED",
            "Scope is required when creating a platform-owned custom field"
        );
    }

    [Theory]
    [InlineData(null)]
    [InlineData(false)]
    public async Task Post_TenantLegacySafeInput_DerivesTenantScope(bool? isGlobal)
    {
        var key = $"http_tenant_legacy_{Guid.NewGuid():N}";
        var legacy = isGlobal.HasValue
            ? $"\"isGlobal\":{isGlobal.Value.ToString().ToLowerInvariant()}"
            : null;
        using var request = Authenticated(HttpMethod.Post, Endpoint, tenantActor: true);
        request.Content = Json(CreateJson(key, legacy));

        var response = await _client.SendAsync(request);
        var responseBody = await response.Content.ReadAsStringAsync();

        response.StatusCode.Should().Be(HttpStatusCode.Created, responseBody);
        var captured = _factory.State.ByKey[key];
        captured.Command.Scope.Should().BeNull();
        captured.Command.IsGlobal.Should().Be(isGlobal);
        captured.Decision.Scope.Should().Be(CustomFieldScope.Tenant);
        captured.Decision.TenantId.Should().NotBeNull();
        captured.Decision.IsGloballyAvailable.Should().BeFalse();
    }

    [Fact]
    public async Task Post_TenantLegacyTrue_IsForbidden()
    {
        using var request = Authenticated(HttpMethod.Post, Endpoint, tenantActor: true);
        request.Content = Json(
            CreateJson($"http_tenant_legacy_true_{Guid.NewGuid():N}", "\"isGlobal\":true")
        );

        var response = await _client.SendAsync(request);

        await AssertError(
            response,
            HttpStatusCode.Forbidden,
            "SCOPE_FORBIDDEN",
            "The current actor context cannot create or manage the requested custom field scope"
        );
    }

    [Fact]
    public async Task Post_NoTenantWithoutSuperAdmin_LegacyTrue_IsForbidden()
    {
        using var request = Authenticated(HttpMethod.Post, Endpoint, tenantActor: false);
        request.Headers.Add("X-Test-SuperAdmin", "false");
        request.Content = Json(
            CreateJson($"http_untrusted_legacy_true_{Guid.NewGuid():N}", "\"isGlobal\":true")
        );

        var response = await _client.SendAsync(request);

        await AssertError(
            response,
            HttpStatusCode.Forbidden,
            "SCOPE_FORBIDDEN",
            "The current actor context cannot create or manage the requested custom field scope"
        );
    }

    [Fact]
    public async Task Post_LegacyTrue_MapsToGlobalOnlyForTrustedPlatformSuperAdmin()
    {
        var key = $"http_legacy_global_{Guid.NewGuid():N}";
        using var request = Authenticated(HttpMethod.Post, Endpoint, tenantActor: false);
        request.Content = Json(CreateJson(key, "\"isGlobal\":true"));

        var response = await _client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        _factory.State.ByKey[key].Command.Scope.Should().BeNull();
        _factory.State.ByKey[key].Command.IsGlobal.Should().Be(true);
        _factory.State.ByKey[key].Decision.Scope.Should().Be(CustomFieldScope.Global);
    }

    [Fact]
    public async Task Post_ConflictingScopeAndLegacyFlag_SerializesStableLocalizedError()
    {
        using var request = Authenticated(HttpMethod.Post, Endpoint, tenantActor: false);
        request.Content = Json(
            CreateJson(
                $"http_conflict_{Guid.NewGuid():N}",
                "\"scope\":\"platform\",\"isGlobal\":true"
            )
        );

        var response = await _client.SendAsync(request);

        await AssertError(
            response,
            HttpStatusCode.UnprocessableEntity,
            "SCOPE_CONFLICT",
            "The scope and isGlobal values conflict"
        );
    }

    [Fact]
    public async Task Put_AttemptedScopeChange_SerializesStableImmutableError()
    {
        var key = $"http_immutable_{Guid.NewGuid():N}";
        using (var create = Authenticated(HttpMethod.Post, Endpoint, tenantActor: false))
        {
            create.Content = Json(CreateJson(key, "\"scope\":\"platform\""));
            (await _client.SendAsync(create)).StatusCode.Should().Be(HttpStatusCode.Created);
        }

        var id = _factory.State.ByKey[key].Id;
        using var update = Authenticated(HttpMethod.Put, $"{Endpoint}/{id}", tenantActor: false);
        update.Content = Json(
            """
            {
              "labelEn":"Immutable HTTP probe",
              "isRequired":false,
              "sortOrder":0,
              "isActive":true,
              "scope":"global"
            }
            """
        );

        var response = await _client.SendAsync(update);

        await AssertError(
            response,
            HttpStatusCode.UnprocessableEntity,
            "SCOPE_IMMUTABLE",
            "A custom field's scope cannot be changed after creation"
        );
    }

    [Fact]
    public async Task Post_NoTenantWithoutSuperAdmin_IsForbidden_EvenThoughAuthenticated()
    {
        using var request = Authenticated(HttpMethod.Post, Endpoint, tenantActor: false);
        request.Headers.Add("X-Test-SuperAdmin", "false");
        request.Content = Json(
            CreateJson($"http_untrusted_{Guid.NewGuid():N}", "\"scope\":\"platform\"")
        );

        var response = await _client.SendAsync(request);

        await AssertError(
            response,
            HttpStatusCode.Forbidden,
            "SCOPE_FORBIDDEN",
            "The current actor context cannot create or manage the requested custom field scope"
        );
    }

    [Fact]
    public async Task Post_WithoutAuthentication_IsRejectedBeforeCommandDispatch()
    {
        var key = $"http_anonymous_{Guid.NewGuid():N}";
        using var request = new HttpRequestMessage(HttpMethod.Post, Endpoint)
        {
            Content = Json(CreateJson(key, "\"scope\":\"platform\"")),
        };

        var response = await _client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        _factory.State.ByKey.Should().NotContainKey(key);
    }

    private HttpRequestMessage Authenticated(HttpMethod method, string uri, bool tenantActor)
    {
        var request = new HttpRequestMessage(method, uri);
        request.Headers.Add("X-Test-Authenticated", "true");
        if (tenantActor)
        {
            request.Headers.Add("X-Test-Tenant-Id", Guid.NewGuid().ToString());
        }

        if (method != HttpMethod.Get && _csrfToken is not null)
        {
            request.Headers.Add("X-CSRF-Token", _csrfToken);
            request.Headers.Add(
                "X-Request-Timestamp",
                DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString()
            );
            request.Headers.Add("X-Request-Nonce", Guid.NewGuid().ToString());
        }

        return request;
    }

    private static StringContent Json(string json) => new(json, Encoding.UTF8, "application/json");

    private static string CreateJson(string key, string? scopeOrLegacy) =>
        $$"""
            {
              "entityTypeKey":"party.person",
              "key":"{{key}}",
              "labelEn":"HTTP scope probe",
              "valueType":"Text",
              "isRequired":false,
              "sortOrder":0{{(scopeOrLegacy is null ? string.Empty : $",{scopeOrLegacy}")}}
            }
            """;

    private static async Task AssertError(
        HttpResponseMessage response,
        HttpStatusCode status,
        string code,
        string message
    )
    {
        var responseBody = await response.Content.ReadAsStringAsync();
        response.StatusCode.Should().Be(status, responseBody);
        using var body = JsonDocument.Parse(responseBody);
        body.RootElement.GetProperty("statusCode").GetInt32().Should().Be((int)status);
        body.RootElement.GetProperty("errorCode").GetString().Should().Be(code);
        body.RootElement.GetProperty("message").GetString().Should().Be(message);
    }

    public sealed class ScopeContractWebApplicationFactory : WebApplicationFactory<Program>
    {
        internal ScopeContractState State { get; } = new();

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Development");
            builder.ConfigureAppConfiguration(
                (_, configuration) =>
                    configuration.AddInMemoryCollection(
                        new Dictionary<string, string?>
                        {
                            ["BackgroundJobs:Enabled"] = "false",
                            ["AstraFlow:Diagnostics:FailOnError"] = "false",
                        }
                    )
            );
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IHostedService>();
                services.RemoveAll<ISender>();
                services.RemoveAll<IAdminPermissionCache>();

                services.AddSingleton(State);
                services.AddScoped<ISender, ScopeContractSender>();
                services.AddScoped<IAdminPermissionCache, ScopeTestPermissionCache>();

                services
                    .AddAuthentication(options =>
                    {
                        options.DefaultAuthenticateScheme =
                            ScopeTestAuthenticationHandler.SchemeName;
                        options.DefaultChallengeScheme = ScopeTestAuthenticationHandler.SchemeName;
                    })
                    .AddScheme<AuthenticationSchemeOptions, ScopeTestAuthenticationHandler>(
                        ScopeTestAuthenticationHandler.SchemeName,
                        _ => { }
                    );
            });
        }
    }

    private sealed class ScopeTestAuthenticationHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder
    ) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        public const string SchemeName = "ScopeContractTest";
        private static readonly Guid AdminId = Guid.Parse("aeffea40-85db-45d6-b255-01406148a19d");

        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (Request.Headers["X-Test-Authenticated"] != "true")
            {
                return Task.FromResult(AuthenticateResult.NoResult());
            }

            var claims = new List<Claim>
            {
                new(ClaimTypes.NameIdentifier, AdminId.ToString()),
                new(ClaimTypes.Name, "scope-http-test"),
                new("admin", "true"),
            };

            var tenant = Request.Headers["X-Test-Tenant-Id"].FirstOrDefault();
            if (!string.IsNullOrWhiteSpace(tenant))
            {
                claims.Add(new Claim("tenantId", tenant));
            }

            var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, SchemeName));
            return Task.FromResult(
                AuthenticateResult.Success(new AuthenticationTicket(principal, SchemeName))
            );
        }
    }

    private sealed class ScopeTestPermissionCache(IHttpContextAccessor contextAccessor)
        : IAdminPermissionCache
    {
        private static readonly HashSet<string> Granted =
        [
            "custom-fields.create",
            "custom-fields.view",
            "custom-fields.update",
        ];

        public Task<HashSet<string>> GetPermissionsAsync(
            Guid adminId,
            CancellationToken ct = default
        ) => Task.FromResult(new HashSet<string>(Granted));

        public Task<Guid?> GetDefaultTenantIdAsync(CancellationToken ct = default) =>
            Task.FromResult<Guid?>(null);

        public bool TryGetCachedPermissions(Guid adminId, out HashSet<string>? permissions)
        {
            permissions = new HashSet<string>(Granted, StringComparer.OrdinalIgnoreCase);
            return true;
        }

        public bool TryGetCachedRoles(Guid adminId, out IReadOnlyList<string>? roles)
        {
            var superAdminHeader = contextAccessor
                .HttpContext?.Request.Headers["X-Test-SuperAdmin"]
                .ToString();
            var isSuperAdmin = !string.Equals(superAdminHeader, "false", StringComparison.Ordinal);
            roles = isSuperAdmin ? ["SUPER_ADMIN"] : [];
            return true;
        }

        public bool TryGetCachedIsSystemProtectedAdmin(Guid adminId, out bool isSystemProtected)
        {
            isSystemProtected = false;
            return true;
        }

        public bool TryGetCachedDefaultTenantId(out Guid? tenantId)
        {
            tenantId = null;
            return true;
        }

        public Task<IReadOnlyList<string>> GetRolesAsync(
            Guid adminId,
            CancellationToken ct = default
        )
        {
            var superAdminHeader = contextAccessor
                .HttpContext?.Request.Headers["X-Test-SuperAdmin"]
                .ToString();
            var isSuperAdmin = !string.Equals(superAdminHeader, "false", StringComparison.Ordinal);
            IReadOnlyList<string> roles = isSuperAdmin ? ["SUPER_ADMIN"] : [];
            return Task.FromResult(roles);
        }

        public Task<IReadOnlyDictionary<string, List<string>>> GetRestrictedFieldsAsync(
            Guid adminId,
            CancellationToken ct = default
        ) =>
            Task.FromResult<IReadOnlyDictionary<string, List<string>>>(
                new Dictionary<string, List<string>>()
            );

        public Task<IReadOnlyDictionary<string, string>> GetPermissionScopesAsync(
            Guid adminId,
            CancellationToken ct = default
        ) => Task.FromResult<IReadOnlyDictionary<string, string>>(new Dictionary<string, string>());

        public Task<bool> GetIsSystemProtectedAdminAsync(
            Guid adminId,
            CancellationToken ct = default
        ) => Task.FromResult(false);

        public Task<HashSet<string>> GetPlatformOnlyPermissionCodesAsync(
            CancellationToken ct = default
        ) => Task.FromResult(new HashSet<string>());

        public void PrimeCache(
            Guid adminId,
            IReadOnlyList<string> roles,
            IReadOnlyList<string> permissions,
            IReadOnlyDictionary<string, List<string>>? restrictedFields = null,
            IReadOnlyDictionary<string, string>? permissionScopes = null,
            bool isSystemProtectedAdmin = false
        ) { }

        public void InvalidateAdmin(Guid adminId) { }

        public void InvalidateByRole(Guid roleId) { }

        public void InvalidateAll() { }
    }

    private sealed class ScopeContractSender(
        ICustomFieldScopePolicy policy,
        ScopeContractState state
    ) : ISender
    {
        public Task<TResponse> Send<TResponse>(
            IRequest<TResponse> request,
            CancellationToken cancellationToken
        )
        {
            object response = request switch
            {
                CreateCustomFieldCommand command => Create(command),
                UpdateCustomFieldCommand command => Update(command),
                GetCustomFieldByIdQuery query => Detail(query),
                GetCustomFieldsQuery query => List(query),
                _ => throw new NotSupportedException(
                    $"{nameof(ScopeContractSender)} does not handle {request.GetType().Name}."
                ),
            };

            return Task.FromResult((TResponse)response);
        }

        public Task Send(IRequest request, CancellationToken cancellationToken) =>
            throw new NotSupportedException(
                "The scope HTTP fixture uses only result-bearing requests."
            );

        public Task<object?> Send(object request, CancellationToken cancellationToken) =>
            throw new NotSupportedException("The scope HTTP fixture uses strongly typed requests.");

        private Result<string> Create(CreateCustomFieldCommand command)
        {
            var decision = policy.ResolveCreateScope(command.Scope, command.IsGlobal);
            if (decision.IsFailure)
            {
                return decision.Error;
            }

            var id = $"enc_{command.Key}";
            state.ByKey[command.Key] = new CapturedField(id, command, decision.Value);
            return Result.Success(id);
        }

        private Result Update(UpdateCustomFieldCommand command)
        {
            var captured = state.ByKey.Values.Single(value => value.Id == command.Id);
            var field = new Entity
            {
                TenantId = captured.Decision.TenantId,
                IsGloballyAvailable = captured.Decision.IsGloballyAvailable,
            };

            return policy.ValidateUpdateScope(field, command.Scope, command.IsGlobal);
        }

        private Result<CustomFieldResponse> Detail(GetCustomFieldByIdQuery query)
        {
            var captured = state.ByKey.Values.Single(value => value.Id == query.Id);

            return Result.Success(
                new CustomFieldResponse(
                    captured.Id,
                    captured.Command.EntityTypeKey,
                    captured.Command.Key,
                    captured.Command.LabelEn,
                    captured.Command.LabelAr,
                    captured.Command.PlaceholderEn,
                    captured.Command.PlaceholderAr,
                    captured.Command.ValueType,
                    captured.Command.IsRequired,
                    captured.Command.Options,
                    captured.Command.OptionsAr,
                    captured.Command.SortOrder,
                    true,
                    DateTime.UnixEpoch,
                    null,
                    captured.Command.ValidatorKind,
                    captured.Command.ValidatorParam,
                    captured.Command.FieldGroupId,
                    captured.Command.Sensitivity,
                    captured.Command.IsExportable,
                    captured.Command.ReferenceTargetEntityTypeKey,
                    captured.Decision.Scope,
                    captured.Decision.IsGloballyAvailable,
                    captured.Decision.IsInherited,
                    captured.Decision.CanManage
                )
            );
        }

        private Result<PagedResult<CustomFieldListResponse>> List(GetCustomFieldsQuery query)
        {
            var items = state
                .ByKey.Values.Select(value => new CustomFieldListResponse(
                    value.Id,
                    value.Command.EntityTypeKey,
                    value.Command.Key,
                    value.Command.LabelEn,
                    value.Command.LabelAr,
                    value.Command.ValueType,
                    value.Command.IsRequired,
                    value.Command.SortOrder,
                    true,
                    DateTime.UnixEpoch,
                    value.Decision.IsGloballyAvailable,
                    value.Decision.Scope,
                    value.Decision.IsInherited,
                    value.Decision.CanManage
                ))
                .ToList();

            return Result.Success(
                new PagedResult<CustomFieldListResponse>(
                    items,
                    items.Count,
                    query.Page,
                    query.PageSize
                )
            );
        }
    }

    internal sealed class ScopeContractState
    {
        public ConcurrentDictionary<string, CapturedField> ByKey { get; } = new();
    }

    internal sealed record CapturedField(
        string Id,
        CreateCustomFieldCommand Command,
        CustomFieldScopeDecision Decision
    );
}
