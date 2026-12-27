using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text.Json;
using AstraFlow.Assertions;
using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.Constants;
using Core.Application.Localization;
using Core.Infrastructure;
using Core.Infrastructure.Database;
using Core.Infrastructure.Services;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Auth;
using Identity.Application.DTOs.User;
using Identity.Application.Options;
using Identity.Application.Services;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Persistence;
using Identity.Infrastructure.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using TestCommon.Authorization;

namespace Identity.Application.Tests.Auth;

/// <summary>
/// Negative security regression tests enforcing P02 session/principal cutover invariants
/// (<c>VETO-1</c> through <c>VETO-10</c>): strict family discriminators, fail-closed missing
/// claims/principals, same-GUID cache isolation, and mandatory <c>iat</c>/<c>jti</c> revocation.
/// </summary>
public sealed class SessionCutoverSecurityTests
{
    private static ILocalizer CreateLocalizer()
    {
        var l = Substitute.For<ILocalizer>();
        l[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        l.NotFound(Arg.Any<string>()).Returns(ci => $"not-found:{ci.Arg<string>()}");
        return l;
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(RetiredIdentityContract.PrincipalType)]
    [InlineData("customer_account")]
    public async Task RefreshToken_OperationalToken_FailsClosedOnMissingLegacyOrWrongPrincipalType(
        string? expectedPrincipalType
    )
    {
        var refreshRepo = Substitute.For<IRefreshTokenRepository>();
        refreshRepo
            .GetByTokenAsync("rt-op", Arg.Any<CancellationToken>())
            .Returns(
                new RefreshToken
                {
                    Id = Guid.NewGuid(),
                    UserId = Guid.NewGuid(),
                    Token = "rt-op",
                    CreatedAt = DateTime.UtcNow.AddMinutes(-1),
                    ExpiresAt = DateTime.UtcNow.AddHours(1),
                }
            );

        var handler = new RefreshTokenCommandHandler(
            refreshRepo,
            Substitute.For<IUserRepository>(),
            Substitute.For<ICustomerAccountRepository>(),
            Substitute.For<IJwtService>(),
            Substitute.For<IIdentityUnitOfWork>(),
            Substitute.For<IUserSecurityService>(),
            Substitute.For<IUserPermissionCache>(),
            Substitute.For<IAccountRevocationCache>(),
            Substitute.For<ISubscriptionStatusProvider>(),
            CreateLocalizer(),
            Substitute.For<IMapper>()
        );

        var result = await handler.Handle(
            new RefreshTokenCommand(
                "rt-op",
                "Browser",
                "127.0.0.1",
                ExpectedPrincipalType: expectedPrincipalType
            ),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("CROSS_PORTAL_PRINCIPAL_MISMATCH");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(RetiredIdentityContract.PrincipalType)]
    [InlineData("User")]
    public async Task RedeemHandoff_RejectsNullEmptyLegacyOrUnknownPrincipalType(
        string? principalType
    )
    {
        var clock = Substitute.For<IDateTimeProvider>();
        clock.UtcNow.Returns(DateTime.UtcNow);
        var store = Substitute.For<IExternalAuthHandoffStore>();
        store
            .ConsumeAsync("c", "s", Arg.Any<CancellationToken>())
            .Returns(
                new ExternalAuthHandoffConsumeResult(
                    ExternalAuthHandoffConsumeStatus.Succeeded,
                    new ExternalAuthHandoffTicket
                    {
                        State = "s",
                        Protocol = "oidc",
                        Purpose = ExternalAuthPurposes.Login,
                        PrincipalType = principalType,
                        AccessToken = "jwt",
                        ExpiresAt = DateTime.UtcNow.AddMinutes(5),
                    }
                )
            );

        var handler = new RedeemExternalAuthHandoffCommandHandler(
            store,
            Substitute.For<ICurrentUser>(),
            Substitute.For<IIdEncryptionService>(),
            Microsoft.Extensions.Options.Options.Create(
                new CentralFederationOptions { Enabled = true, EnableUnifiedHandoffTicket = true }
            ),
            CreateLocalizer(),
            clock: clock
        );

        var result = await handler.Handle(
            new RedeemExternalAuthHandoffCommand("c", "s"),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.SessionRevoked);
    }

    [Theory]
    [InlineData(AccountPrincipalTypes.User)]
    [InlineData(AccountPrincipalTypes.CustomerAccount)]
    public async Task RedeemHandoff_WhenPrincipalDeletedAfterCallback_FailsClosed(
        string principalType
    )
    {
        var principalId = Guid.NewGuid();
        var jwtPayload = Convert
            .ToBase64String(
                System.Text.Encoding.UTF8.GetBytes(
                    JsonSerializer.Serialize(new { sub = principalId.ToString("D") })
                )
            )
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
        var syntheticJwt = $"eyJhbGciOiJIUzI1NiJ9.{jwtPayload}.sig";
        var nonce = ExternalAuthTokenHash.NewToken();
        var clock = Substitute.For<IDateTimeProvider>();
        clock.UtcNow.Returns(DateTime.UtcNow);

        var store = Substitute.For<IExternalAuthHandoffStore>();
        store
            .ConsumeAsync("c", "s", Arg.Any<CancellationToken>())
            .Returns(
                new ExternalAuthHandoffConsumeResult(
                    ExternalAuthHandoffConsumeStatus.Succeeded,
                    new ExternalAuthHandoffTicket
                    {
                        State = "s",
                        Protocol = "oidc",
                        Purpose = ExternalAuthPurposes.Login,
                        PrincipalType = principalType,
                        PrincipalId = principalId,
                        AccessToken = syntheticJwt,
                        ExpiresAt = DateTime.UtcNow.AddMinutes(5),
                        BrowserBindingHash = ExternalAuthTokenHash.HashBase64Url(nonce),
                    }
                )
            );

        var handler = new RedeemExternalAuthHandoffCommandHandler(
            store,
            Substitute.For<ICurrentUser>(),
            Substitute.For<IIdEncryptionService>(),
            Microsoft.Extensions.Options.Options.Create(
                new CentralFederationOptions { Enabled = true, EnableUnifiedHandoffTicket = true }
            ),
            CreateLocalizer(),
            userRepository: Substitute.For<IUserRepository>(),
            customerAccountRepository: Substitute.For<ICustomerAccountRepository>(),
            clock: clock
        );

        var result = await handler.Handle(
            new RedeemExternalAuthHandoffCommand("c", "s", BrowserBindingNonce: nonce),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.AccountDeactivated);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(RetiredIdentityContract.PrincipalType)]
    public async Task HandoffStore_CreateAsync_RejectsInvalidPrincipalType(string? principalType)
    {
        var clock = Substitute.For<IDateTimeProvider>();
        clock.UtcNow.Returns(DateTime.UtcNow);
        var store = new ExternalAuthHandoffStore(
            new MemoryCacheService(
                new MemoryCache(new MemoryCacheOptions()),
                NullLogger<MemoryCacheService>.Instance
            ),
            clock
        );

        Func<Task> act = () =>
            store.CreateAsync(
                new ExternalAuthHandoffTicket
                {
                    State = "s",
                    Protocol = "oidc",
                    Purpose = ExternalAuthPurposes.Login,
                    PrincipalType = principalType,
                }
            );

        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public void CurrentUserService_SameGuidAsCachedUser_BlocksCustomerAccountPrivilegeBleed()
    {
        var sharedId = Guid.NewGuid();
        var permCache = Substitute.For<IUserPermissionCache>();
        permCache
            .TryGetCachedIsSystemProtectedUser(sharedId, out Arg.Any<bool>())
            .Returns(ci =>
            {
                ci[1] = true;
                return true;
            });
        permCache
            .TryGetCachedRoles(sharedId, out Arg.Any<IReadOnlyList<string>?>())
            .Returns(ci =>
            {
                ci[1] = new List<string> { "SUPER_USER" };
                return true;
            });
        permCache
            .TryGetCachedPermissions(sharedId, out Arg.Any<HashSet<string>?>())
            .Returns(ci =>
            {
                ci[1] = new HashSet<string> { "users.delete", "users.break_glass" };
                return true;
            });

        var customerPrincipal = new ClaimsPrincipal(
            new ClaimsIdentity(
                [
                    new Claim(ClaimTypes.NameIdentifier, sharedId.ToString("D")),
                    new Claim(
                        AccountPrincipalTypes.ClaimName,
                        AccountPrincipalTypes.CustomerAccount
                    ),
                    new Claim("operational_user", "false"),
                    new Claim("tenantId", Guid.NewGuid().ToString("D")),
                ],
                "Bearer"
            )
        );
        var accessor = Substitute.For<IHttpContextAccessor>();
        accessor.HttpContext.Returns(new DefaultHttpContext { User = customerPrincipal });

        var currentUser = new CurrentUserService(
            accessor,
            NullLogger<CurrentUserService>.Instance,
            Substitute.For<IIdEncryptionService>(),
            permCache
        );

        currentUser.IsOperationalUser.Should().BeFalse();
        currentUser.IsSuperUser.Should().BeFalse();
        currentUser.IsSystemProtectedUser.Should().BeFalse();
        currentUser.Roles.Should().BeEmpty();
        currentUser.Permissions.Should().BeEmpty();
        currentUser.HasPermission("users.break_glass").Should().BeFalse();
        currentUser.RestrictedFields.Should().BeEmpty();
        currentUser.PermissionScopes.Should().BeEmpty();
        currentUser.PermissionRecordScopes.Should().BeEmpty();
        currentUser.BoundGrants.Should().BeEmpty();
        currentUser.ContextTenantId.Should().BeNull();
    }

    [Theory]
    [InlineData(RetiredIdentityContract.PrincipalType, "true", null, false)]
    [InlineData(AccountPrincipalTypes.CustomerAccount, "true", null, false)]
    [InlineData(AccountPrincipalTypes.User, "true", null, true)]
    [InlineData(null, "true", "api_key", true)]
    public void CurrentUserService_IsOperationalUser_EnforcesCanonicalPrincipalAndApiKeyContract(
        string? principalType,
        string userFlag,
        string? authMethod,
        bool expectedIsOperationalUser
    )
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString("D")),
            new("operational_user", userFlag),
        };
        if (principalType is not null)
            claims.Add(new Claim(AccountPrincipalTypes.ClaimName, principalType));
        if (authMethod is not null)
            claims.Add(new Claim("auth_method", authMethod));

        var accessor = Substitute.For<IHttpContextAccessor>();
        accessor.HttpContext.Returns(
            new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(claims, "Bearer")),
            }
        );

        var currentUser = new CurrentUserService(
            accessor,
            NullLogger<CurrentUserService>.Instance,
            Substitute.For<IIdEncryptionService>(),
            Substitute.For<IUserPermissionCache>()
        );

        currentUser.IsOperationalUser.Should().Be(expectedIsOperationalUser);
    }

    [Fact]
    public void CurrentUserService_NonUserInMembershipMode_ShortCircuitsAllFourEffectiveCollections()
    {
        var ctx = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(
                new ClaimsIdentity(
                    [
                        new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString("D")),
                        new Claim(
                            AccountPrincipalTypes.ClaimName,
                            AccountPrincipalTypes.CustomerAccount
                        ),
                        new Claim("operational_user", "false"),
                    ],
                    "Bearer"
                )
            ),
        };
        ctx.Items[TenantContextRequestItemKeys.ValidatedContextMode] =
            TenantContextRequestItemKeys.MembershipMode;
        ctx.Items[TenantContextRequestItemKeys.EffectiveRestrictedFields] = new Dictionary<
            string,
            List<string>
        >
        {
            ["User"] = ["Email"],
        };
        ctx.Items[TenantContextRequestItemKeys.EffectivePermissionScopes] = new Dictionary<
            string,
            string
        >
        {
            ["users.read"] = "All",
        };
        ctx.Items[TenantContextRequestItemKeys.EffectivePermissionRecordScopes] = new Dictionary<
            string,
            string
        >
        {
            ["users.read"] = "Tenant",
        };
        ctx.Items[TenantContextRequestItemKeys.EffectiveBoundGrants] = new List<BoundGrant>
        {
            new("users.delete", default!, default!, default!, default!, default!),
        };

        var accessor = Substitute.For<IHttpContextAccessor>();
        accessor.HttpContext.Returns(ctx);
        var currentUser = new CurrentUserService(
            accessor,
            NullLogger<CurrentUserService>.Instance,
            Substitute.For<IIdEncryptionService>(),
            Substitute.For<IUserPermissionCache>()
        );

        currentUser.IsOperationalUser.Should().BeFalse();
        currentUser.RestrictedFields.Should().BeEmpty();
        currentUser.PermissionScopes.Should().BeEmpty();
        currentUser.PermissionRecordScopes.Should().BeEmpty();
        currentUser.BoundGrants.Should().BeEmpty();
    }

    [Theory]
    [InlineData("duplicate_tenant")]
    [InlineData("conflicting_alias")]
    [InlineData("empty_tenant")]
    [InlineData("malformed_tenant")]
    [InlineData("wrong_tenant")]
    [InlineData("matching_tenant")]
    public async Task ValidateAccountStatus_OperationalUser_EnforcesTenantClaimInvariants(
        string scenario
    )
    {
        var homeTenantId = Guid.NewGuid();
        var otherTenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var options = new DbContextOptionsBuilder<SqlServerIdentityDbContext>()
            .UseInMemoryDatabase($"Veto10_{Guid.NewGuid():N}")
            .Options;
        await using var db = new SqlServerIdentityDbContext(
            options,
            new DatabaseOptions(),
            Substitute.For<ICurrentUser>()
        );
        db.Tenants.Add(
            new Tenant
            {
                Id = homeTenantId,
                Name = "Home",
                Code = "home",
                IsActive = true,
            }
        );
        db.Tenants.Add(
            new Tenant
            {
                Id = otherTenantId,
                Name = "Other",
                Code = "other",
                IsActive = true,
            }
        );
        db.Users.Add(
            new global::Identity.Domain.Entities.User
            {
                Id = userId,
                TenantId = homeTenantId,
                Username = "op",
                Email = "op@home.test",
                PasswordHash = "H",
                IsActive = true,
            }
        );
        await db.SaveChangesAsync();

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, userId.ToString("D")),
            new(AccountPrincipalTypes.ClaimName, AccountPrincipalTypes.User),
            new("operational_user", "true"),
        };
        switch (scenario)
        {
            case "duplicate_tenant":
                claims.Add(new Claim("tenantId", homeTenantId.ToString("D")));
                claims.Add(new Claim("tenantId", homeTenantId.ToString("D")));
                break;
            case "conflicting_alias":
                claims.Add(new Claim("tenantId", homeTenantId.ToString("D")));
                claims.Add(new Claim("tenant_id", otherTenantId.ToString("D")));
                break;
            case "empty_tenant":
                claims.Add(new Claim("tenantId", Guid.Empty.ToString("D")));
                break;
            case "malformed_tenant":
                claims.Add(new Claim("tenantId", "not-a-guid"));
                break;
            case "wrong_tenant":
                claims.Add(new Claim("tenantId", otherTenantId.ToString("D")));
                break;
            case "matching_tenant":
                claims.Add(new Claim("tenantId", homeTenantId.ToString("D")));
                break;
        }

        var services = new ServiceCollection();
        services.AddSingleton<IdentityDbContext>(db);
        await using var provider = services.BuildServiceProvider();
        var ctx = new TokenValidatedContext(
            new DefaultHttpContext { RequestServices = provider },
            new AuthenticationScheme(
                JwtBearerDefaults.AuthenticationScheme,
                null,
                typeof(JwtBearerHandler)
            ),
            new JwtBearerOptions()
        )
        {
            Principal = new ClaimsPrincipal(new ClaimsIdentity(claims, "Bearer")),
        };

        await Identity.Infrastructure.DependencyInjection.ValidateAccountStatusAsync(ctx);

        if (scenario == "matching_tenant")
        {
            ctx.Result.Should().BeNull();
        }
        else
        {
            ctx.Result.Should().NotBeNull();
            ctx.Result!.Failure.Should().NotBeNull();
        }
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public async Task OnTokenValidated_RejectsNonPluginJwtMissingIatOrJti(
        bool includeIat,
        bool includeJti
    )
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(Substitute.For<IAccountRevocationCache>());
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["Jwt:Secret"] = new string('s', 64),
                    ["Jwt:Issuer"] = "SCRIPE",
                    ["Jwt:Audience"] = "SCRIPE",
                }
            )
            .Build();
        services.AddJwtAuthentication(configuration);

        using var provider = services.BuildServiceProvider();
        var options = provider
            .GetRequiredService<IOptionsMonitor<JwtBearerOptions>>()
            .Get(JwtBearerDefaults.AuthenticationScheme);
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString("D")),
            new(AccountPrincipalTypes.ClaimName, AccountPrincipalTypes.User),
            new("operational_user", "true"),
        };
        if (includeIat)
        {
            claims.Add(
                new Claim(
                    JwtRegisteredClaimNames.Iat,
                    DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString()
                )
            );
        }
        if (includeJti)
        {
            claims.Add(new Claim(JwtRegisteredClaimNames.Jti, "jti-present"));
        }

        var ctx = new TokenValidatedContext(
            new DefaultHttpContext { RequestServices = provider },
            new AuthenticationScheme(
                JwtBearerDefaults.AuthenticationScheme,
                null,
                typeof(JwtBearerHandler)
            ),
            options
        )
        {
            Principal = new ClaimsPrincipal(new ClaimsIdentity(claims, "Bearer")),
        };

        await options.Events.OnTokenValidated(ctx);
        ctx.Result.Should().NotBeNull();
        ctx.Result!.Failure.Should().NotBeNull();
    }

    [Theory]
    [InlineData("malformed_precise_iat")]
    [InlineData("duplicate_precise_iat")]
    [InlineData("malformed_legacy_iat")]
    [InlineData("duplicate_legacy_iat")]
    [InlineData("out_of_range_precise_iat")]
    [InlineData("duplicate_sub")]
    [InlineData("duplicate_jti")]
    [InlineData("malformed_imp")]
    [InlineData("duplicate_imp")]
    public async Task OnTokenValidated_RejectsMalformedOrDuplicateSecurityClaims(string scenario)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(Substitute.For<IAccountRevocationCache>());
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["Jwt:Secret"] = new string('s', 64),
                    ["Jwt:Issuer"] = "SCRIPE",
                    ["Jwt:Audience"] = "SCRIPE",
                }
            )
            .Build();
        services.AddJwtAuthentication(configuration);

        using var provider = services.BuildServiceProvider();
        var options = provider
            .GetRequiredService<IOptionsMonitor<JwtBearerOptions>>()
            .Get(JwtBearerDefaults.AuthenticationScheme);
        var now = DateTimeOffset.UtcNow;
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString("D")),
            new(AccountPrincipalTypes.ClaimName, AccountPrincipalTypes.User),
            new("operational_user", "true"),
            new(JwtRegisteredClaimNames.Iat, now.ToUnixTimeSeconds().ToString()),
            new(JwtRegisteredClaimNames.Jti, "jti-unique"),
        };

        switch (scenario)
        {
            case "malformed_precise_iat":
                claims.Add(new Claim("scripe_iat_ms", "not-a-number"));
                break;
            case "duplicate_precise_iat":
                claims.Add(new Claim("scripe_iat_ms", now.ToUnixTimeMilliseconds().ToString()));
                claims.Add(new Claim("scripe_iat_ms", now.ToUnixTimeMilliseconds().ToString()));
                break;
            case "malformed_legacy_iat":
                claims.RemoveAll(c => c.Type == JwtRegisteredClaimNames.Iat);
                claims.Add(new Claim("scripe_iat_ms", now.ToUnixTimeMilliseconds().ToString()));
                claims.Add(new Claim(JwtRegisteredClaimNames.Iat, "bad-iat"));
                break;
            case "duplicate_legacy_iat":
                claims.Add(
                    new Claim(JwtRegisteredClaimNames.Iat, now.ToUnixTimeSeconds().ToString())
                );
                break;
            case "out_of_range_precise_iat":
                claims.Add(new Claim("scripe_iat_ms", "999999999999999999"));
                break;
            case "duplicate_sub":
                claims.Add(new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString("D")));
                break;
            case "duplicate_jti":
                claims.Add(new Claim(JwtRegisteredClaimNames.Jti, "jti-duplicate"));
                break;
            case "malformed_imp":
                claims.Add(new Claim("imp", "not-a-guid"));
                break;
            case "duplicate_imp":
                claims.Add(new Claim("imp", Guid.NewGuid().ToString("D")));
                claims.Add(new Claim("imp", Guid.NewGuid().ToString("D")));
                break;
        }

        var ctx = new TokenValidatedContext(
            new DefaultHttpContext { RequestServices = provider },
            new AuthenticationScheme(
                JwtBearerDefaults.AuthenticationScheme,
                null,
                typeof(JwtBearerHandler)
            ),
            options
        )
        {
            Principal = new ClaimsPrincipal(new ClaimsIdentity(claims, "Bearer")),
        };

        await options.Events.OnTokenValidated(ctx);
        ctx.Result.Should().NotBeNull();
        ctx.Result!.Failure.Should().NotBeNull();
    }

    [Fact]
    public async Task OnTokenValidated_AcceptsUniqueValidClaimsWhenNotRevoked()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(Substitute.For<IAccountRevocationCache>());
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["Jwt:Secret"] = new string('s', 64),
                    ["Jwt:Issuer"] = "SCRIPE",
                    ["Jwt:Audience"] = "SCRIPE",
                }
            )
            .Build();
        services.AddJwtAuthentication(configuration);

        using var provider = services.BuildServiceProvider();
        var options = provider
            .GetRequiredService<IOptionsMonitor<JwtBearerOptions>>()
            .Get(JwtBearerDefaults.AuthenticationScheme);
        var now = DateTimeOffset.UtcNow;
        var ctx = new TokenValidatedContext(
            new DefaultHttpContext { RequestServices = provider },
            new AuthenticationScheme(
                JwtBearerDefaults.AuthenticationScheme,
                null,
                typeof(JwtBearerHandler)
            ),
            options
        )
        {
            Principal = new ClaimsPrincipal(
                new ClaimsIdentity(
                    [
                        new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString("D")),
                        new Claim(AccountPrincipalTypes.ClaimName, AccountPrincipalTypes.User),
                        new Claim("operational_user", "true"),
                        new Claim(JwtRegisteredClaimNames.Iat, now.ToUnixTimeSeconds().ToString()),
                        new Claim("scripe_iat_ms", now.ToUnixTimeMilliseconds().ToString()),
                        new Claim(JwtRegisteredClaimNames.Jti, "jti-valid"),
                    ],
                    "Bearer"
                )
            ),
        };

        await options.Events.OnTokenValidated(ctx);
        ctx.Result?.Failure.Should().BeNull();
    }

    [Fact]
    public async Task OperationalUserOnlyAndPlatformUserPolicy_RejectLegacyUserPrincipalTypeAndCustomerAccount()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddAuthorization();
        using var provider = services.BuildServiceProvider();
        var policyProvider = new DynamicPermissionPolicyProvider(provider);
        var authService = provider.GetRequiredService<IAuthorizationService>();
        var userPolicy = (await policyProvider.GetPolicyAsync("OperationalUserOnly"))!;

        var legacyPrincipal = new ClaimsPrincipal(
            new ClaimsIdentity(
                [
                    new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString("D")),
                    new Claim(AccountPrincipalTypes.ClaimName, RetiredIdentityContract.PrincipalType),
                    new Claim("operational_user", "true"),
                ],
                "Bearer"
            )
        );
        var customerPrincipal = new ClaimsPrincipal(
            new ClaimsIdentity(
                [
                    new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString("D")),
                    new Claim(
                        AccountPrincipalTypes.ClaimName,
                        AccountPrincipalTypes.CustomerAccount
                    ),
                    new Claim("operational_user", "false"),
                ],
                "Bearer"
            )
        );
        var validUserPrincipal = new ClaimsPrincipal(
            new ClaimsIdentity(
                [
                    new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString("D")),
                    new Claim(AccountPrincipalTypes.ClaimName, AccountPrincipalTypes.User),
                    new Claim("operational_user", "true"),
                ],
                "Bearer"
            )
        );

        (await authService.AuthorizeAsync(legacyPrincipal, null, userPolicy))
            .Succeeded.Should()
            .BeFalse();
        (await authService.AuthorizeAsync(customerPrincipal, null, userPolicy))
            .Succeeded.Should()
            .BeFalse();
        (await authService.AuthorizeAsync(validUserPrincipal, null, userPolicy))
            .Succeeded.Should()
            .BeTrue();
    }

    [Fact]
    public void UserResponse_SerializesPrincipalTypeAsUser()
    {
        var response = new UserResponse(
            Id: "enc-1",
            Username: "op.user",
            FirstName: "Op",
            LastName: "User",
            PhoneNumber: null,
            Email: "op@scripe.test",
            ProfileImageUrl: null,
            IsActive: true,
            LastLoginAt: null,
            CreatedAt: DateTime.UtcNow,
            ModifiedAt: null,
            Notes: null,
            Roles: [],
            Permissions: [],
            TenantId: null,
            TenantName: null,
            IsSuperUser: false,
            IsProtected: false,
            IsAccountActivated: true,
            MustChangePassword: false
        );

        var json = JsonSerializer.Serialize(
            response,
            new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }
        );
        using var doc = JsonDocument.Parse(json);
        doc.RootElement.GetProperty("principalType").GetString().Should().Be("user");
    }
}
