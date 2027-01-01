using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Behaviors;
using Identity.Application.Commands.Account;
using Identity.Application.Commands.Auth;
using Identity.Application.DTOs.Account;
using Identity.Application.DTOs.Auth;
using Identity.Application.Queries.Account;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using NSubstitute;

namespace Identity.Application.Tests.Account;

/// <summary>
/// Unit tests for AccountContext feature flags, 2FA gating, PAT scope filtering,
/// PAT quota enforcement, and quota counter synchronization.
/// </summary>
public sealed class AccountFeatureQuotaTests
{
    private readonly SovereignAccountTestContext _ctx = new();
    private readonly IFeatureChecker _featureChecker = Substitute.For<IFeatureChecker>();
    private readonly IActiveApiKeyCountReader _keys = Substitute.For<IActiveApiKeyCountReader>();
    private readonly IActivePersonalTokenCountReader _tokens = Substitute.For<IActivePersonalTokenCountReader>();
    private readonly IQuotaCounterService _quotaCounter = Substitute.For<IQuotaCounterService>();
    private readonly IDistributedLock _locks = Substitute.For<IDistributedLock>();

    public AccountFeatureQuotaTests()
    {
        var lease = Substitute.For<IAsyncDisposable>();
        _locks.AcquireAsync(default!, default, default, default).ReturnsForAnyArgs(lease);
    }

    [Fact]
    public async Task GetAccountContext_PlatformUser_ShouldKeepExternalSsoEnabledEvenWithoutLinks()
    {
        var userId = Guid.NewGuid();
        var user = CreateUser(userId, tenantId: null, isSuperUser: true);
        SetupContextMocks(userId, user, idps: []);

        var handler = CreateContextHandler();
        var withoutIdps = await handler.Handle(
            new GetAccountContextQuery(),
            CancellationToken.None
        );

        Assert.True(withoutIdps.IsSuccess);
        Assert.NotNull(withoutIdps.Value.FeatureFlags);
        Assert.True(withoutIdps.Value.FeatureFlags!.IntegrationsEnabled);
        Assert.True(withoutIdps.Value.FeatureFlags.TwoFactorEnabled);
        // Catch-22 fix: Platform User never hides the Enterprise SSO capability just because\n        // zero providers are linked yet — the Account Console renders real DB providers or an empty state.\n        Assert.True(withoutIdps.Value.FeatureFlags.ExternalSsoEnabled);
        Assert.True(withoutIdps.Value.FeatureFlags.VacationDelegationEnabled);
        Assert.False(withoutIdps.Value.FeatureFlags.PlanAndQuotasEnabled);

        SetupContextMocks(
            userId,
            user,
            idps:
            [
                new UserIdentityProviderLinkReadModel(
                    Guid.NewGuid(),
                    "Azure AD",
                    "azure-ad",
                    "OIDC",
                    false,
                    null,
                    null,
                    null
                ),
            ]
        );

        var withIdps = await handler.Handle(new GetAccountContextQuery(), CancellationToken.None);
        Assert.True(withIdps.IsSuccess);
        Assert.True(withIdps.Value.FeatureFlags!.ExternalSsoEnabled);
    }

    [Theory]
    [InlineData(false, false, false, false, false)] // Starter
    [InlineData(true, true, true, false, false)] // Pro (delegation locked)
    [InlineData(true, true, true, true, true)] // Enterprise
    public async Task GetAccountContext_TenantUser_ShouldComputeAccurateEditionFlags(
        bool integrationsOn,
        bool twoFactorOn,
        bool ssoOn,
        bool delegationOn,
        bool expectedDelegation
    )
    {
        var userId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var user = CreateUser(userId, tenantId, isSuperUser: false);
        SetupContextMocks(userId, user, idps: []);

        _featureChecker
            .IsEnabledAsync(tenantId, "Integrations.Access", Arg.Any<CancellationToken>())
            .Returns(integrationsOn);
        _featureChecker
            .IsEnabledAsync(tenantId, "Integrations.Enabled", Arg.Any<CancellationToken>())
            .Returns(integrationsOn);
        _featureChecker
            .IsEnabledAsync(tenantId, "Integrations.ApiKeys.Enabled", Arg.Any<CancellationToken>())
            .Returns(integrationsOn);
        _featureChecker
            .IsEnabledAsync(tenantId, "Identity.2FA.Enabled", Arg.Any<CancellationToken>())
            .Returns(twoFactorOn);
        _featureChecker
            .IsEnabledAsync(
                tenantId,
                "Identity.ExternalLogin.Enabled",
                Arg.Any<CancellationToken>()
            )
            .Returns(ssoOn);
        _featureChecker
            .IsEnabledAsync(
                tenantId,
                "Identity.IdentityProviders.Enabled",
                Arg.Any<CancellationToken>()
            )
            .Returns(ssoOn);
        _featureChecker
            .IsEnabledAsync(tenantId, "Identity.VacationDelegation", Arg.Any<CancellationToken>())
            .Returns(delegationOn);

        var handler = CreateContextHandler();
        var result = await handler.Handle(new GetAccountContextQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var flags = result.Value.FeatureFlags!;
        Assert.Equal(integrationsOn, flags.IntegrationsEnabled);
        Assert.Equal(twoFactorOn, flags.TwoFactorEnabled);
        Assert.Equal(ssoOn, flags.ExternalSsoEnabled);
        Assert.Equal(expectedDelegation, flags.VacationDelegationEnabled);
        Assert.True(flags.PlanAndQuotasEnabled);
    }

    [Fact]
    public async Task TwoFactorQueryAndCommands_ShouldFailClosedWhenTenant2FaDisabled()
    {
        var userId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var user = CreateUser(userId, tenantId, isSuperUser: false);
        _ctx.CurrentUser.Id.Returns(userId);
        _ctx.CurrentUser.TenantId.Returns(tenantId);
        _ctx.UserRepo.GetByIdAsync(userId, Arg.Any<CancellationToken>()).Returns(user);
        _ctx.PasskeyRepo.GetByUserIdAsync(userId, Arg.Any<CancellationToken>()).Returns([]);

        _featureChecker
            .IsEnabledAsync(tenantId, "Identity.2FA.Enabled", Arg.Any<CancellationToken>())
            .Returns(false);
        _featureChecker
            .IsEnabledAsync(
                tenantId,
                "Identity.ExternalLogin.Enabled",
                Arg.Any<CancellationToken>()
            )
            .Returns(false);
        _featureChecker
            .IsEnabledAsync(
                tenantId,
                "Identity.IdentityProviders.Enabled",
                Arg.Any<CancellationToken>()
            )
            .Returns(false);
        _featureChecker
            .IsEnabledAsync(tenantId, "Identity.SecurityPage.Enabled", Arg.Any<CancellationToken>())
            .Returns(false);

        var secHandler = new GetAccountSecurityQueryHandler(
            _ctx.CurrentUser,
            _ctx.UserRepo,
            _ctx.PasskeyRepo,
            _ctx.SovereignRepo,
            new SovereignAccountSecurityEvaluator(_ctx.SovereignRepo),
            _ctx.SudoService,
            _ctx.IdEncryption,
            _ctx.Localizer,
            _featureChecker
        );
        var secResult = await secHandler.Handle(
            new GetAccountSecurityQuery(),
            CancellationToken.None
        );
        Assert.True(secResult.IsSuccess);
        Assert.False(secResult.Value.IsTwoFactorFeatureEnabled);
        Assert.False(secResult.Value.IsSsoFeatureEnabled);
        Assert.False(secResult.Value.IsSecurityPageEnabled);

        var tfa = Substitute.For<ITfaService>();
        var enableHandler = new Enable2FACommandHandler(
            _ctx.UserRepo,
            tfa,
            _ctx.UnitOfWork,
            _ctx.AuditService,
            _ctx.Localizer,
            _featureChecker
        );
        var confirmHandler = new Confirm2FACommandHandler(
            _ctx.UserRepo,
            tfa,
            _ctx.UnitOfWork,
            _ctx.AuditService,
            _ctx.Localizer,
            _ctx.NotificationService,
            _featureChecker
        );

        var enableRes = await enableHandler.Handle(
            new Enable2FACommand(userId),
            CancellationToken.None
        );
        var confirmRes = await confirmHandler.Handle(
            new Confirm2FACommand(userId, "123456"),
            CancellationToken.None
        );

        Assert.True(enableRes.IsFailure);
        Assert.Equal("Entitlements.FeatureDisabled", enableRes.Error.Code);
        Assert.True(confirmRes.IsFailure);
        Assert.Equal("Entitlements.FeatureDisabled", confirmRes.Error.Code);
        await _ctx.UnitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task IntegrationsQuery_And_CreateCommand_ShouldFilterDisabledModuleScopes()
    {
        var userId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var user = CreateUser(userId, tenantId, isSuperUser: false);
        SetupIntegrationsActor(userId, tenantId, user);

        _featureChecker
            .IsEnabledAsync(tenantId, "Integrations.Access", Arg.Any<CancellationToken>())
            .Returns(true);
        _featureChecker
            .IsEnabledAsync(tenantId, "Integrations.Enabled", Arg.Any<CancellationToken>())
            .Returns(true);
        _featureChecker
            .IsEnabledAsync(tenantId, "Integrations.ApiKeys.Enabled", Arg.Any<CancellationToken>())
            .Returns(true);
        _featureChecker
            .IsEnabledAsync(tenantId, "CRM.Enabled", Arg.Any<CancellationToken>())
            .Returns(false);
        _featureChecker
            .IsEnabledAsync(tenantId, "Venue.Enabled", Arg.Any<CancellationToken>())
            .Returns(false);
        _featureChecker
            .IsEnabledAsync(tenantId, "Analytics.Enabled", Arg.Any<CancellationToken>())
            .Returns(true);
        _featureChecker
            .GetLimitAsync(
                tenantId,
                "Integrations.ApiKeys.MaxPerTenant",
                Arg.Any<CancellationToken>()
            )
            .Returns(5);
        _ctx.SovereignRepo.GetPersonalAccessTokensAsync(userId, Arg.Any<CancellationToken>())
            .Returns([]);

        var features = Substitute.For<IFeatureChecker, ITenantCredentialLimitSource>();
        features.IsEnabledAsync(tenantId, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(call => _featureChecker.IsEnabledAsync(tenantId, call.Arg<string>(), call.Arg<CancellationToken>()));
        ((ITenantCredentialLimitSource)features)
            .GetCredentialLimitAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(5);
        var queryHandler = CreateIntegrationsHandler(features);
        var queryRes = await queryHandler.Handle(
            new GetAccountIntegrationsQuery(),
            CancellationToken.None
        );

        Assert.True(queryRes.IsSuccess);
        Assert.True(queryRes.Value.IntegrationsFeatureEnabled);
        Assert.DoesNotContain("crm.leads.write", queryRes.Value.AvailableScopes);
        Assert.DoesNotContain("venue.bookings.read", queryRes.Value.AvailableScopes);
        Assert.Contains("analytics.read", queryRes.Value.AvailableScopes);
        Assert.NotNull(queryRes.Value.PatQuota);
        Assert.Equal(5, queryRes.Value.PatQuota!.MaxLimit);
        Assert.Equal(5, queryRes.Value.PatQuota.Remaining);

        var createHandler = CreateCreatePatHandler();
        var blockedScope = await createHandler.Handle(
            new CreateAccountIntegrationItemCommand(
                new CreateAccountIntegrationItemRequest("PAT", "CRM Sync", ["crm.leads.write"])
            ),
            CancellationToken.None
        );
        Assert.True(blockedScope.IsFailure);
    }

    [Fact]
    public async Task CreateAndDeletePat_ShouldEnforceFeatureGate_QuotaLimit_AndSyncCounter()
    {
        var userId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var user = CreateUser(userId, tenantId, isSuperUser: false);
        SetupIntegrationsActor(userId, tenantId, user);

        var createHandler = CreateCreatePatHandler();
        var deleteHandler = new DeleteAccountIntegrationItemCommandHandler(
            _ctx.CurrentUser,
            _ctx.SovereignRepo,
            _ctx.UnitOfWork,
            _ctx.IdEncryption,
            _ctx.AuditService,
            _ctx.Localizer,
            _quotaCounter
        );

        // 1. Starter tier -> blocked
        _featureChecker
            .IsEnabledAsync(tenantId, "Integrations.Access", Arg.Any<CancellationToken>())
            .Returns(false);
        var starterAttempt = await createHandler.Handle(
            new CreateAccountIntegrationItemCommand(
                new CreateAccountIntegrationItemRequest("PAT", "Starter PAT", ["analytics.read"])
            ),
            CancellationToken.None
        );
        Assert.True(starterAttempt.IsFailure);
        Assert.Equal("Entitlements.FeatureDisabled", starterAttempt.Error.Code);

        // 2. Pro tier at limit (2/2) -> QuotaExceeded
        _featureChecker
            .IsEnabledAsync(tenantId, "Integrations.Access", Arg.Any<CancellationToken>())
            .Returns(true);
        _featureChecker
            .IsEnabledAsync(tenantId, "Integrations.Enabled", Arg.Any<CancellationToken>())
            .Returns(true);
        _featureChecker
            .IsEnabledAsync(tenantId, "Integrations.ApiKeys.Enabled", Arg.Any<CancellationToken>())
            .Returns(true);
        _featureChecker
            .IsEnabledAsync(tenantId, "Analytics.Enabled", Arg.Any<CancellationToken>())
            .Returns(true);
        _featureChecker
            .GetLimitAsync(
                tenantId,
                "Integrations.ApiKeys.MaxPerTenant",
                Arg.Any<CancellationToken>()
            )
            .Returns(2);

        var activePats = new List<PersonalAccessToken>
        {
            new()
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                TenantId = tenantId,
                Name = "P1",
                TokenPrefix = "scr_pat_1",
                TokenHash = "h1",
                ExpiresAtUtc = DateTime.UtcNow.AddDays(30),
            },
            new()
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                TenantId = tenantId,
                Name = "P2",
                TokenPrefix = "scr_pat_2",
                TokenHash = "h2",
                ExpiresAtUtc = DateTime.UtcNow.AddDays(30),
            },
        };
        // The user page is empty. A teammate's token and an API key consume both slots.
        _ctx.SovereignRepo.GetPersonalAccessTokensAsync(userId, Arg.Any<CancellationToken>())
            .Returns([]);
        _keys.CountActiveAsync(tenantId, Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(1);
        _tokens.CountActiveAsync(tenantId, Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(1);
        var quotaFull = await createHandler.Handle(
            new CreateAccountIntegrationItemCommand(
                new CreateAccountIntegrationItemRequest("PAT", "Overflow PAT", ["analytics.read"])
            ),
            CancellationToken.None
        );
        Assert.True(quotaFull.IsFailure);
        Assert.Equal(ErrorCodes.QuotaExceeded, quotaFull.Error.Code);
        await _locks.Received(1).AcquireAsync(
            $"credentials:issue:{tenantId:N}",
            Arg.Any<TimeSpan>(),
            Arg.Any<TimeSpan>(),
            default
        );

        // 3. Under limit (1/2) -> succeeds and increments counter; revoke decrements counter
        _ctx.SovereignRepo.GetPersonalAccessTokensAsync(userId, Arg.Any<CancellationToken>())
            .Returns([activePats[0]]);
        _keys.CountActiveAsync(tenantId, Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(0);
        var created = await createHandler.Handle(
            new CreateAccountIntegrationItemCommand(
                new CreateAccountIntegrationItemRequest("PAT", "Analytics CLI", ["analytics.read"])
            ),
            CancellationToken.None
        );
        Assert.True(created.IsSuccess);
        await _quotaCounter
            .Received(1)
            .IncrementUsedAsync(tenantId, QuotaResourceTypes.ApiKey, Arg.Any<CancellationToken>());

        _ctx.SovereignRepo.GetPersonalAccessTokenByIdAsync(
                activePats[0].Id,
                Arg.Any<CancellationToken>()
            )
            .Returns(activePats[0]);
        _ctx.SovereignRepo.RevokePersonalAccessTokenAsync(
                userId,
                activePats[0].Id,
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        var deleted = await deleteHandler.Handle(
            new DeleteAccountIntegrationItemCommand(
                "PAT",
                _ctx.IdEncryption.Encrypt(activePats[0].Id)
            ),
            CancellationToken.None
        );
        Assert.True(deleted.IsSuccess);
        await _quotaCounter
            .Received(1)
            .DecrementUsedAsync(tenantId, QuotaResourceTypes.ApiKey, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UnverifiedLimitCannotCreatePersonalTokenOrIncrementUsage()
    {
        var userId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        SetupIntegrationsActor(userId, tenantId, CreateUser(userId, tenantId, false));
        _featureChecker.IsEnabledAsync(tenantId, Arg.Any<string>(), default).Returns(true);
        _featureChecker.GetLimitAsync(tenantId, ITenantCredentialLimitSource.FeatureName, default)
            .Returns(-1);

        var result = await CreateCreatePatHandler().Handle(
            new CreateAccountIntegrationItemCommand(
                new CreateAccountIntegrationItemRequest("PAT", "Analytics", ["analytics.read"])
            ),
            default
        );

        Assert.Equal("ApiKey.QuotaUnavailable", result.Error.Code);
        await _ctx.SovereignRepo.DidNotReceive()
            .AddPersonalAccessTokenAsync(Arg.Any<PersonalAccessToken>(), Arg.Any<CancellationToken>());
        Assert.Empty(_quotaCounter.ReceivedCalls());
        await _ctx.UnitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(1, ErrorCodes.QuotaExceeded)]
    [InlineData(-1, "ApiKey.QuotaUnavailable")]
    public async Task DeniedExtensionLeavesExpiredPatUnchanged(int limit, string expected)
    {
        var userId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        SetupIntegrationsActor(userId, tenantId, CreateUser(userId, tenantId, false));
        _featureChecker.IsEnabledAsync(tenantId, Arg.Any<string>(), default).Returns(true);
        _featureChecker.GetLimitAsync(tenantId, "Integrations.ApiKeys.MaxPerTenant", default)
            .Returns(limit);
        _keys.CountActiveAsync(tenantId, Arg.Any<DateTime>(), default).Returns(1);
        var pat = new PersonalAccessToken
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            TenantId = tenantId,
            Name = "Expired",
            TokenPrefix = "test",
            TokenHash = "fixture",
            ExpiresAtUtc = DateTime.UtcNow.AddDays(-1),
        };
        _ctx.SovereignRepo.GetPersonalAccessTokenByIdAsync(pat.Id, default).Returns(pat);
        var handler = new UpdatePersonalAccessTokenCommandHandler(
            _ctx.CurrentUser,
            _ctx.SovereignRepo,
            _ctx.UnitOfWork,
            _ctx.IdEncryption,
            _ctx.AuditService,
            _ctx.Localizer,
            _ctx.UserRepo,
            _ctx.PermissionRepo,
            _ctx.TenantPermissionRepo,
            _featureChecker,
            new TenantCredentialUsage(_ctx.CurrentUser, _keys, _tokens, _locks),
            _quotaCounter
        );

        var result = await handler.Handle(
            new UpdatePersonalAccessTokenCommand(
                _ctx.IdEncryption.Encrypt(pat.Id),
                new UpdatePersonalAccessTokenRequest("Renew", Scopes: ["analytics.read"], ExpiresInDays: 5)
            ),
            default
        );

        Assert.Equal(expected, result.Error.Code);
        await _locks.Received(1).AcquireAsync(
            $"credentials:issue:{tenantId:N}",
            Arg.Any<TimeSpan>(),
            Arg.Any<TimeSpan>(),
            default
        );
        Assert.Equal("Expired", pat.Name);
        Assert.True(pat.IsExpired);
        await _ctx.UnitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    private void SetupContextMocks(
        Guid userId,
        global::Identity.Domain.Entities.User user,
        IReadOnlyList<UserIdentityProviderLinkReadModel> idps
    )
    {
        _ctx.CurrentUser.Id.Returns(userId);
        _ctx.CurrentUser.TenantId.Returns(user.TenantId);
        _ctx.UserRepo.GetWithRolesAsync(userId, Arg.Any<CancellationToken>()).Returns(user);
        _ctx.RefreshTokenRepo.GetActiveByUserIdAsync(userId, Arg.Any<CancellationToken>())
            .Returns([]);
        _ctx.PasskeyRepo.GetByUserIdAsync(userId, Arg.Any<CancellationToken>()).Returns([]);
        _ctx.SovereignRepo.GetIdentityProvidersWithLinksAsync(
                userId,
                null,
                Arg.Any<CancellationToken>()
            )
            .Returns(idps);
    }

    private void SetupIntegrationsActor(
        Guid userId,
        Guid tenantId,
        global::Identity.Domain.Entities.User user
    )
    {
        var crmPerm = new Permission
        {
            Id = Guid.NewGuid(),
            Resource = "crm.leads",
            Action = "write",
            RequiredModule = "CRM",
        };
        var venuePerm = new Permission
        {
            Id = Guid.NewGuid(),
            Resource = "venue.bookings",
            Action = "read",
            RequiredModule = "Venue",
        };
        var analyticsPerm = new Permission
        {
            Id = Guid.NewGuid(),
            Resource = "analytics",
            Action = "read",
            RequiredModule = "Analytics",
        };

        var roleId = Guid.NewGuid();
        var role = new Role
        {
            Id = roleId,
            TenantId = tenantId,
            NameEn = "Integrations Role",
            NameAr = "دور التكامل",
            Code = "INTEGRATIONS_ROLE",
            IsActive = true,
            RolePermissions =
            [
                new RolePermission
                {
                    RoleId = roleId,
                    PermissionId = crmPerm.Id,
                    ScopeOverride = "own_tenant",
                    Permission = crmPerm,
                },
                new RolePermission
                {
                    RoleId = roleId,
                    PermissionId = venuePerm.Id,
                    ScopeOverride = "own_tenant",
                    Permission = venuePerm,
                },
                new RolePermission
                {
                    RoleId = roleId,
                    PermissionId = analyticsPerm.Id,
                    ScopeOverride = "own_tenant",
                    Permission = analyticsPerm,
                },
            ],
        };
        user.UserRoles =
        [
            new UserRole
            {
                UserId = userId,
                RoleId = roleId,
                TenantId = tenantId,
                IsActive = true,
                Role = role,
            },
        ];

        _ctx.CurrentUser.Id.Returns(userId);
        _ctx.CurrentUser.TenantId.Returns(tenantId);
        _ctx.CurrentUser.Permissions.Returns([
            "crm.leads.write",
            "venue.bookings.read",
            "analytics.read",
        ]);
        _ctx.UserRepo.GetWithRolesAsync(userId, Arg.Any<CancellationToken>()).Returns(user);
        _ctx.SovereignRepo.GetIdentityProvidersWithLinksAsync(
                userId,
                tenantId,
                Arg.Any<CancellationToken>()
            )
            .Returns([]);
        _ctx.PermissionRepo.GetFilteredAsync(null, null, Arg.Any<CancellationToken>())
            .Returns([crmPerm, venuePerm, analyticsPerm]);
        _ctx.TenantPermissionRepo.GetPermissionIdsForTenantAsync(
                tenantId,
                Arg.Any<CancellationToken>()
            )
            .Returns([crmPerm.Id, venuePerm.Id, analyticsPerm.Id]);
    }

    private GetAccountContextQueryHandler CreateContextHandler() =>
        new(
            _ctx.CurrentUser,
            _ctx.UserRepo,
            _ctx.RefreshTokenRepo,
            _ctx.PasskeyRepo,
            _ctx.SovereignRepo,
            _ctx.SudoService,
            _ctx.Mapper,
            _ctx.Localizer,
            featureChecker: _featureChecker
        );

    [Theory]
    [InlineData(null, false)]
    [InlineData(5, true)]
    [InlineData(-2, false)]
    public async Task IntegrationsQuery_OmitsUnverifiedOrScopedQuota(int? limit, bool scoped)
    {
        var userId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        SetupIntegrationsActor(userId, tenantId, CreateUser(userId, tenantId, false));
        _ctx.CurrentUser.IsMembershipContext.Returns(scoped);
        var features = Substitute.For<IFeatureChecker, ITenantCredentialLimitSource>();
        features.IsEnabledAsync(tenantId, Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(true);
        ((ITenantCredentialLimitSource)features)
            .GetCredentialLimitAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(limit);

        var result = await CreateIntegrationsHandler(features)
            .Handle(new GetAccountIntegrationsQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.True(result.Value.IntegrationsFeatureEnabled);
        Assert.Null(result.Value.PatQuota);
        await _keys.DidNotReceiveWithAnyArgs().CountActiveAsync(default, default, default);
    }

    [Fact]
    public async Task IntegrationsQuery_SeparatesPersonalCountFromSharedCapacity()
    {
        var userId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        SetupIntegrationsActor(userId, tenantId, CreateUser(userId, tenantId, false));
        var features = Substitute.For<IFeatureChecker, ITenantCredentialLimitSource>();
        features.IsEnabledAsync(tenantId, Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(true);
        ((ITenantCredentialLimitSource)features)
            .GetCredentialLimitAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(5);
        _quotaCounter.GetQuotaStatusAsync(tenantId, QuotaResourceTypes.ApiKey, Arg.Any<CancellationToken>())
            .Returns(new QuotaStatusSnapshot(true, 9, 1, 5, 0));
        _keys.CountActiveAsync(tenantId, Arg.Any<DateTime>(), Arg.Any<CancellationToken>()).Returns(1);
        _tokens.CountActiveAsync(tenantId, Arg.Any<DateTime>(), Arg.Any<CancellationToken>()).Returns(2);

        _ctx.SovereignRepo.CountActivePersonalAccessTokensAsync(
                userId,
                tenantId,
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(1);
        var result = await CreateIntegrationsHandler(features)
            .Handle(new GetAccountIntegrationsQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(new AccountPatQuotaDto(1, 5, false, 1, true), result.Value.PatQuota);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(-1, null)]
    public async Task IntegrationsQuery_DistinguishesZeroAndUnlimitedFromStoreFailures(
        int limit,
        int? remaining
    )
    {
        var userId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        SetupIntegrationsActor(userId, tenantId, CreateUser(userId, tenantId, false));
        var features = Substitute.For<IFeatureChecker, ITenantCredentialLimitSource>();
        features.IsEnabledAsync(tenantId, Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(true);
        ((ITenantCredentialLimitSource)features)
            .GetCredentialLimitAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(limit);
        var handler = CreateIntegrationsHandler(features);
        var query = new GetAccountIntegrationsQuery();

        var verified = await handler.Handle(query, CancellationToken.None);
        Assert.Equal(new AccountPatQuotaDto(0, limit, limit == -1, remaining, true), verified.Value.PatQuota);

        _keys.CountActiveAsync(tenantId, Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<int>(new TimeoutException()));
        var unavailable = await handler.Handle(query, CancellationToken.None);
        Assert.True(unavailable.IsSuccess);
        Assert.Null(unavailable.Value.PatQuota);

        _keys.CountActiveAsync(tenantId, Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromCanceled<int>(new CancellationToken(true)));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await handler.Handle(query, CancellationToken.None));
    }

    [Fact]
    public async Task IntegrationsQuery_DisabledFeatureKeepsOnlyThePersonalCount()
    {
        var userId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        SetupIntegrationsActor(userId, tenantId, CreateUser(userId, tenantId, false));
        _ctx.SovereignRepo.CountActivePersonalAccessTokensAsync(
                userId,
                tenantId,
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(2);

        var result = await CreateIntegrationsHandler(_featureChecker)
            .Handle(new GetAccountIntegrationsQuery(), CancellationToken.None);

        Assert.Equal(new AccountPatQuotaDto(2, 0, false, 0, false), result.Value.PatQuota);
        await _keys.DidNotReceiveWithAnyArgs().CountActiveAsync(default, default, default);
    }

    private GetAccountIntegrationsQueryHandler CreateIntegrationsHandler(IFeatureChecker features) =>
        new(
            _ctx.CurrentUser,
            _ctx.SovereignRepo,
            _ctx.IdEncryption,
            _ctx.Localizer,
            _ctx.UserRepo,
            _ctx.PermissionRepo,
            _ctx.TenantPermissionRepo,
            featureChecker: features,
            quotaCounterService: _quotaCounter,
            credentialUsage: new TenantCredentialUsage(_ctx.CurrentUser, _keys, _tokens)
        );

    private CreateAccountIntegrationItemCommandHandler CreateCreatePatHandler() =>
        new(
            _ctx.CurrentUser,
            _ctx.SovereignRepo,
            _ctx.UnitOfWork,
            _ctx.IdEncryption,
            _ctx.AuditService,
            _ctx.Localizer,
            _ctx.NotificationService,
            _ctx.UserRepo,
            _ctx.PermissionRepo,
            _ctx.TenantPermissionRepo,
            _featureChecker,
            _quotaCounter,
            usage: new TenantCredentialUsage(_ctx.CurrentUser, _keys, _tokens, _locks)
        );

    private static global::Identity.Domain.Entities.User CreateUser(
        Guid id,
        Guid? tenantId,
        bool isSuperUser
    ) =>
        new()
        {
            Id = id,
            TenantId = tenantId,
            IsSuperUser = isSuperUser,
            Username = "user",
            Email = "admin@scripe.org",
            PasswordHash = "hash",
        };
}
