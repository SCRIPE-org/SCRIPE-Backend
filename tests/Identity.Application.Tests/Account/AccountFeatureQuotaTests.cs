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
    private readonly IQuotaCounterService _quotaCounter = Substitute.For<IQuotaCounterService>();

    [Fact]
    public async Task GetAccountContext_PlatformAdmin_ShouldKeepExternalSsoEnabledEvenWithoutLinks()
    {
        var adminId = Guid.NewGuid();
        var admin = CreateAdmin(adminId, tenantId: null, isSuperAdmin: true);
        SetupContextMocks(adminId, admin, idps: []);

        var handler = CreateContextHandler();
        var withoutIdps = await handler.Handle(
            new GetAccountContextQuery(),
            CancellationToken.None
        );

        Assert.True(withoutIdps.IsSuccess);
        Assert.NotNull(withoutIdps.Value.FeatureFlags);
        Assert.True(withoutIdps.Value.FeatureFlags!.IntegrationsEnabled);
        Assert.True(withoutIdps.Value.FeatureFlags.TwoFactorEnabled);
        // Catch-22 fix: Platform Admin never hides the Enterprise SSO capability just because\n        // zero providers are linked yet — the Account Console renders real DB providers or an empty state.\n        Assert.True(withoutIdps.Value.FeatureFlags.ExternalSsoEnabled);
        Assert.True(withoutIdps.Value.FeatureFlags.VacationDelegationEnabled);
        Assert.False(withoutIdps.Value.FeatureFlags.PlanAndQuotasEnabled);

        SetupContextMocks(
            adminId,
            admin,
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
    public async Task GetAccountContext_TenantAdmin_ShouldComputeAccurateEditionFlags(
        bool integrationsOn,
        bool twoFactorOn,
        bool ssoOn,
        bool delegationOn,
        bool expectedDelegation
    )
    {
        var adminId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var admin = CreateAdmin(adminId, tenantId, isSuperAdmin: false);
        SetupContextMocks(adminId, admin, idps: []);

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
        var adminId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var admin = CreateAdmin(adminId, tenantId, isSuperAdmin: false);
        _ctx.CurrentUser.Id.Returns(adminId);
        _ctx.CurrentUser.TenantId.Returns(tenantId);
        _ctx.AdminRepo.GetByIdAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);
        _ctx.PasskeyRepo.GetByAdminIdAsync(adminId, Arg.Any<CancellationToken>()).Returns([]);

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
            _ctx.AdminRepo,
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
            _ctx.AdminRepo,
            tfa,
            _ctx.UnitOfWork,
            _ctx.AuditService,
            _ctx.Localizer,
            _featureChecker
        );
        var confirmHandler = new Confirm2FACommandHandler(
            _ctx.AdminRepo,
            tfa,
            _ctx.UnitOfWork,
            _ctx.AuditService,
            _ctx.Localizer,
            _ctx.NotificationService,
            _featureChecker
        );

        var enableRes = await enableHandler.Handle(
            new Enable2FACommand(adminId),
            CancellationToken.None
        );
        var confirmRes = await confirmHandler.Handle(
            new Confirm2FACommand(adminId, "123456"),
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
        var adminId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var admin = CreateAdmin(adminId, tenantId, isSuperAdmin: false);
        SetupIntegrationsActor(adminId, tenantId, admin);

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
        _ctx.SovereignRepo.GetPersonalAccessTokensAsync(adminId, Arg.Any<CancellationToken>())
            .Returns([]);

        var queryHandler = CreateIntegrationsHandler();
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
        var adminId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var admin = CreateAdmin(adminId, tenantId, isSuperAdmin: false);
        SetupIntegrationsActor(adminId, tenantId, admin);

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
                UserId = adminId,
                TenantId = tenantId,
                Name = "P1",
                TokenPrefix = "scr_pat_1",
                TokenHash = "h1",
                ExpiresAtUtc = DateTime.UtcNow.AddDays(30),
            },
            new()
            {
                Id = Guid.NewGuid(),
                UserId = adminId,
                TenantId = tenantId,
                Name = "P2",
                TokenPrefix = "scr_pat_2",
                TokenHash = "h2",
                ExpiresAtUtc = DateTime.UtcNow.AddDays(30),
            },
        };
        _ctx.SovereignRepo.GetPersonalAccessTokensAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(activePats);

        var quotaFull = await createHandler.Handle(
            new CreateAccountIntegrationItemCommand(
                new CreateAccountIntegrationItemRequest("PAT", "Overflow PAT", ["analytics.read"])
            ),
            CancellationToken.None
        );
        Assert.True(quotaFull.IsFailure);
        Assert.Equal(ErrorCodes.QuotaExceeded, quotaFull.Error.Code);

        // 3. Under limit (1/2) -> succeeds and increments counter; revoke decrements counter
        _ctx.SovereignRepo.GetPersonalAccessTokensAsync(adminId, Arg.Any<CancellationToken>())
            .Returns([activePats[0]]);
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
                adminId,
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

    private void SetupContextMocks(
        Guid adminId,
        global::Identity.Domain.Entities.User admin,
        IReadOnlyList<UserIdentityProviderLinkReadModel> idps
    )
    {
        _ctx.CurrentUser.Id.Returns(adminId);
        _ctx.CurrentUser.TenantId.Returns(admin.TenantId);
        _ctx.AdminRepo.GetWithRolesAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);
        _ctx.RefreshTokenRepo.GetActiveByAdminIdAsync(adminId, Arg.Any<CancellationToken>())
            .Returns([]);
        _ctx.PasskeyRepo.GetByAdminIdAsync(adminId, Arg.Any<CancellationToken>()).Returns([]);
        _ctx.SovereignRepo.GetIdentityProvidersWithLinksAsync(
                adminId,
                null,
                Arg.Any<CancellationToken>()
            )
            .Returns(idps);
    }

    private void SetupIntegrationsActor(
        Guid adminId,
        Guid tenantId,
        global::Identity.Domain.Entities.User admin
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
        admin.UserRoles =
        [
            new UserRole
            {
                UserId = adminId,
                RoleId = roleId,
                TenantId = tenantId,
                IsActive = true,
                Role = role,
            },
        ];

        _ctx.CurrentUser.Id.Returns(adminId);
        _ctx.CurrentUser.TenantId.Returns(tenantId);
        _ctx.CurrentUser.Permissions.Returns([
            "crm.leads.write",
            "venue.bookings.read",
            "analytics.read",
        ]);
        _ctx.AdminRepo.GetWithRolesAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);
        _ctx.SovereignRepo.GetIdentityProvidersWithLinksAsync(
                adminId,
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
            _ctx.AdminRepo,
            _ctx.RefreshTokenRepo,
            _ctx.PasskeyRepo,
            _ctx.SovereignRepo,
            _ctx.SudoService,
            _ctx.Mapper,
            _ctx.Localizer,
            featureChecker: _featureChecker
        );

    private GetAccountIntegrationsQueryHandler CreateIntegrationsHandler() =>
        new(
            _ctx.CurrentUser,
            _ctx.SovereignRepo,
            _ctx.IdEncryption,
            _ctx.Localizer,
            _ctx.AdminRepo,
            _ctx.PermissionRepo,
            _ctx.TenantPermissionRepo,
            featureChecker: _featureChecker,
            quotaCounterService: _quotaCounter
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
            _ctx.AdminRepo,
            _ctx.PermissionRepo,
            _ctx.TenantPermissionRepo,
            _featureChecker,
            _quotaCounter
        );

    private static global::Identity.Domain.Entities.User CreateAdmin(
        Guid id,
        Guid? tenantId,
        bool isSuperAdmin
    ) =>
        new()
        {
            Id = id,
            TenantId = tenantId,
            IsSuperAdmin = isSuperAdmin,
            Username = "admin",
            Email = "admin@scripe.org",
            PasswordHash = "hash",
        };
}
