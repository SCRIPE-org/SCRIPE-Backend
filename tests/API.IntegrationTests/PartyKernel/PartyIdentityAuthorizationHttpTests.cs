using System.Net;
using System.Net.Http.Json;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text.Encodings.Web;
using AstraFlow.Mediator;
using AwesomeAssertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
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
using PartyKernel.Application.Commands;
using PartyKernel.Application.DTOs;
using PartyKernel.Application.Queries;

namespace API.IntegrationTests.PartyKernel;

/// <summary>
/// Exercises the real MVC and authorization pipeline for Party identity routes without dispatching
/// into persistence. Refused requests must stop before the mediator, so no database is required.
/// </summary>
public sealed class PartyIdentityAuthorizationHttpTests
    : IClassFixture<PartyIdentityAuthorizationHttpTests.PartyAuthorizationWebApplicationFactory>
{
    private const string EncryptedPersonId = "opaque-encrypted-person-id";
    private const string CanonicalPartyId = "encrypted-canonical-party-id";
    private static readonly Guid PersonPartyId = Guid.Parse("0d54e6af-425b-4e5d-82d5-617d831b1d34");

    private readonly PartyAuthorizationWebApplicationFactory _factory;
    private readonly HttpClient _client;

    public PartyIdentityAuthorizationHttpTests(PartyAuthorizationWebApplicationFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
        });
    }

    [Fact]
    public async Task CreatePerson_RequiresAuthenticationBeforeDispatch()
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/Parties/people")
        {
            Content = JsonContent.Create(new { fullName = "مريم" }),
        };
        request.Headers.Add("Idempotency-Key", "http-auth-test");

        using var response = await _client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task CreatePerson_RequiresBothCreatePermissionsBeforeDispatch()
    {
        using var request = AuthenticatedRequest(
            HttpMethod.Post,
            "/api/v1/Parties/people",
            "parties.create");
        request.Content = JsonContent.Create(new { fullName = "مريم" });
        request.Headers.Add("Idempotency-Key", "http-permission-test");

        using var response = await _client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task CreateOrganization_RequiresOrganizationCreatePermissionBeforeDispatch()
    {
        using var request = AuthenticatedRequest(
            HttpMethod.Post,
            "/api/v1/Parties/organizations",
            "parties.create");
        request.Content = JsonContent.Create(new { legalName = "Northstar LLC" });

        using var response = await _client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task ProfileRead_RequiresPartyViewPermissionBeforeDispatch()
    {
        using var request = AuthenticatedRequest(
            HttpMethod.Get,
            "/api/v1/Parties/opaque-encrypted-id/profile");

        using var response = await _client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task PersonDetail_RequiresPartyPeopleViewPermission()
    {
        using var request = AuthenticatedRequest(
            HttpMethod.Get,
            $"/api/v1/party-people/{EncryptedPersonId}");

        using var response = await _client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task PersonDetail_RejectsUnauthenticatedReader()
    {
        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            $"/api/v1/party-people/{EncryptedPersonId}");

        using var response = await _client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task PersonDetail_AuthorizedUnrestrictedReaderGetsEncryptedAndLegacyFields()
    {
        using var request = PersonDetailRequest("person-response", "party-people.view");

        using var response = await _client.SendAsync(request);
        var body = await response.Content.ReadAsStringAsync();

        response.StatusCode.Should().Be(HttpStatusCode.OK, body);
        using var json = System.Text.Json.JsonDocument.Parse(body);
        var person = json.RootElement;
        person.GetProperty("id").GetString().Should().Be(EncryptedPersonId);
        person.GetProperty("partyId").GetGuid().Should().Be(PersonPartyId);
        person.GetProperty("encryptedPartyId").GetString().Should().Be(CanonicalPartyId);
        person.GetProperty("dateOfBirth").GetDateTime().Should().Be(new DateTime(2010, 1, 2, 0, 0, 0, DateTimeKind.Utc));
        person.GetProperty("isMinor").GetBoolean().Should().BeTrue();
    }

    [Fact]
    public async Task PersonDetail_RestrictedReaderGetsNullForRawPartyIdDateOfBirthAndIsMinor()
    {
        using var request = PersonDetailRequest("person-response", "party-people.view");
        request.Headers.Add("X-Test-Restricted-Fields", "PartyId,DateOfBirth,IsMinor");

        using var response = await _client.SendAsync(request);
        var body = await response.Content.ReadAsStringAsync();

        response.StatusCode.Should().Be(HttpStatusCode.OK, body);
        using var json = System.Text.Json.JsonDocument.Parse(body);
        var person = json.RootElement;
        person.GetProperty("partyId").ValueKind.Should().Be(System.Text.Json.JsonValueKind.Null);
        person.GetProperty("dateOfBirth").ValueKind.Should().Be(System.Text.Json.JsonValueKind.Null);
        person.GetProperty("isMinor").ValueKind.Should().Be(System.Text.Json.JsonValueKind.Null);
        person.GetProperty("encryptedPartyId").GetString().Should().Be(CanonicalPartyId);
    }

    [Fact]
    public async Task PersonDetail_ForeignTenantIsNotFound()
    {
        using var request = PersonDetailRequest("foreign-person", "party-people.view");

        using var response = await _client.SendAsync(request);
        var body = await response.Content.ReadAsStringAsync();

        response.StatusCode.Should().Be(HttpStatusCode.NotFound, body);
        using var json = System.Text.Json.JsonDocument.Parse(body);
        json.RootElement.GetProperty("errorCode").GetString().Should().Be(ErrorCodes.NotFound);
    }

    [Fact]
    public async Task CreatePerson_QuotaBusinessErrorUsesValidationHttpStatus()
    {
        using var request = AuthenticatedRequest(
            HttpMethod.Post,
            "/api/v1/Parties/people",
            "parties.create",
            "party-people.create");
        request.Headers.Add("X-Test-Dispatch", "quota-error");
        request.Headers.Add("X-Test-Tenant-Id", Guid.NewGuid().ToString());
        request.Headers.Add("Idempotency-Key", "quota-http-key");
        request.Content = JsonContent.Create(new { fullName = "Mariam" });

        using var response = await _client.SendAsync(request);
        var bodyText = await response.Content.ReadAsStringAsync();

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, bodyText);
        using var body = System.Text.Json.JsonDocument.Parse(bodyText);
        body.RootElement.GetProperty("statusCode").GetInt32().Should().Be(422);
        body.RootElement.GetProperty("errorCode").GetString().Should().Be(ErrorCodes.QuotaExceeded);
    }

    [Fact]
    public async Task GetProfile_ReturnsSafePersonProjectionWithoutSensitiveFacts()
    {
        using var request = AuthenticatedRequest(
            HttpMethod.Get,
            "/api/v1/Parties/opaque-encrypted-party-id/profile",
            "parties.view");
        request.Headers.Add("X-Test-Dispatch", "person-profile");
        request.Headers.Add("X-Test-Tenant-Id", Guid.NewGuid().ToString());

        using var response = await _client.SendAsync(request);
        var body = await response.Content.ReadAsStringAsync();
        response.StatusCode.Should().Be(HttpStatusCode.OK, "response body: {0}", body);
        var json = System.Text.Json.JsonDocument.Parse(body).RootElement;
        json.GetProperty("type").GetString().Should().Be("Person");
        json.GetProperty("displayName").GetString().Should().Be("Mariam");
        json.GetProperty("fullName").GetString().Should().Be("مريم");
        json.TryGetProperty("dateOfBirth", out _).Should().BeFalse();
        json.TryGetProperty("isMinor", out _).Should().BeFalse();
        json.TryGetProperty("partyId", out _).Should().BeFalse();
    }

    private static HttpRequestMessage PersonDetailRequest(string dispatch, params string[] permissions)
    {
        var request = AuthenticatedRequest(
            HttpMethod.Get,
            $"/api/v1/party-people/{EncryptedPersonId}",
            permissions);
        request.Headers.Add("X-Test-Dispatch", dispatch);
        request.Headers.Add("X-Test-Tenant-Id", Guid.NewGuid().ToString());
        return request;
    }

    private static HttpRequestMessage AuthenticatedRequest(
        HttpMethod method,
        string path,
        params string[] permissions)
    {
        var request = new HttpRequestMessage(method, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", "test-access-token");
        request.Headers.Add("X-Test-Authenticated", "true");
        if (method != HttpMethod.Get && method != HttpMethod.Head && method != HttpMethod.Options)
        {
            request.Headers.Add("X-Request-Timestamp", DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString());
            request.Headers.Add("X-Request-Nonce", Guid.NewGuid().ToString());
        }

        if (permissions.Length > 0)
        {
            request.Headers.Add("X-Test-Permissions", string.Join(',', permissions));
        }

        return request;
    }

    public sealed class PartyAuthorizationWebApplicationFactory : WebApplicationFactory<Program>
    {
        internal PartyHttpDispatchState DispatchState { get; } = new();

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Development");
            builder.ConfigureAppConfiguration((_, configuration) =>
                configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["BackgroundJobs:Enabled"] = "false",
                    ["AstraFlow:Diagnostics:FailOnError"] = "false",
                }));
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IHostedService>();
                services.RemoveAll<ISender>();
                services.RemoveAll<IAdminPermissionCache>();

                services.AddSingleton(DispatchState);
                services.AddSingleton<PartyHttpUnusedSender>();
                services.AddScoped<ISender>(sp => sp.GetRequiredService<PartyHttpUnusedSender>());
                services.AddScoped<IAdminPermissionCache, PartyHttpPermissionCache>();

                services.AddAuthentication(options =>
                    {
                        options.DefaultAuthenticateScheme = PartyHttpAuthenticationHandler.SchemeName;
                        options.DefaultChallengeScheme = PartyHttpAuthenticationHandler.SchemeName;
                    })
                    .AddScheme<AuthenticationSchemeOptions, PartyHttpAuthenticationHandler>(
                        PartyHttpAuthenticationHandler.SchemeName,
                        _ => { });
            });
        }
    }

    internal sealed class PartyHttpDispatchState
    {
        public int Calls;
    }

    private sealed class PartyHttpAuthenticationHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        public const string SchemeName = "PartyHttpAuthorizationTest";

        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (Request.Headers["X-Test-Authenticated"] != "true")
            {
                return Task.FromResult(AuthenticateResult.NoResult());
            }

            var claims = new List<Claim>
            {
                new(ClaimTypes.NameIdentifier, "bc0e6c0f-5151-44a5-a05d-9876f0b0b152"),
                new(ClaimTypes.Name, "party-http-test"),
                new("admin", "true"),
            };

            var tenantId = Request.Headers["X-Test-Tenant-Id"].FirstOrDefault();
            if (!string.IsNullOrWhiteSpace(tenantId))
            {
                claims.Add(new Claim("tenantId", tenantId));
            }

            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(
                new ClaimsPrincipal(new ClaimsIdentity(claims, SchemeName)),
                SchemeName)));
        }
    }

    private sealed class PartyHttpPermissionCache(IHttpContextAccessor accessor) : IAdminPermissionCache
    {
        public Task<HashSet<string>> GetPermissionsAsync(Guid adminId, CancellationToken ct = default)
        {
            var raw = accessor.HttpContext?.Request.Headers["X-Test-Permissions"].ToString();
            var permissions = string.IsNullOrWhiteSpace(raw)
                ? []
                : raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            return Task.FromResult(permissions.ToHashSet(StringComparer.Ordinal));
        }

        public Task<IReadOnlyList<string>> GetRolesAsync(Guid adminId, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<string>>([]);

        public Task<IReadOnlyDictionary<string, List<string>>> GetRestrictedFieldsAsync(
            Guid adminId,
            CancellationToken ct = default)
        {
            var raw = accessor.HttpContext?.Request.Headers["X-Test-Restricted-Fields"].ToString();
            var fields = string.IsNullOrWhiteSpace(raw)
                ? []
                : raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            IReadOnlyDictionary<string, List<string>> restrictions = fields.Length == 0
                ? new Dictionary<string, List<string>>()
                : new Dictionary<string, List<string>>
                {
                    ["party-people"] = fields.ToList()
                };
            return Task.FromResult(restrictions);
        }

        public Task<IReadOnlyDictionary<string, string>> GetPermissionScopesAsync(
            Guid adminId,
            CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyDictionary<string, string>>(new Dictionary<string, string>());

        public Task<bool> GetIsSystemProtectedAdminAsync(Guid adminId, CancellationToken ct = default) =>
            Task.FromResult(false);

        public Task<HashSet<string>> GetPlatformOnlyPermissionCodesAsync(CancellationToken ct = default) =>
            Task.FromResult(new HashSet<string>(StringComparer.Ordinal));

        public Task<Guid?> GetDefaultTenantIdAsync(CancellationToken ct = default) =>
            Task.FromResult<Guid?>(null);

        public void PrimeCache(
            Guid adminId,
            IReadOnlyList<string> roles,
            IReadOnlyList<string> permissions,
            IReadOnlyDictionary<string, List<string>>? restrictedFields = null,
            IReadOnlyDictionary<string, string>? permissionScopes = null,
            bool isSystemProtectedAdmin = false)
        {
        }

        public void InvalidateAdmin(Guid adminId) { }
        public void InvalidateByRole(Guid roleId) { }
        public void InvalidateAll() { }
    }

    private sealed class PartyHttpUnusedSender(PartyHttpDispatchState state, IHttpContextAccessor accessor) : ISender
    {
        public Task<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref state.Calls);
            var testDispatch = accessor.HttpContext?.Request.Headers["X-Test-Dispatch"].ToString();
            if (testDispatch == "quota-error" && request is CreatePersonCommand)
            {
                var error = Error.Validation(ErrorCodes.QuotaExceeded, "quota fixture");
                return Task.FromResult((TResponse)(object)Result.Failure<string>(error));
            }

            if (testDispatch == "person-response" && request is GetPartyPersonByIdQuery)
            {
                var personResponse = new PartyPersonResponse(
                    EncryptedPersonId, PersonPartyId, "Mariam", null,
                    new DateTime(2010, 1, 2, 0, 0, 0, DateTimeKind.Utc), true,
                    DateTime.UtcNow, null, "مريم", "مريم", null, null,
                    CanonicalPartyId);
                return Task.FromResult((TResponse)(object)Result.Success(personResponse));
            }

            if (testDispatch == "foreign-person" && request is GetPartyPersonByIdQuery)
            {
                return Task.FromResult((TResponse)(object)Result.Failure<PartyPersonResponse>(
                    Error.NotFound(ErrorCodes.NotFound, "Person was not found.")));
            }

            if (testDispatch == "person-profile" && request is GetPartyProfileByIdQuery)
            {
                var profile = new PartyProfileResponse(
                    "encrypted-canonical-party-id", "Person", "Mariam", "مريم", null);
                return Task.FromResult((TResponse)(object)Result.Success(profile));
            }

            throw new InvalidOperationException("Authorization refusal must prevent mediator dispatch.");
        }

        public Task Send(IRequest request, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("Authorization refusal must prevent mediator dispatch.");

        public Task<object?> Send(object request, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("Authorization refusal must prevent mediator dispatch.");
    }
}
