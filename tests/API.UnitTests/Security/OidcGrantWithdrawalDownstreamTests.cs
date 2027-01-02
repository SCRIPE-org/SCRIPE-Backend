using System.Collections.Immutable;
using System.Security.Claims;
using System.Text.Json;
using API.Controllers;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.RowLevelSecurity;
using Core.Application.Settings;
using Core.Infrastructure.Database;
using Identity.Application.Commands.Account;
using Identity.Application.Commands.Auth;
using Identity.Application.DTOs.Account;
using Identity.Application.Queries.Account;
using Identity.Application.Queries.GetOidcIdentity;
using Identity.Application.Queries.GetOidcPermanentAuthorization;
using Identity.Application.Queries.GetOidcProfileClaims;
using Identity.Application.Queries.OAuthApplication;
using Identity.Application.Services;
using Identity.Domain.Entities;
using Identity.Infrastructure.Persistence;
using Identity.Infrastructure.Services;
using Microsoft.AspNetCore;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Primitives;
using NSubstitute;
using OpenIddict.Abstractions;
using OpenIddict.Server;
using OpenIddict.Server.AspNetCore;
using OpenIddict.Validation;
using OpenIddict.Validation.AspNetCore;

namespace API.UnitTests.Security;

/// <summary>
/// End-to-end security tests for <c>SCRIPE-960</c> covering durable OpenIddict per-user authorization
/// persistence, scope-growth re-consent, dual-principal grant list/withdrawal isolation,
/// PAT/API-key/delegated-token denial, and fail-closed downstream access-token revocation enforcement.
/// </summary>
public sealed class OidcGrantWithdrawalDownstreamTests
{
    [Fact]
    public void OidcGrantConstants_ValidationSchemeAndAuthMethod_MatchesOpenIddictContract()
    {
        OidcGrantConstants
            .ValidationScheme.Should()
            .Be(OpenIddictValidationAspNetCoreDefaults.AuthenticationScheme);
        OidcGrantConstants.DelegatedAuthMethod.Should().Be("oidc_delegated");
    }

    [Fact]
    public async Task UserInfo_ReturnsStrictlyGrantedScopeClaims_AndRejectsNonUserPrincipals()
    {
        await using var harness = await OidcGrantHarness.CreateAsync();
        var userId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();

        var openIdOnly = await harness.CallUserInfoAsync(
            userId,
            "user.scope",
            AccountPrincipalTypes.User,
            isOperationalUser: true,
            tenantId,
            scopes: [OpenIddictConstants.Scopes.OpenId]
        );
        var openIdPayload = openIdOnly
            .Should()
            .BeOfTypeAndWhich<OkObjectResult>()
            .Subject.Value.Should()
            .BeOfTypeAndWhich<Dictionary<string, object>>()
            .Subject;
        openIdPayload.Keys.Should().Equal([OpenIddictConstants.Claims.Subject]);

        var emailProfile = await harness.CallUserInfoAsync(
            userId,
            "user.scope",
            AccountPrincipalTypes.User,
            isOperationalUser: true,
            tenantId,
            scopes:
            [
                OpenIddictConstants.Scopes.OpenId,
                OpenIddictConstants.Scopes.Email,
                OpenIddictConstants.Scopes.Profile,
            ]
        );
        var epPayload = emailProfile
            .Should()
            .BeOfTypeAndWhich<OkObjectResult>()
            .Subject.Value.Should()
            .BeOfTypeAndWhich<Dictionary<string, object>>()
            .Subject;
        epPayload.Should().ContainKey(OpenIddictConstants.Claims.Email);
        epPayload[OpenIddictConstants.Claims.EmailVerified].Should().Be(true);
        epPayload.Should().ContainKey(OpenIddictConstants.Claims.GivenName);
        epPayload.Should().NotContainKey(OpenIddictConstants.Claims.Role);
        epPayload.Should().NotContainKey("tenantId");

        var withRoles = await harness.CallUserInfoAsync(
            userId,
            "user.roles",
            AccountPrincipalTypes.CustomerAccount,
            isOperationalUser: false,
            tenantId,
            scopes: [OpenIddictConstants.Scopes.OpenId, OpenIddictConstants.Scopes.Roles]
        );
        var rolePayload = withRoles
            .Should()
            .BeOfTypeAndWhich<OkObjectResult>()
            .Subject.Value.Should()
            .BeOfTypeAndWhich<Dictionary<string, object>>()
            .Subject;
        rolePayload[OpenIddictConstants.Claims.Role]
            .Should()
            .Be(AccountPrincipalTypes.CustomerAccount);

        var serviceAccount = await harness.CallUserInfoAsync(
            subjectRaw: "service-client",
            "Service",
            principalType: null,
            isOperationalUser: null,
            tenantId: null,
            scopes: [OpenIddictConstants.Scopes.OpenId]
        );
        serviceAccount
            .Should()
            .BeOfTypeAndWhich<ChallengeResult>()
            .Subject.AuthenticationSchemes.Should()
            .Contain(OpenIddictValidationAspNetCoreDefaults.AuthenticationScheme);
    }

    [Fact]
    public async Task Authorize_ScopeGrowthForcesConsent_AndWithdrawalRePrompts_AndRevokesOnlyOwner()
    {
        await using var harness = await OidcGrantHarness.CreateAsync();

        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var userA = await harness.SeedUserAsync(tenantA, "user.a");
        var userB = await harness.SeedUserAsync(tenantA, "user.b");
        var customerC = await harness.SeedCustomerAsync(tenantA, "customer.c");
        var userD = await harness.SeedUserAsync(tenantB, "user.d");
        var appId = await harness.SeedClientAsync("partner-app", "Partner App");

        // 1. First-party trusted app (RequireConsent = false) creates permanent auth with tenantId + principalType
        var grantAResult = await harness.AuthorizeGetAsync(
            userA.Id,
            userA.Username,
            AccountPrincipalTypes.User,
            isOperationalUser: true,
            tenantA,
            "partner-app",
            "openid profile",
            requireConsent: false
        );
        var signInA = grantAResult.Should().BeOfTypeAndWhich<SignInResult>().Subject;
        var authIdA = signInA.Principal.GetAuthorizationId();
        authIdA.Should().NotBeNullOrWhiteSpace();

        // Scope-growth beyond existing permanent authorization MUST force fresh consent even when RequireConsent=false
        var expandedGet = await harness.AuthorizeGetAsync(
            userA.Id,
            userA.Username,
            AccountPrincipalTypes.User,
            isOperationalUser: true,
            tenantA,
            "partner-app",
            "openid profile email",
            requireConsent: false
        );
        var redirectExpanded = expandedGet.Should().BeOfTypeAndWhich<RedirectResult>().Subject;
        redirectExpanded.Url.Should().Contain("/authorize?");
        redirectExpanded.Url.Should().Contain("consent_ticket=");

        // POST for expanded scopes WITHOUT a valid consent_ticket MUST be forbidden
        var expandedPostNoTicket = await harness.AuthorizePostAsync(
            userA.Id,
            userA.Username,
            AccountPrincipalTypes.User,
            isOperationalUser: true,
            tenantA,
            "partner-app",
            "openid profile email",
            requireConsent: false,
            consentTicket: string.Empty
        );
        expandedPostNoTicket
            .Should()
            .BeOfTypeAndWhich<ForbidResult>()
            .Subject.AuthenticationSchemes.Should()
            .Contain("OidcSession");

        // POST for expanded scopes WITH valid consent_ticket upgrades the authorization cleanly
        var expandedTicket = harness.ExtractQueryParameter(redirectExpanded.Url, "consent_ticket");
        var expandedPostApproved = await harness.AuthorizePostAsync(
            userA.Id,
            userA.Username,
            AccountPrincipalTypes.User,
            isOperationalUser: true,
            tenantA,
            "partner-app",
            "openid profile email",
            requireConsent: false,
            consentTicket: expandedTicket
        );
        var signInAExpanded = expandedPostApproved.Should().BeOfTypeAndWhich<SignInResult>().Subject;
        signInAExpanded.Principal.GetAuthorizationId().Should().Be(authIdA);

        // 2. Seed permanent grants + linked tokens for User B, CustomerAccount C (same tenant!), User D (other tenant),
        //    plus one malformed legacy grant lacking principalType/tenantId properties.
        var authIdB = await harness.AuthorizeAndRecordTokenAsync(
            userB.Id,
            userB.Username,
            AccountPrincipalTypes.User,
            isOperationalUser: true,
            tenantA,
            "partner-app",
            "openid profile",
            requireConsent: false
        );
        var authIdC = await harness.AuthorizeAndRecordTokenAsync(
            customerC.Id,
            customerC.Username,
            AccountPrincipalTypes.CustomerAccount,
            isOperationalUser: false,
            tenantA,
            "partner-app",
            "openid profile",
            requireConsent: false
        );
        var authIdD = await harness.AuthorizeAndRecordTokenAsync(
            userD.Id,
            userD.Username,
            AccountPrincipalTypes.User,
            isOperationalUser: true,
            tenantB,
            "partner-app",
            "openid profile",
            requireConsent: false
        );
        var legacyUnboundAuthId = await harness.SeedMalformedAuthorizationWithoutOwnershipAsync(
            appId,
            userA.Id
        );
        await harness.SeedLinkedTokenAsync(appId, authIdA!, userA.Id);

        // 3. Listing is strictly isolated by Subject + PrincipalType + TenantId
        var listA = await harness.ListGrantsAsync(
            userA.Id,
            isOperationalUser: true,
            tenantA
        );
        listA.IsSuccess.Should().BeTrue();
        listA.Value!.Select(g => g.AuthorizationId).Should().Equal([authIdA!]);
        listA.Value![0].Scopes.Should().Equal(["email", "openid", "profile"]);
        listA.Value![0].AuthorizationId.Should().NotBe(legacyUnboundAuthId);

        var listC = await harness.ListGrantsAsync(
            customerC.Id,
            isOperationalUser: false,
            tenantA
        );
        listC.IsSuccess.Should().BeTrue();
        listC.Value!.Select(g => g.AuthorizationId).Should().Equal([authIdC!]);

        // 4. Cross-user, cross-principal, cross-tenant, and malformed-ownership withdrawals all return 404
        (
            await harness.WithdrawAsync(userA.Id, true, tenantA, authIdB)
        )
            .Error.Type.Should()
            .Be(ErrorType.NotFound);
        (
            await harness.WithdrawAsync(userA.Id, true, tenantA, authIdC)
        )
            .Error.Type.Should()
            .Be(ErrorType.NotFound);
        (
            await harness.WithdrawAsync(userA.Id, true, tenantA, authIdD)
        )
            .Error.Type.Should()
            .Be(ErrorType.NotFound);
        (
            await harness.WithdrawAsync(userA.Id, true, tenantA, legacyUnboundAuthId)
        )
            .Error.Type.Should()
            .Be(ErrorType.NotFound);
        (
            await harness.WithdrawAsync(customerC.Id, false, tenantA, authIdA!)
        )
            .Error.Type.Should()
            .Be(ErrorType.NotFound);

        // 5. Before withdrawal: User A, User B, and CustomerAccount C tokens all validate cleanly downstream
        var userATokenCtx = await harness.ValidateDownstreamTokenAsync(
            userA.Id,
            userA.Username,
            AccountPrincipalTypes.User,
            isOperationalUser: true,
            tenantA,
            authIdA!
        );
        userATokenCtx.IsRejected.Should().BeFalse();
        userATokenCtx
            .AccessTokenPrincipal!.FindFirst(ClaimTypes.NameIdentifier)
            ?.Value.Should()
            .Be(userA.Id.ToString("D"));
        userATokenCtx
            .AccessTokenPrincipal!.FindFirst("auth_method")
            ?.Value.Should()
            .Be(OidcGrantConstants.DelegatedAuthMethod);

        var userBTokenBefore = await harness.ValidateDownstreamTokenAsync(
            userB.Id,
            userB.Username,
            AccountPrincipalTypes.User,
            isOperationalUser: true,
            tenantA,
            authIdB
        );
        userBTokenBefore.IsRejected.Should().BeFalse();

        // 6. User A withdraws authIdA -> revoked in store + linked token revoked + cache stamp set + audit logged
        var withdrawA = await harness.WithdrawAsync(userA.Id, true, tenantA, authIdA!);
        withdrawA.IsSuccess.Should().BeTrue();
        harness.RevocationStampExists(authIdA!).Should().BeTrue();
        (await harness.GetLinkedTokenStatusesAsync(authIdA!))
            .Should()
            .OnlyContain(s => s == OpenIddictConstants.Statuses.Revoked);
        await harness
            .AuditService.Received(1)
            .LogSecurityEventAsync(
                "Account.OAuthAuthorizationWithdrawn",
                Arg.Is<string>(s => s.Contains(authIdA!) && s.Contains(userA.Id.ToString("D"))),
                Arg.Any<CancellationToken>()
            );

        // Withdrawing again returns 404 (no longer active)
        (
            await harness.WithdrawAsync(userA.Id, true, tenantA, authIdA!)
        )
            .Error.Type.Should()
            .Be(ErrorType.NotFound);

        // 7. Downstream enforcement: User A token -> rejected (401); User B + CustomerAccount C -> still allowed (200)
        var userATokenAfter = await harness.ValidateDownstreamTokenAsync(
            userA.Id,
            userA.Username,
            AccountPrincipalTypes.User,
            isOperationalUser: true,
            tenantA,
            authIdA!
        );
        userATokenAfter.IsRejected.Should().BeTrue();
        userATokenAfter.Error.Should().Be(OpenIddictConstants.Errors.InvalidToken);

        var userBTokenAfter = await harness.ValidateDownstreamTokenAsync(
            userB.Id,
            userB.Username,
            AccountPrincipalTypes.User,
            isOperationalUser: true,
            tenantA,
            authIdB
        );
        userBTokenAfter.IsRejected.Should().BeFalse();

        var customerCTokenAfter = await harness.ValidateDownstreamTokenAsync(
            customerC.Id,
            customerC.Username,
            AccountPrincipalTypes.CustomerAccount,
            isOperationalUser: false,
            tenantA,
            authIdC
        );
        customerCTokenAfter.IsRejected.Should().BeFalse();

        // 8. CustomerAccount C withdraws own grant -> C rejected, B still allowed
        var withdrawC = await harness.WithdrawAsync(customerC.Id, false, tenantA, authIdC);
        withdrawC.IsSuccess.Should().BeTrue();

        var customerCTokenRevoked = await harness.ValidateDownstreamTokenAsync(
            customerC.Id,
            customerC.Username,
            AccountPrincipalTypes.CustomerAccount,
            isOperationalUser: false,
            tenantA,
            authIdC
        );
        customerCTokenRevoked.IsRejected.Should().BeTrue();

        var userBTokenStillAllowed = await harness.ValidateDownstreamTokenAsync(
            userB.Id,
            userB.Username,
            AccountPrincipalTypes.User,
            isOperationalUser: true,
            tenantA,
            authIdB
        );
        userBTokenStillAllowed.IsRejected.Should().BeFalse();

        // 9. Re-authorizing after withdrawal on RequireConsent=true app MUST prompt for consent again
        var reAuthGet = await harness.AuthorizeGetAsync(
            userA.Id,
            userA.Username,
            AccountPrincipalTypes.User,
            isOperationalUser: true,
            tenantA,
            "partner-app",
            "openid profile",
            requireConsent: true
        );
        reAuthGet
            .Should()
            .BeOfTypeAndWhich<RedirectResult>()
            .Subject.Url.Should()
            .Contain("consent_ticket=");
    }

    [Fact]
    public async Task DownstreamValidation_FailsClosedOnMissingAuthorizationId_AndCacheOutage()
    {
        await using var harness = await OidcGrantHarness.CreateAsync();

        var tenantId = Guid.NewGuid();
        var user = await harness.SeedUserAsync(tenantId, "user.failclosed");
        var authId = await harness.AuthorizeAndRecordTokenAsync(
            user.Id,
            user.Username,
            AccountPrincipalTypes.User,
            isOperationalUser: true,
            tenantId,
            await harness.SeedClientAndGetClientIdAsync("client-fc", "Client FC"),
            "openid",
            requireConsent: false
        );

        // Missing oi_au_id on user token -> fail closed
        var missingAuthCtx = await harness.ValidateDownstreamTokenAsync(
            user.Id,
            user.Username,
            AccountPrincipalTypes.User,
            isOperationalUser: true,
            tenantId,
            authorizationId: null
        );
        missingAuthCtx.IsRejected.Should().BeTrue();
        missingAuthCtx.Error.Should().Be(OpenIddictConstants.Errors.InvalidToken);

        // Missing oi_au_id AND missing principal_type, with operational_user="true" -> fail closed
        var operationalOnlyClaims = new ClaimsPrincipal(
            new ClaimsIdentity(
                [
                    new Claim(OpenIddictConstants.Claims.Subject, user.Id.ToString("D")),
                    new Claim("operational_user", "true"),
                ],
                "OpenIddict"
            )
        );
        var operationalOnlyCtx = await harness.ValidateDownstreamPrincipalAsync(operationalOnlyClaims);
        operationalOnlyCtx.IsRejected.Should().BeTrue();
        operationalOnlyCtx.Error.Should().Be(OpenIddictConstants.Errors.InvalidToken);

        // Cache outage during validation -> fail closed
        harness.ThrowOnCacheRead = true;
        var cacheOutageCtx = await harness.ValidateDownstreamTokenAsync(
            user.Id,
            user.Username,
            AccountPrincipalTypes.User,
            isOperationalUser: true,
            tenantId,
            authId
        );
        cacheOutageCtx.IsRejected.Should().BeTrue();
        cacheOutageCtx.Error.Should().Be(OpenIddictConstants.Errors.InvalidToken);
    }

    [Fact]
    public async Task WithdrawAppAuthorization_ReturnsServiceUnavailable_WhenCacheStampWriteFails()
    {
        await using var harness = await OidcGrantHarness.CreateAsync();

        var tenantId = Guid.NewGuid();
        var user = await harness.SeedUserAsync(tenantId, "user.cachewrite");
        var clientId = await harness.SeedClientAndGetClientIdAsync("client-cw", "Client CW");
        var authId = await harness.AuthorizeAndRecordTokenAsync(
            user.Id,
            user.Username,
            AccountPrincipalTypes.User,
            isOperationalUser: true,
            tenantId,
            clientId,
            "openid",
            requireConsent: false
        );

        harness.ThrowOnCacheWrite = true;
        var result = await harness.WithdrawAsync(user.Id, true, tenantId, authId);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.ServiceUnavailable);
        await harness
            .AuditService.DidNotReceive()
            .LogSecurityEventAsync(
                "Account.OAuthAuthorizationWithdrawn",
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Theory]
    [InlineData("auth_method", "pat")]
    [InlineData("auth_method", "api_key")]
    [InlineData("auth_method", "oidc_delegated")]
    [InlineData("oi_au_id", "delegated-auth-123")]
    public async Task AppGrantControllers_RejectPat_ApiKey_AndDelegatedOAuthTokens_With403ErrorResponse(
        string claimType,
        string claimValue
    )
    {
        var sender = Substitute.For<ISender>();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(Guid.NewGuid());
        currentUser.TenantId.Returns(Guid.NewGuid());

        var userHttp = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(
                new ClaimsIdentity(
                    [
                        new Claim(ClaimTypes.NameIdentifier, currentUser.Id!.Value.ToString("D")),
                        new Claim(AccountPrincipalTypes.ClaimName, AccountPrincipalTypes.User),
                        new Claim("operational_user", "true"),
                        new Claim(claimType, claimValue),
                    ],
                    "Bearer"
                )
            ),
        };
        var accountController = new AccountController(sender, currentUser)
        {
            ControllerContext = new ControllerContext { HttpContext = userHttp },
        };

        var userGet = (await accountController.GetAppGrants(CancellationToken.None))
            .Should()
            .BeOfTypeAndWhich<ObjectResult>()
            .Subject;
        userGet.StatusCode.Should().Be(StatusCodes.Status403Forbidden);
        userGet.Value.Should().BeOfType<ErrorResponse>();

        var userDel = (await accountController.WithdrawAppGrant("auth-1", CancellationToken.None))
            .Should()
            .BeOfTypeAndWhich<ObjectResult>()
            .Subject;
        userDel.StatusCode.Should().Be(StatusCodes.Status403Forbidden);
        userDel.Value.Should().BeOfType<ErrorResponse>();

        var customerHttp = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(
                new ClaimsIdentity(
                    [
                        new Claim(ClaimTypes.NameIdentifier, currentUser.Id!.Value.ToString("D")),
                        new Claim(
                            AccountPrincipalTypes.ClaimName,
                            AccountPrincipalTypes.CustomerAccount
                        ),
                        new Claim("operational_user", "false"),
                        new Claim("tenantId", currentUser.TenantId!.Value.ToString("D")),
                        new Claim(claimType, claimValue),
                    ],
                    "Bearer"
                )
            ),
        };
        var customerController = new CustomerAccountsController(
            sender,
            Substitute.For<IIdEncryptionService>()
        )
        {
            ControllerContext = new ControllerContext { HttpContext = customerHttp },
        };

        var custGet = (await customerController.GetCurrentAppGrants(CancellationToken.None))
            .Should()
            .BeOfTypeAndWhich<ObjectResult>()
            .Subject;
        custGet.StatusCode.Should().Be(StatusCodes.Status403Forbidden);
        custGet.Value.Should().BeOfType<ErrorResponse>();

        var custDel = (
            await customerController.WithdrawCurrentAppGrant("auth-1", CancellationToken.None)
        )
            .Should()
            .BeOfTypeAndWhich<ObjectResult>()
            .Subject;
        custDel.StatusCode.Should().Be(StatusCodes.Status403Forbidden);
        custDel.Value.Should().BeOfType<ErrorResponse>();

        await sender.DidNotReceiveWithAnyArgs().Send(default(IRequest<Result>)!, default);
    }

    private sealed class OidcGrantHarness : IAsyncDisposable
    {
        private readonly ServiceProvider _sp;
        private readonly IDataProtectionProvider _dataProtection;
        private readonly IOpenIddictApplicationManager _appManager;
        private readonly IOpenIddictAuthorizationManager _authManager;
        private readonly IOpenIddictTokenManager _tokenManager;
        private readonly TestIdentityDbContext _db;
        private readonly FakeCacheService _cache;
        private readonly IConfiguration _config;

        public IAuditService AuditService { get; } = Substitute.For<IAuditService>();
        public bool ThrowOnCacheRead
        {
            get => _cache.ThrowOnRead;
            set => _cache.ThrowOnRead = value;
        }
        public bool ThrowOnCacheWrite
        {
            get => _cache.ThrowOnWrite;
            set => _cache.ThrowOnWrite = value;
        }

        private OidcGrantHarness(
            ServiceProvider sp,
            IDataProtectionProvider dataProtection,
            FakeCacheService cache,
            IConfiguration config
        )
        {
            _sp = sp;
            _dataProtection = dataProtection;
            _cache = cache;
            _config = config;
            _db = sp.GetRequiredService<TestIdentityDbContext>();
            _appManager = sp.GetRequiredService<IOpenIddictApplicationManager>();
            _authManager = sp.GetRequiredService<IOpenIddictAuthorizationManager>();
            _tokenManager = sp.GetRequiredService<IOpenIddictTokenManager>();
        }

        public static Task<OidcGrantHarness> CreateAsync()
        {
            var services = new ServiceCollection();
            var dbName = $"oidc-grants-{Guid.NewGuid():N}";
            services.AddLogging();
            services.AddDbContext<TestIdentityDbContext>(options =>
                options
                    .UseInMemoryDatabase(dbName)
                    .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            );
            services.AddScoped<IdentityDbContext>(sp => sp.GetRequiredService<TestIdentityDbContext>());
            services.AddSingleton(new DatabaseOptions { Provider = "InMemory" });

            services
                .AddOpenIddict()
                .AddCore(options =>
                    options.UseEntityFrameworkCore().UseDbContext<TestIdentityDbContext>()
                );

            var dataProtection = new EphemeralDataProtectionProvider();
            var cache = new FakeCacheService();
            var config = new ConfigurationBuilder()
                .AddInMemoryCollection(
                    new Dictionary<string, string?>
                    {
                        ["OpenIddict:FrontendBaseUrl"] = "http://localhost:3000",
                    }
                )
                .Build();

            var sp = services.BuildServiceProvider();
            return Task.FromResult(new OidcGrantHarness(sp, dataProtection, cache, config));
        }

        public async Task<User> SeedUserAsync(Guid tenantId, string username)
        {
            await EnsureTenantAsync(tenantId);
            var user = new User
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                Username = username,
                Email = $"{username}@scripe.test",
                PasswordHash = "hash",
                IsActive = true,
                IsAccountActivated = true,
            };
            _db.Users.Add(user);
            await _db.SaveChangesAsync();
            return user;
        }

        public async Task<CustomerAccount> SeedCustomerAsync(Guid tenantId, string username)
        {
            await EnsureTenantAsync(tenantId);
            var customer = new CustomerAccount
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                Username = username,
                Email = $"{username}@scripe.test",
                PasswordHash = "hash",
                FirstName = "Cust",
                LastName = "User",
                IsActive = true,
                IsAccountActivated = true,
            };
            _db.CustomerAccounts.Add(customer);
            await _db.SaveChangesAsync();
            return customer;
        }

        private async Task EnsureTenantAsync(Guid tenantId)
        {
            if (await _db.Tenants.AnyAsync(t => t.Id == tenantId))
                return;

            _db.Tenants.Add(
                new Tenant
                {
                    Id = tenantId,
                    Name = $"Tenant-{tenantId:N}"[..16],
                    Code = $"t-{tenantId:N}"[..16],
                    IsActive = true,
                    IsSuspended = false,
                }
            );
            await _db.SaveChangesAsync();
        }

        public async Task<string> SeedClientAsync(string clientId, string displayName)
        {
            var app = await _appManager.CreateAsync(
                new OpenIddictApplicationDescriptor
                {
                    ClientId = clientId,
                    DisplayName = displayName,
                }
            );
            return (await _appManager.GetIdAsync(app))!;
        }

        public async Task<string> SeedClientAndGetClientIdAsync(string clientId, string displayName)
        {
            await SeedClientAsync(clientId, displayName);
            return clientId;
        }

        public async Task<string> SeedMalformedAuthorizationWithoutOwnershipAsync(
            string openIddictAppId,
            Guid subjectId
        )
        {
            var descriptor = new OpenIddictAuthorizationDescriptor
            {
                ApplicationId = openIddictAppId,
                Subject = subjectId.ToString("D"),
                Status = OpenIddictConstants.Statuses.Valid,
                Type = OpenIddictConstants.AuthorizationTypes.Permanent,
            };
            descriptor.Scopes.Add("openid");
            var created = await _authManager.CreateAsync(descriptor);
            return (await _authManager.GetIdAsync(created))!;
        }

        public async Task SeedLinkedTokenAsync(
            string openIddictAppId,
            string authorizationId,
            Guid subjectId
        )
        {
            await _tokenManager.CreateAsync(
                new OpenIddictTokenDescriptor
                {
                    ApplicationId = openIddictAppId,
                    AuthorizationId = authorizationId,
                    Subject = subjectId.ToString("D"),
                    Type = OpenIddictConstants.TokenTypeHints.AccessToken,
                    Status = OpenIddictConstants.Statuses.Valid,
                    CreationDate = DateTimeOffset.UtcNow,
                    ExpirationDate = DateTimeOffset.UtcNow.AddHours(1),
                    ReferenceId = $"ref-{Guid.NewGuid():N}",
                }
            );
        }

        public async Task<IReadOnlyList<string>> GetLinkedTokenStatusesAsync(string authorizationId)
        {
            var statuses = new List<string>();
            await foreach (var token in _tokenManager.FindByAuthorizationIdAsync(authorizationId))
            {
                statuses.Add(await _tokenManager.GetStatusAsync(token) ?? string.Empty);
            }
            return statuses;
        }

        public async Task<IActionResult> AuthorizeGetAsync(
            Guid subjectId,
            string username,
            string principalType,
            bool isOperationalUser,
            Guid tenantId,
            string clientId,
            string scope,
            bool requireConsent
        )
        {
            var controller = CreateAuthorizeController(
                subjectId,
                username,
                principalType,
                isOperationalUser,
                tenantId,
                clientId,
                scope,
                requireConsent,
                HttpMethods.Get,
                formValues: null
            );
            return await controller.Authorize();
        }

        public async Task<IActionResult> AuthorizePostAsync(
            Guid subjectId,
            string username,
            string principalType,
            bool isOperationalUser,
            Guid tenantId,
            string clientId,
            string scope,
            bool requireConsent,
            string consentTicket
        )
        {
            var form = new Dictionary<string, StringValues>
            {
                ["consent_ticket"] = consentTicket,
            };
            var controller = CreateAuthorizeController(
                subjectId,
                username,
                principalType,
                isOperationalUser,
                tenantId,
                clientId,
                scope,
                requireConsent,
                HttpMethods.Post,
                form
            );
            return await controller.Authorize();
        }

        public async Task<string> AuthorizeAndRecordTokenAsync(
            Guid subjectId,
            string username,
            string principalType,
            bool isOperationalUser,
            Guid tenantId,
            string clientId,
            string scope,
            bool requireConsent
        )
        {
            var result = await AuthorizeGetAsync(
                subjectId,
                username,
                principalType,
                isOperationalUser,
                tenantId,
                clientId,
                scope,
                requireConsent
            );
            var signIn = result.Should().BeOfTypeAndWhich<SignInResult>().Subject;
            var authId = signIn.Principal.GetAuthorizationId()!;
            var app = await _appManager.FindByClientIdAsync(clientId);
            var appId = (await _appManager.GetIdAsync(app!))!;
            await SeedLinkedTokenAsync(appId, authId, subjectId);
            return authId;
        }

        public async Task<Result<IReadOnlyList<AccountAppAuthorizationDto>>> ListGrantsAsync(
            Guid subjectId,
            bool isOperationalUser,
            Guid tenantId
        )
        {
            var currentUser = CreateCurrentUser(subjectId, isOperationalUser, tenantId);
            var handler = new GetAccountAppAuthorizationsQueryHandler(
                currentUser,
                _authManager,
                _appManager
            );
            return await handler.Handle(new GetAccountAppAuthorizationsQuery(), CancellationToken.None);
        }

        public async Task<Result> WithdrawAsync(
            Guid subjectId,
            bool isOperationalUser,
            Guid tenantId,
            string authorizationId
        )
        {
            var currentUser = CreateCurrentUser(subjectId, isOperationalUser, tenantId);
            var uow = new IdentityUnitOfWork(_db);
            var handler = new WithdrawAccountAppAuthorizationCommandHandler(
                currentUser,
                _authManager,
                _tokenManager,
                _appManager,
                uow,
                _cache,
                AuditService,
                NullLogger<WithdrawAccountAppAuthorizationCommandHandler>.Instance
            );
            return await handler.Handle(
                new WithdrawAccountAppAuthorizationCommand(authorizationId),
                CancellationToken.None
            );
        }

        public async Task<OpenIddictValidationEvents.ProcessAuthenticationContext> ValidateDownstreamTokenAsync(
            Guid subjectId,
            string username,
            string principalType,
            bool isOperationalUser,
            Guid tenantId,
            string? authorizationId
        )
        {
            var claims = new List<Claim>
            {
                new(OpenIddictConstants.Claims.Subject, subjectId.ToString("D")),
                new(OpenIddictConstants.Claims.Name, username),
                new(AccountPrincipalTypes.ClaimName, principalType),
                new("operational_user", isOperationalUser ? "true" : "false"),
                new("tenantId", tenantId.ToString("D")),
            };
            var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, "OpenIddict"));
            if (!string.IsNullOrWhiteSpace(authorizationId))
                principal.SetAuthorizationId(authorizationId);

            return await ValidateDownstreamPrincipalAsync(principal);
        }

        public async Task<OpenIddictValidationEvents.ProcessAuthenticationContext> ValidateDownstreamPrincipalAsync(
            ClaimsPrincipal principal
        )
        {
            var transaction = new OpenIddictValidationTransaction();
            var context = new OpenIddictValidationEvents.ProcessAuthenticationContext(transaction)
            {
                AccessTokenPrincipal = principal,
            };

            var handler = new OpenIddictAuthorizationValidationHandler(
                _authManager,
                _cache,
                _db,
                NullLogger<OpenIddictAuthorizationValidationHandler>.Instance
            );
            await handler.HandleAsync(context);
            return context;
        }

        public Task<IActionResult> CallUserInfoAsync(
            Guid subjectId,
            string username,
            string principalType,
            bool isOperationalUser,
            Guid tenantId,
            IEnumerable<string> scopes
        ) =>
            CallUserInfoAsync(
                subjectId.ToString("D"),
                username,
                principalType,
                isOperationalUser,
                tenantId,
                scopes
            );

        public async Task<IActionResult> CallUserInfoAsync(
            string subjectRaw,
            string username,
            string? principalType,
            bool? isOperationalUser,
            Guid? tenantId,
            IEnumerable<string> scopes
        )
        {
            var mediator = Substitute.For<ISender>();
            mediator
                .Send(Arg.Any<GetOidcProfileClaimsQuery>(), Arg.Any<CancellationToken>())
                .Returns(
                    Result.Success(
                        new OidcProfileDto(
                            $"{username}@scripe.test",
                            "Test",
                            "User",
                            null,
                            null,
                            true
                        )
                    )
                );

            var claims = new List<Claim>
            {
                new(OpenIddictConstants.Claims.Subject, subjectRaw),
                new(OpenIddictConstants.Claims.Name, username),
                new("auth_method", OidcGrantConstants.DelegatedAuthMethod),
            };
            if (!string.IsNullOrEmpty(principalType))
                claims.Add(new Claim(AccountPrincipalTypes.ClaimName, principalType));
            if (isOperationalUser.HasValue)
                claims.Add(
                    new Claim("operational_user", isOperationalUser.Value ? "true" : "false")
                );
            if (tenantId.HasValue)
                claims.Add(new Claim("tenantId", tenantId.Value.ToString("D")));

            var principal = new ClaimsPrincipal(
                new ClaimsIdentity(claims, OidcGrantConstants.ValidationScheme)
            );
            principal.SetScopes(scopes);

            var controller = new OidcServerController(
                _appManager,
                _config,
                _dataProtection,
                NullLogger<OidcServerController>.Instance,
                mediator
            )
            {
                ControllerContext = new ControllerContext
                {
                    HttpContext = new DefaultHttpContext { User = principal },
                },
            };

            return await controller.UserInfo();
        }

        public bool RevocationStampExists(string authorizationId) =>
            _cache.ContainsKey(OidcGrantConstants.RevokedAuthorizationCacheKey(authorizationId));

        public string ExtractQueryParameter(string? url, string name)
        {
            url.Should().NotBeNullOrWhiteSpace();
            var uri = new Uri(url!);
            var parsed = Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(uri.Query);
            return parsed[name].ToString();
        }

        private OidcServerController CreateAuthorizeController(
            Guid subjectId,
            string username,
            string principalType,
            bool isOperationalUser,
            Guid tenantId,
            string clientId,
            string scope,
            bool requireConsent,
            string method,
            Dictionary<string, StringValues>? formValues
        )
        {
            var mediator = Substitute.For<ISender>();
            mediator
                .Send(Arg.Any<GetOidcIdentityQuery>(), Arg.Any<CancellationToken>())
                .Returns(
                    Result.Success(
                        new OidcIdentityDto(subjectId, username, isOperationalUser, tenantId)
                    )
                );
            mediator
                .Send(Arg.Any<GetOAuthApplicationByClientIdQuery>(), Arg.Any<CancellationToken>())
                .Returns(
                    Result.Success(
                        new OAuthApplication
                        {
                            Id = Guid.NewGuid(),
                            ClientId = clientId,
                            DisplayName = "Partner App",
                            TenantId = tenantId,
                            RequireConsent = requireConsent,
                            IsActive = true,
                        }
                    )
                );
            mediator
                .Send(Arg.Any<GetOidcProfileClaimsQuery>(), Arg.Any<CancellationToken>())
                .Returns(
                    Result.Success(
                        new OidcProfileDto(
                            $"{username}@scripe.test",
                            "Test",
                            "User",
                            null,
                            null,
                            true
                        )
                    )
                );

            var sessionPrincipal = new ClaimsPrincipal(
                new ClaimsIdentity(
                    [
                        new Claim(ClaimTypes.NameIdentifier, subjectId.ToString("D")),
                        new Claim(ClaimTypes.Name, username),
                        new Claim(AccountPrincipalTypes.ClaimName, principalType),
                        new Claim("operational_user", isOperationalUser ? "true" : "false"),
                        new Claim("tenantId", tenantId.ToString("D")),
                    ],
                    "OidcSession"
                )
            );

            var authService = Substitute.For<IAuthenticationService>();
            authService
                .AuthenticateAsync(Arg.Any<HttpContext>(), "OidcSession")
                .Returns(
                    AuthenticateResult.Success(
                        new AuthenticationTicket(sessionPrincipal, "OidcSession")
                    )
                );

            var statusHandler = new GetOidcPermanentAuthorizationQueryHandler(_authManager);
            var ensureHandler = new EnsureOidcPermanentAuthorizationCommandHandler(_authManager);
            mediator
                .Send(Arg.Any<GetOidcPermanentAuthorizationQuery>(), Arg.Any<CancellationToken>())
                .Returns(callInfo =>
                    statusHandler.Handle(
                        callInfo.Arg<GetOidcPermanentAuthorizationQuery>(),
                        callInfo.Arg<CancellationToken>()
                    )
                );
            mediator
                .Send(Arg.Any<EnsureOidcPermanentAuthorizationCommand>(), Arg.Any<CancellationToken>())
                .Returns(callInfo =>
                    ensureHandler.Handle(
                        callInfo.Arg<EnsureOidcPermanentAuthorizationCommand>(),
                        callInfo.Arg<CancellationToken>()
                    )
                );

            var reqServices = new ServiceCollection();
            reqServices.AddSingleton(authService);
            var httpContext = new DefaultHttpContext
            {
                RequestServices = reqServices.BuildServiceProvider(),
            };
            httpContext.Request.Method = method;
            httpContext.Request.Headers.Cookie = "scr_refresh_token=rt-valid";
            if (formValues is not null)
            {
                httpContext.Request.ContentType = "application/x-www-form-urlencoded";
                httpContext.Request.Form = new FormCollection(formValues);
            }

            httpContext.Features.Set(
                new OpenIddictServerAspNetCoreFeature
                {
                    Transaction = new OpenIddictServerTransaction
                    {
                        Request = new OpenIddictRequest
                        {
                            ClientId = clientId,
                            Scope = scope,
                            RedirectUri = "https://partner.example.com/callback",
                            ResponseType = OpenIddictConstants.ResponseTypes.Code,
                        },
                    },
                }
            );

            return new OidcServerController(
                _appManager,
                _config,
                _dataProtection,
                NullLogger<OidcServerController>.Instance,
                mediator
            )
            {
                ControllerContext = new ControllerContext { HttpContext = httpContext },
            };
        }

        private static ICurrentUser CreateCurrentUser(
            Guid subjectId,
            bool isOperationalUser,
            Guid tenantId
        )
        {
            var currentUser = Substitute.For<ICurrentUser>();
            currentUser.Id.Returns(subjectId);
            currentUser.IsAuthenticated.Returns(true);
            currentUser.IsOperationalUser.Returns(isOperationalUser);
            currentUser.ClaimTenantId.Returns(tenantId);
            currentUser.TenantId.Returns(tenantId);
            return currentUser;
        }

        public ValueTask DisposeAsync() => _sp.DisposeAsync();
    }

    private sealed class TestIdentityDbContext(
        DbContextOptions options,
        DatabaseOptions databaseOptions
    ) : IdentityDbContext(options, databaseOptions);

    private sealed class FakeCacheService : ICacheService
    {
        private readonly Dictionary<string, object> _store = new(StringComparer.Ordinal);
        public bool ThrowOnRead { get; set; }
        public bool ThrowOnWrite { get; set; }

        public bool ContainsKey(string key) => _store.ContainsKey(key);

        public Task<T?> GetAsync<T>(string key, CancellationToken ct = default)
            where T : class
        {
            if (ThrowOnRead)
                throw new InvalidOperationException("Simulated cache read outage.");
            return Task.FromResult(_store.TryGetValue(key, out var val) ? val as T : null);
        }

        public Task SetAsync<T>(
            string key,
            T value,
            TimeSpan? expiration = null,
            CancellationToken ct = default
        )
            where T : class
        {
            if (ThrowOnWrite)
                throw new InvalidOperationException("Simulated cache write outage.");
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
            if (ThrowOnWrite)
                throw new InvalidOperationException("Simulated cache write outage.");
            return Task.FromResult(_store.TryAdd(key, value));
        }

        public Task<long> SetMaxAsync(
            string key,
            long value,
            TimeSpan? expiration = null,
            CancellationToken ct = default
        ) => throw new NotSupportedException();

        public Task<long?> GetLongAsync(string key, CancellationToken ct = default) =>
            throw new NotSupportedException();

        public Task RemoveAsync(string key, CancellationToken ct = default)
        {
            _store.Remove(key);
            return Task.CompletedTask;
        }

        public Task RemoveByPrefixAsync(string prefix, CancellationToken ct = default)
        {
            foreach (var k in _store.Keys.Where(k => k.StartsWith(prefix, StringComparison.Ordinal)).ToList())
                _store.Remove(k);
            return Task.CompletedTask;
        }

        public Task<bool> ExistsAsync(string key, CancellationToken ct = default)
        {
            if (ThrowOnRead)
                throw new InvalidOperationException("Simulated cache read outage.");
            return Task.FromResult(_store.ContainsKey(key));
        }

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
}
