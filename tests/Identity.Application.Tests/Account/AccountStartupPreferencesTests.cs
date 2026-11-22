using System.Text;
using System.Text.Json;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Account;
using Identity.Application.Commands.Menu;
using Identity.Application.DTOs.Account;
using Identity.Application.Queries.Account;
using Identity.Application.Queries.Menu;
using Identity.Application.Services;
using Identity.Application.Tests.TestSupport;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Persistence.Seeding;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace Identity.Application.Tests.Account;

/// <summary>
/// TDD verification for Task 5: clean Workspace("admin") MyAccountGroup boundary,
/// impersonation write blocks, context-keyed StartupPreferencesJson, LRU-50 cap, and UTF-8 4000-byte limit.
/// </summary>
public sealed class AccountStartupPreferencesTests
{
    private readonly SovereignAccountTestContext _ctx = new();

    private static IMenuAccessEvaluationService CreateEvaluationService(
        MenuAccessEvaluationResult evaluation
    )
    {
        var svc = Substitute.For<IMenuAccessEvaluationService>();
        svc.EvaluateForCurrentUserAsync(Arg.Any<CancellationToken>()).Returns(evaluation);
        return svc;
    }

    private static MenuAccessEvaluationResult BuildSampleEvaluation(
        out Workspace crmWorkspace,
        out Workspace lockedVenueWorkspace
    )
    {
        crmWorkspace = new Workspace
        {
            Id = Guid.NewGuid(),
            Key = "crm",
            NameEn = "CRM",
            NameAr = "CRM",
            Type = WorkspaceType.Module,
            ContextScope = WorkspaceContextScope.TenantOnly,
            IsEnabled = true,
            HomeRoute = "/crm",
        };
        lockedVenueWorkspace = new Workspace
        {
            Id = Guid.NewGuid(),
            Key = "venue",
            NameEn = "Venue",
            NameAr = "Venue",
            Type = WorkspaceType.Module,
            ContextScope = WorkspaceContextScope.TenantOnly,
            IsEnabled = true,
            HomeRoute = "/venue",
        };
        var crmLeads = new MenuItem
        {
            Id = Guid.NewGuid(),
            Slug = "crm-leads",
            NameEn = "Leads",
            NameAr = "Leads",
            Href = "/crm/leads",
            Resource = "crm.leads",
            WorkspaceId = crmWorkspace.Id,
            IsActive = true,
        };
        var evalCrm = new EvaluatedWorkspace(crmWorkspace, true, false, null, null, 1, [], []);
        var evalVenue = new EvaluatedWorkspace(
            lockedVenueWorkspace,
            true,
            true,
            "SubscriptionRequired",
            null,
            0,
            [],
            []
        );
        var evalLeads = new EvaluatedMenuItem(
            crmLeads,
            crmWorkspace,
            "crm",
            "/crm/leads",
            MenuAccessState.Authorized,
            null,
            true,
            false,
            false,
            ["view"]
        );
        return new MenuAccessEvaluationResult(
            [evalCrm, evalVenue],
            new Dictionary<Guid, EvaluatedWorkspace>
            {
                [crmWorkspace.Id] = evalCrm,
                [lockedVenueWorkspace.Id] = evalVenue,
            },
            [evalLeads],
            ["/crm/leads"],
            new Dictionary<string, IReadOnlyList<string>> { ["crm"] = ["/crm/leads"] },
            [],
            new HashSet<string>(),
            new Dictionary<Guid, TenantMenuOverride>()
        );
    }

    [Fact]
    public async Task UpdateAccountPreferences_RejectsImpersonatingAdmin_WithForbidden()
    {
        _ctx.CurrentUser.Id.Returns(Guid.NewGuid());
        _ctx.CurrentUser.IsImpersonating.Returns(true);
        _ctx.CurrentUser.ImpersonatorAdminId.Returns(Guid.NewGuid());

        var handler = new UpdateAccountPreferencesCommandHandler(
            _ctx.CurrentUser,
            _ctx.SovereignRepo,
            _ctx.UnitOfWork,
            _ctx.Sender,
            _ctx.Localizer
        );

        var result = await handler.Handle(
            new UpdateAccountPreferencesCommand(
                new UpdateAccountPreferencesRequest(ThemeMode: "light")
            ),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        result.Error.Code.Should().Be(ErrorCodes.ImpersonationWriteForbidden);
        await _ctx
            .SovereignRepo.DidNotReceive()
            .GetOrCreatePreferenceAsync(
                Arg.Any<Guid>(),
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>()
            );
        await _ctx.UnitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ToggleWorkspacePin_RejectsImpersonatingAdmin_WithForbidden()
    {
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns((Guid?)Guid.NewGuid());
        currentUser.IsImpersonating.Returns(true);
        currentUser.ImpersonatorAdminId.Returns((Guid?)Guid.NewGuid());

        var wsRepo = Substitute.For<IWorkspaceRepository>();
        var pinRepo = Substitute.For<IAdminWorkspacePinRepository>();
        var menuRepo = Substitute.For<IMenuItemRepository>();
        var uow = Substitute.For<IIdentityUnitOfWork>();
        var featureChecker = Substitute.For<IFeatureChecker>();

        var handler = new ToggleWorkspacePinCommandHandler(
            currentUser,
            wsRepo,
            pinRepo,
            menuRepo,
            uow,
            featureChecker,
            _ctx.Localizer
        );

        var result = await handler.Handle(
            new ToggleWorkspacePinCommand("crm"),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        result.Error.Code.Should().Be(ErrorCodes.ImpersonationWriteForbidden);
        await wsRepo.DidNotReceive().GetByKeyAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
        await uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public void IdentityMenuProvider_ExcludesMySubscriptionAndMyPlan_AndRequiresPermissionsOnAccountLeaves()
    {
        var allItems = new IdentityMenuProvider()
            .GetMenuItems()
            .SelectMany(g => new[] { g }.Concat(g.Children ?? []))
            .ToList();

        allItems.Should().NotContain(i => i.Slug == "my-subscription" || i.Slug == "my-plan");
        var accountGroup = new IdentityMenuProvider()
            .GetMenuItems()
            .Single(g => g.Slug == "my-account-group");
        accountGroup.Children.Should().NotBeNull();
        accountGroup.Children!.Should().OnlyContain(c => !string.IsNullOrWhiteSpace(c.Resource));
    }

    [Fact]
    public async Task MenuItemSeeder_RetiresLegacySubscriptionAndPlanItems_AndMigratesRoleTargets()
    {
        await using var db = IdentityTestDbContextFactory.Create(tenantId: null);
        var adminWs = new Workspace
        {
            Id = Guid.NewGuid(),
            Key = "admin",
            NameEn = "Administration",
            NameAr = "الإدارة",
            IsEnabled = true,
            IsSystem = true,
        };
        await db.Workspaces.AddAsync(adminWs);
        await db.MenuItems.AddRangeAsync(
            new MenuItem
            {
                Id = Guid.NewGuid(),
                Slug = "my-subscription",
                NameEn = "My Subscription",
                NameAr = "اشتراكي",
                Href = "/my-subscription",
                WorkspaceId = adminWs.Id,
                IsSystem = true,
                IsActive = true,
            },
            new MenuItem
            {
                Id = Guid.NewGuid(),
                Slug = "my-plan",
                NameEn = "My Plan",
                NameAr = "خطتي",
                Href = "/my-plan",
                WorkspaceId = adminWs.Id,
                IsSystem = true,
                IsActive = true,
            }
        );
        var role = new Role
        {
            Id = Guid.NewGuid(),
            NameEn = "Legacy",
            NameAr = "Legacy",
            Code = "LEGACY",
            DefaultLandingTarget = "menu:my-subscription",
            IsLandingEnforced = true,
        };
        await db.Roles.AddAsync(role);
        await db.SaveChangesAsync();

        await MenuItemSeeder.SyncFromProvidersAsync(
            db,
            [new IdentityMenuProvider()],
            NullLogger.Instance,
            CancellationToken.None
        );

        var retiredSub = await db
            .MenuItems.IgnoreQueryFilters()
            .SingleAsync(m => m.Slug == "my-subscription");
        var retiredPlan = await db
            .MenuItems.IgnoreQueryFilters()
            .SingleAsync(m => m.Slug == "my-plan");
        retiredSub.IsDeleted.Should().BeTrue();
        retiredSub.IsActive.Should().BeFalse();
        retiredPlan.IsDeleted.Should().BeTrue();
        retiredPlan.IsActive.Should().BeFalse();

        var migratedRole = await db.Roles.AsNoTracking().SingleAsync(r => r.Id == role.Id);
        migratedRole.DefaultLandingTarget.Should().BeNull();
        migratedRole.IsLandingEnforced.Should().BeFalse();
    }

    [Fact]
    public async Task UpdateAndGetPreferences_IsolateStartupTargetsByServerDerivedContext_AndInvalidateCaches()
    {
        var adminId = Guid.NewGuid();
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();

        var cmd = new UpdateAccountPreferencesCommand(new UpdateAccountPreferencesRequest());
        cmd.CachePrefixesToInvalidate.Should().NotContain("AuthorizedNavigation:");
        cmd.CachePrefixesToInvalidate.Should().Contain("AccountPreferences:");

        var pref = new AdminPreference
        {
            Id = Guid.NewGuid(),
            AdminId = adminId,
            TenantId = tenantA,
            SchemaVersion = 4,
        };

        _ctx.SovereignRepo.GetOrCreatePreferenceAsync(
                adminId,
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(pref);
        _ctx.SovereignRepo.GetPreferenceReadOnlyAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(pref);

        var evaluation = BuildSampleEvaluation(out _, out _);
        var evalSvc = CreateEvaluationService(evaluation);
        var validator = new LandingTargetValidator(
            Substitute.For<IMenuItemRepository>(),
            Substitute.For<IWorkspaceRepository>(),
            _ctx.Localizer
        );
        var getHandler = new GetAccountPreferencesQueryHandler(
            _ctx.CurrentUser,
            _ctx.SovereignRepo,
            _ctx.Localizer
        );
        _ctx.Sender.Send(Arg.Any<GetAccountPreferencesQuery>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
                getHandler.Handle(ci.Arg<GetAccountPreferencesQuery>(), CancellationToken.None)
            );

        var navStampService = Substitute.For<INavigationCacheStampService>();
        var updateHandler = new UpdateAccountPreferencesCommandHandler(
            _ctx.CurrentUser,
            _ctx.SovereignRepo,
            _ctx.UnitOfWork,
            _ctx.Sender,
            _ctx.Localizer,
            validator,
            evalSvc,
            navStampService
        );

        // Save in Tenant A
        _ctx.CurrentUser.Id.Returns(adminId);
        _ctx.CurrentUser.TenantId.Returns(tenantA);
        var resA = await updateHandler.Handle(
            new UpdateAccountPreferencesCommand(
                new UpdateAccountPreferencesRequest(StartupTarget: "workspace:crm")
            ),
            CancellationToken.None
        );

        resA.IsSuccess.Should().BeTrue();
        pref.SchemaVersion.Should().Be(5);
        resA.Value.ActiveContextKey.Should().Be(tenantA.ToString("D"));
        resA.Value.ActiveStartupTarget.Should().Be("workspace:crm");

        // Save different target in Tenant B
        _ctx.CurrentUser.TenantId.Returns(tenantB);
        var resB = await updateHandler.Handle(
            new UpdateAccountPreferencesCommand(
                new UpdateAccountPreferencesRequest(StartupTarget: "menu:crm-leads")
            ),
            CancellationToken.None
        );

        resB.IsSuccess.Should().BeTrue();
        resB.Value.ActiveContextKey.Should().Be(tenantB.ToString("D"));
        resB.Value.ActiveStartupTarget.Should().Be("menu:crm-leads");

        await navStampService.Received(2).BumpUserAsync(adminId, Arg.Any<CancellationToken>());
        await navStampService.DidNotReceive().BumpGlobalAsync(Arg.Any<CancellationToken>());
        await navStampService
            .DidNotReceive()
            .BumpTenantAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());

        // Switch to Platform (null TenantId) -> isolated independent entry ("platform")
        _ctx.CurrentUser.TenantId.Returns((Guid?)null);
        var readPlatform = await getHandler.Handle(
            new GetAccountPreferencesQuery(),
            CancellationToken.None
        );
        readPlatform.Value.ActiveContextKey.Should().Be("platform");
        readPlatform.Value.ActiveStartupTarget.Should().BeNull();

        // Switch back to Tenant A -> Tenant A's target preserved
        _ctx.CurrentUser.TenantId.Returns(tenantA);
        var readA = await getHandler.Handle(
            new GetAccountPreferencesQuery(),
            CancellationToken.None
        );
        readA.Value.ActiveStartupTarget.Should().Be("workspace:crm");

        // Clear Tenant A -> Tenant B remains intact
        var clearA = await updateHandler.Handle(
            new UpdateAccountPreferencesCommand(
                new UpdateAccountPreferencesRequest(ClearStartupTarget: true)
            ),
            CancellationToken.None
        );
        clearA.IsSuccess.Should().BeTrue();
        clearA.Value.ActiveStartupTarget.Should().BeNull();

        _ctx.CurrentUser.TenantId.Returns(tenantB);
        var readBAfterClear = await getHandler.Handle(
            new GetAccountPreferencesQuery(),
            CancellationToken.None
        );
        readBAfterClear.Value.ActiveStartupTarget.Should().Be("menu:crm-leads");
    }

    [Fact]
    public async Task UpdateAccountPreferences_RejectsLockedOrInvalidStartupTarget_AndEnforcesLruAndByteLimit()
    {
        var adminId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        _ctx.CurrentUser.Id.Returns(adminId);
        _ctx.CurrentUser.TenantId.Returns(tenantId);

        var pref = new AdminPreference
        {
            Id = Guid.NewGuid(),
            AdminId = adminId,
            TenantId = tenantId,
            SchemaVersion = 5,
        };
        _ctx.SovereignRepo.GetOrCreatePreferenceAsync(
                adminId,
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(pref);
        _ctx.SovereignRepo.GetPreferenceReadOnlyAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(pref);

        var evaluation = BuildSampleEvaluation(out _, out _);
        var evalSvc = CreateEvaluationService(evaluation);
        var validator = new LandingTargetValidator(
            Substitute.For<IMenuItemRepository>(),
            Substitute.For<IWorkspaceRepository>(),
            _ctx.Localizer
        );
        var getHandler = new GetAccountPreferencesQueryHandler(
            _ctx.CurrentUser,
            _ctx.SovereignRepo,
            _ctx.Localizer
        );
        _ctx.Sender.Send(Arg.Any<GetAccountPreferencesQuery>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
                getHandler.Handle(ci.Arg<GetAccountPreferencesQuery>(), CancellationToken.None)
            );

        var navStampService = Substitute.For<INavigationCacheStampService>();
        var updateHandler = new UpdateAccountPreferencesCommandHandler(
            _ctx.CurrentUser,
            _ctx.SovereignRepo,
            _ctx.UnitOfWork,
            _ctx.Sender,
            _ctx.Localizer,
            validator,
            evalSvc,
            navStampService
        );

        // 1. Locked workspace rejected
        var lockedRes = await updateHandler.Handle(
            new UpdateAccountPreferencesCommand(
                new UpdateAccountPreferencesRequest(StartupTarget: "workspace:venue")
            ),
            CancellationToken.None
        );
        lockedRes.IsFailure.Should().BeTrue();
        lockedRes.Error.Code.Should().Be(ErrorCodes.InvalidLandingTarget);
        await _ctx.UnitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());

        // 2. LRU-50 eviction: pre-populate 50 context entries fitting under 4000 bytes, oldest should be evicted on 51st insert
        var entries = new Dictionary<string, StartupPreferenceEntryDto>(
            StringComparer.OrdinalIgnoreCase
        );
        var oldestKey = "ctx-00";
        entries[oldestKey] = new StartupPreferenceEntryDto(
            "hub",
            new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc)
        );
        for (var i = 1; i < 50; i++)
        {
            entries[$"ctx-{i:D2}"] = new StartupPreferenceEntryDto(
                "hub",
                new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddMinutes(i)
            );
        }
        pref.StartupPreferencesJson = JsonSerializer.Serialize(
            entries,
            new JsonSerializerOptions(JsonSerializerDefaults.Web)
        );

        var lruRes = await updateHandler.Handle(
            new UpdateAccountPreferencesCommand(
                new UpdateAccountPreferencesRequest(StartupTarget: "workspace:crm")
            ),
            CancellationToken.None
        );
        lruRes.IsSuccess.Should().BeTrue();
        var updatedMap = JsonSerializer.Deserialize<Dictionary<string, StartupPreferenceEntryDto>>(
            pref.StartupPreferencesJson!,
            new JsonSerializerOptions(JsonSerializerDefaults.Web)
        )!;
        updatedMap.Count.Should().Be(50);
        updatedMap.Should().NotContainKey(oldestKey);
        updatedMap.Should().ContainKey(tenantId.ToString("D"));

        // 3. > 4000 UTF-8 bytes rejection
        var longEntries = new Dictionary<string, StartupPreferenceEntryDto>(
            StringComparer.OrdinalIgnoreCase
        );
        var longMenuTarget = "menu:" + new string('a', 100);
        for (var i = 0; i < 20; i++)
        {
            longEntries[Guid.NewGuid().ToString("D")] = new StartupPreferenceEntryDto(
                longMenuTarget,
                new DateTime(2026, 2, 1, 0, 0, 0, DateTimeKind.Utc).AddMinutes(i)
            );
        }
        var bloatedJson = JsonSerializer.Serialize(
            longEntries,
            new JsonSerializerOptions(JsonSerializerDefaults.Web)
        );
        Encoding.UTF8.GetByteCount(bloatedJson).Should().BeGreaterThan(3900);
        Encoding.UTF8.GetByteCount(bloatedJson).Should().BeLessThanOrEqualTo(4000);
        pref.StartupPreferencesJson = bloatedJson;
        _ctx.UnitOfWork.ClearReceivedCalls();

        // Adding another context entry pushes UTF-8 byte count > 4000 (only 26 entries < 50 LRU limit!)
        var overflowRes = await updateHandler.Handle(
            new UpdateAccountPreferencesCommand(
                new UpdateAccountPreferencesRequest(StartupTarget: "workspace:crm")
            ),
            CancellationToken.None
        );
        overflowRes.IsFailure.Should().BeTrue();
        overflowRes.Error.Type.Should().Be(ErrorType.Validation);
        pref.StartupPreferencesJson.Should().Be(bloatedJson);
        await _ctx.UnitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
