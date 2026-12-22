using System.Text.Json;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.RowLevelSecurity;
using Core.Domain.Entities;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.Database;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Account;
using Identity.Application.Commands.Tenant;
using Identity.Application.DTOs.Account;
using Identity.Application.DTOs.Tenant;
using Identity.Application.Queries.Account;
using Identity.Application.Queries.Tenant;
using Identity.Application.Services;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using TestCommon.Authorization;

namespace Identity.Application.Tests.Account;

/// <summary>
/// Unit and EF Core persistence tests for <c>BE-825-S1</c> (<c>SCRIPE-825</c>):
/// <c>AdminPreference.{HighContrastEnabled, FontSizeScale}</c>, real IANA <c>OperatingTimezone</c>
/// validation, <c>TenantSettings.OverviewLayoutJson</c> (<c>WGT-DEC-02</c>), and governed
/// <c>VenueOperatorScopeMode</c> (<c>VETO-825-05</c> / <c>VETO-825-06</c>).
/// </summary>
public sealed class AccountAndOverviewPreferencesTests
{
    private static ILocalizer CreateLocalizer()
    {
        var l = Substitute.For<ILocalizer>();
        l[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        l.NotFound(Arg.Any<string>()).Returns(ci => $"{ci.Arg<string>()} not found");
        return l;
    }

    [Theory]
    [InlineData("xs")]
    [InlineData("small")]
    [InlineData("medium")]
    [InlineData("large")]
    [InlineData("xl")]
    public void FontSizeScale_AllowsGovernedFiveStepScale(string scale)
    {
        var validator = new UpdateAccountPreferencesCommandValidator();
        var result = validator.Validate(
            new UpdateAccountPreferencesCommand(
                new UpdateAccountPreferencesRequest(FontSizeScale: scale)
            )
        );
        result.IsValid.Should().BeTrue();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("default")]
    [InlineData("huge")]
    [InlineData("18px")]
    public void FontSizeScale_RejectsBlankAndUnknownValues(string scale)
    {
        var validator = new UpdateAccountPreferencesCommandValidator();
        var result = validator.Validate(
            new UpdateAccountPreferencesCommand(
                new UpdateAccountPreferencesRequest(FontSizeScale: scale)
            )
        );
        result.IsValid.Should().BeFalse();
    }

    [Theory]
    [InlineData("Africa/Cairo", true)]
    [InlineData("UTC", true)]
    [InlineData("Etc/UTC", true)]
    [InlineData("Asia/Riyadh", true)]
    [InlineData("America/New_York", true)]
    [InlineData("Europe/London", true)]
    [InlineData("Egypt Standard Time", false)]
    [InlineData("Invalid/Zone", false)]
    [InlineData("Mars/Olympus", false)]
    [InlineData("../../etc/passwd", false)]
    public void OperatingTimezone_ValidatesRealIanaIdentifiers(string tz, bool expectedValid)
    {
        var validator = new UpdateAccountPreferencesCommandValidator();
        var result = validator.Validate(
            new UpdateAccountPreferencesCommand(
                new UpdateAccountPreferencesRequest(OperatingTimezone: tz)
            )
        );
        result.IsValid.Should().Be(expectedValid);
    }

    [Fact]
    public async Task AccountPreferences_HighContrastAndFontSizeScale_EnforceImpersonationAndRowVersion()
    {
        var adminId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var currentUser = FakeCurrentUser.Authenticated().ForTenant(tenantId).WithId(adminId);
        var localizer = CreateLocalizer();

        var existing = new UserPreference
        {
            Id = Guid.NewGuid(),
            AdminId = adminId,
            TenantId = tenantId,
            HighContrastEnabled = false,
            FontSizeScale = "medium",
        };
        existing.AdvanceRowVersion();

        var repo = Substitute.For<ISovereignAccountRepository>();
        repo.GetPreferenceReadOnlyAsync(adminId, Arg.Any<CancellationToken>()).Returns(existing);
        repo.GetOrCreatePreferenceTrackedAsync(
                adminId,
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns((existing, true));
        var uow = Substitute.For<IIdentityUnitOfWork>();
        var getHandler = new GetAccountPreferencesQueryHandler(currentUser, repo, localizer);
        var sender = Substitute.For<ISender>();
        sender
            .Send(Arg.Any<GetAccountPreferencesQuery>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
                getHandler.Handle(ci.Arg<GetAccountPreferencesQuery>(), CancellationToken.None)
            );

        var putHandler = new UpdateAccountPreferencesCommandHandler(
            currentUser,
            repo,
            uow,
            sender,
            localizer
        );

        // 1. Missing RowVersion when updating HighContrastEnabled or FontSizeScale -> 409
        var missingRv = await putHandler.Handle(
            new UpdateAccountPreferencesCommand(
                new UpdateAccountPreferencesRequest(HighContrastEnabled: true, FontSizeScale: "xl")
            ),
            CancellationToken.None
        );
        missingRv.IsFailure.Should().BeTrue();
        missingRv.Error.Code.Should().Be(ErrorCodes.ConcurrencyConflict);
        existing.HighContrastEnabled.Should().BeFalse();
        existing.FontSizeScale.Should().Be("medium");

        // 2. Valid RowVersion updates both fields cleanly
        var ok = await putHandler.Handle(
            new UpdateAccountPreferencesCommand(
                new UpdateAccountPreferencesRequest(
                    HighContrastEnabled: true,
                    FontSizeScale: "large"
                )
                {
                    RowVersion = existing.RowVersion,
                }
            ),
            CancellationToken.None
        );
        ok.IsSuccess.Should().BeTrue();
        ok.Value.HighContrastEnabled.Should().BeTrue();
        ok.Value.FontSizeScale.Should().Be("large");

        // 3. Impersonating caller is rejected with 403
        var impersonator = Substitute.For<ICurrentUser>();
        impersonator.Id.Returns(adminId);
        impersonator.TenantId.Returns(tenantId);
        impersonator.IsImpersonating.Returns(true);
        var impHandler = new UpdateAccountPreferencesCommandHandler(
            impersonator,
            repo,
            uow,
            sender,
            localizer
        );
        var impRes = await impHandler.Handle(
            new UpdateAccountPreferencesCommand(
                new UpdateAccountPreferencesRequest(HighContrastEnabled: false)
                {
                    RowVersion = existing.RowVersion,
                }
            ),
            CancellationToken.None
        );
        impRes.IsFailure.Should().BeTrue();
        impRes.Error.Code.Should().Be(ErrorCodes.ImpersonationWriteForbidden);
    }

    [Fact]
    public void OverviewLayoutPolicyHelper_EnforcesSemanticAllowlistBoundsAndSafeSettings()
    {
        var barElement = JsonSerializer.SerializeToElement("bar");
        var valid = OverviewLayoutPolicyHelper.ValidateAndCanonicalize(
            new UpdateTenantOverviewLayoutRequest(
                Version: 1,
                Widgets:
                [
                    new("w-hero", "heroBanner", 12, true, "Club Command"),
                    new("w-kpi", "kpiCards", 12, true),
                    new(
                        "w-charts",
                        "activityCharts",
                        8,
                        true,
                        Settings: new Dictionary<string, JsonElement> { ["chartType"] = barElement }
                    ),
                ]
            )
        );
        valid.IsSuccess.Should().BeTrue();
        valid.Value.Widgets.Should().HaveCount(3);
        valid.Value.CanonicalJson.Should().Contain("\"chartType\":\"bar\"");

        // Unknown widget ID
        OverviewLayoutPolicyHelper
            .ValidateAndCanonicalize(
                new UpdateTenantOverviewLayoutRequest(Widgets: [new("w-evil", "rawHtmlWidget", 12)])
            )
            .IsFailure.Should()
            .BeTrue();

        // Duplicate singleton widget
        OverviewLayoutPolicyHelper
            .ValidateAndCanonicalize(
                new UpdateTenantOverviewLayoutRequest(
                    Widgets: [new("w-1", "heroBanner", 12), new("w-2", "heroBanner", 12)]
                )
            )
            .IsFailure.Should()
            .BeTrue();

        // Out-of-bounds colSpan for heroBanner (min=4) and non-grid span 5
        OverviewLayoutPolicyHelper
            .ValidateAndCanonicalize(
                new UpdateTenantOverviewLayoutRequest(Widgets: [new("w-1", "heroBanner", 3)])
            )
            .IsFailure.Should()
            .BeTrue();
        OverviewLayoutPolicyHelper
            .ValidateAndCanonicalize(
                new UpdateTenantOverviewLayoutRequest(Widgets: [new("w-1", "needsAttention", 5)])
            )
            .IsFailure.Should()
            .BeTrue();

        // Unsafe script title
        OverviewLayoutPolicyHelper
            .ValidateAndCanonicalize(
                new UpdateTenantOverviewLayoutRequest(
                    Widgets:
                    [
                        new("w-1", "heroBanner", 12, CustomTitle: "<script>alert(1)</script>"),
                    ]
                )
            )
            .IsFailure.Should()
            .BeTrue();

        // Arbitrary renderer settings blob rejected
        OverviewLayoutPolicyHelper
            .ValidateAndCanonicalize(
                new UpdateTenantOverviewLayoutRequest(
                    Widgets:
                    [
                        new(
                            "w-kpi",
                            "kpiCards",
                            12,
                            Settings: new Dictionary<string, JsonElement>
                            {
                                ["css"] = JsonSerializer.SerializeToElement("display:none"),
                            }
                        ),
                    ]
                )
            )
            .IsFailure.Should()
            .BeTrue();

        // Oversized payload > 10,000 UTF-8 bytes rejected
        var oversized = new string('x', 10_050);
        OverviewLayoutPolicyHelper
            .ValidateAndCanonicalize(
                new UpdateTenantOverviewLayoutRequest(OverviewLayoutJson: oversized)
            )
            .IsFailure.Should()
            .BeTrue();

        // Providing both widgets and overviewLayoutJson rejected
        OverviewLayoutPolicyHelper
            .ValidateAndCanonicalize(
                new UpdateTenantOverviewLayoutRequest(
                    Widgets: [],
                    OverviewLayoutJson: """{"version":1,"widgets":[]}"""
                )
            )
            .IsFailure.Should()
            .BeTrue();

        // Unknown top-level JSON field rejected via JsonUnmappedMemberHandling.Disallow
        OverviewLayoutPolicyHelper
            .ValidateAndCanonicalize(
                new UpdateTenantOverviewLayoutRequest(
                    OverviewLayoutJson: """{"version":1,"widgets":[],"evil":"x"}"""
                )
            )
            .IsFailure.Should()
            .BeTrue();
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(GetCurrentTenantOverviewLayoutQueryHandler),
        "tenant_settings.view and active tenant context gate overview layout reads"
    )]
    [AuthorizationRefusal(
        typeof(UpdateCurrentTenantOverviewLayoutCommandHandler),
        "tenant_settings.update, non-impersonated caller, and active tenant context gate overview layout writes"
    )]
    public async Task OverviewLayoutHandlers_EnforceRbacImpersonationConcurrencyAndAudit()
    {
        var tenantId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        var localizer = CreateLocalizer();

        var tenant = new Tenant
        {
            Id = tenantId,
            Name = "Ahly Club",
            Code = "AHLY",
            Settings = new TenantSettings { TenantId = tenantId },
        };
        tenant.Settings.AdvanceRowVersion();
        var initialRv = tenant.Settings.RowVersion!;

        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo
            .GetByIdWithSettingsReadOnlyAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(tenant);
        tenantRepo.GetByIdWithSettingsAsync(tenantId, Arg.Any<CancellationToken>()).Returns(tenant);

        var customRepo = Substitute.For<ICustomizationRepository>();
        AuditLog? stagedAudit = null;
        customRepo
            .StageAuditOutboxAsync(
                Arg.Do<AuditLog>(a => stagedAudit = a),
                Arg.Any<CancellationToken>()
            )
            .Returns(Task.CompletedTask);
        var uow = Substitute.For<IIdentityUnitOfWork>();

        // Missing tenant_settings.view -> 403 on read
        var noPermUser = FakeCurrentUser.Authenticated().ForTenant(tenantId).WithId(adminId);
        var getDenied = await new GetCurrentTenantOverviewLayoutQueryHandler(
            tenantRepo,
            noPermUser,
            localizer
        ).Handle(new GetCurrentTenantOverviewLayoutQuery(), CancellationToken.None);
        getDenied.IsFailure.Should().BeTrue();
        getDenied.Error.Code.Should().Be(ErrorCodes.Forbidden);

        // Missing active tenant context -> 403 on read
        var noTenantUser = Substitute.For<ICurrentUser>();
        noTenantUser.EffectiveTenantId.Returns((Guid?)null);
        var getNoTenant = await new GetCurrentTenantOverviewLayoutQueryHandler(
            tenantRepo,
            noTenantUser,
            localizer
        ).Handle(new GetCurrentTenantOverviewLayoutQuery(), CancellationToken.None);
        getNoTenant.IsFailure.Should().BeTrue();
        getNoTenant.Error.Code.Should().Be(ErrorCodes.Forbidden);

        var viewer = FakeCurrentUser
            .Authenticated()
            .ForTenant(tenantId)
            .WithId(adminId)
            .WithPermissions("tenant_settings.view");
        var getRes = await new GetCurrentTenantOverviewLayoutQueryHandler(
            tenantRepo,
            viewer,
            localizer
        ).Handle(new GetCurrentTenantOverviewLayoutQuery(), CancellationToken.None);
        getRes.IsSuccess.Should().BeTrue();
        getRes.Value.Widgets.Should().BeEmpty();
        getRes.Value.RowVersion.Should().Equal(initialRv);

        var req = new UpdateTenantOverviewLayoutRequest(
            Version: 1,
            Widgets: [new("w-1", "heroBanner", 12, true, "Overview")],
            RowVersion: initialRv
        );

        // Missing tenant_settings.update -> 403
        var denied = await new UpdateCurrentTenantOverviewLayoutCommandHandler(
            tenantRepo,
            viewer,
            uow,
            localizer
        ).Handle(
            new UpdateCurrentTenantOverviewLayoutCommand(req, initialRv),
            CancellationToken.None
        );
        denied.IsFailure.Should().BeTrue();
        denied.Error.Code.Should().Be(ErrorCodes.Forbidden);

        // Impersonation -> 403
        var imp = Substitute.For<ICurrentUser>();
        imp.EffectiveTenantId.Returns(tenantId);
        imp.IsImpersonating.Returns(true);
        var impDenied = await new UpdateCurrentTenantOverviewLayoutCommandHandler(
            tenantRepo,
            imp,
            uow,
            localizer
        ).Handle(
            new UpdateCurrentTenantOverviewLayoutCommand(req, initialRv),
            CancellationToken.None
        );
        impDenied.IsFailure.Should().BeTrue();
        impDenied.Error.Code.Should().Be(ErrorCodes.ImpersonationWriteForbidden);

        // Stale RowVersion -> 409
        var editor = FakeCurrentUser
            .Authenticated()
            .ForTenant(tenantId)
            .WithId(adminId)
            .WithPermissions("tenant_settings.update");
        var stale = await new UpdateCurrentTenantOverviewLayoutCommandHandler(
            tenantRepo,
            editor,
            uow,
            localizer,
            customizationRepository: customRepo
        ).Handle(
            new UpdateCurrentTenantOverviewLayoutCommand(
                req with
                {
                    RowVersion = Guid.NewGuid().ToByteArray(),
                }
            ),
            CancellationToken.None
        );
        stale.IsFailure.Should().BeTrue();
        stale.Error.Code.Should().Be(ErrorCodes.ConcurrencyConflict);

        // Valid save -> persists canonical JSON, advances RowVersion, stages audit log
        var ok = await new UpdateCurrentTenantOverviewLayoutCommandHandler(
            tenantRepo,
            editor,
            uow,
            localizer,
            customizationRepository: customRepo
        ).Handle(
            new UpdateCurrentTenantOverviewLayoutCommand(req, initialRv),
            CancellationToken.None
        );
        ok.IsSuccess.Should().BeTrue();
        ok.Value.Widgets.Should().ContainSingle(w => w.WidgetId == "heroBanner");
        tenant.Settings.OverviewLayoutJson.Should().Contain("heroBanner");
        ok.Value.RowVersion.Should().NotBeNull();
        ok.Value.RowVersion!.SequenceEqual(initialRv).Should().BeFalse();
        stagedAudit.Should().NotBeNull();
        stagedAudit!.EventType.Should().Be("Tenant.OverviewLayoutUpdated");
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(GetCurrentTenantVenueScopeModeQueryHandler),
        "tenant_settings.view and active tenant context gate venue scope mode reads"
    )]
    [AuthorizationRefusal(
        typeof(UpdateCurrentTenantVenueScopeModeCommandHandler),
        "tenant_security_policy.update, non-impersonated caller, and active tenant context gate venue scope mode writes"
    )]
    public async Task VenueScopeModeHandlers_RequireSecurityPolicyPermission_BlockImpersonation_AndAudit()
    {
        var tenantId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        var localizer = CreateLocalizer();

        var tenant = new Tenant
        {
            Id = tenantId,
            Name = "Venue Club",
            Code = "VCLUB",
            Settings = new TenantSettings
            {
                TenantId = tenantId,
                VenueOperatorScopeMode = VenueOperatorScopeMode.TenantWide,
            },
        };
        tenant.Settings.AdvanceRowVersion();
        var initialRv = tenant.Settings.RowVersion!;

        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo
            .GetByIdWithSettingsReadOnlyAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(tenant);
        tenantRepo.GetByIdWithSettingsAsync(tenantId, Arg.Any<CancellationToken>()).Returns(tenant);

        var customRepo = Substitute.For<ICustomizationRepository>();
        AuditLog? stagedAudit = null;
        customRepo
            .StageAuditOutboxAsync(
                Arg.Do<AuditLog>(a => stagedAudit = a),
                Arg.Any<CancellationToken>()
            )
            .Returns(Task.CompletedTask);
        var uow = Substitute.For<IIdentityUnitOfWork>();

        // Missing tenant_settings.view -> 403 on read
        var noPermUser = FakeCurrentUser.Authenticated().ForTenant(tenantId).WithId(adminId);
        var getDenied = await new GetCurrentTenantVenueScopeModeQueryHandler(
            tenantRepo,
            noPermUser,
            localizer
        ).Handle(new GetCurrentTenantVenueScopeModeQuery(), CancellationToken.None);
        getDenied.IsFailure.Should().BeTrue();
        getDenied.Error.Code.Should().Be(ErrorCodes.Forbidden);

        // Missing active tenant context -> 403 on read
        var noTenantUser = Substitute.For<ICurrentUser>();
        noTenantUser.EffectiveTenantId.Returns((Guid?)null);
        var getNoTenant = await new GetCurrentTenantVenueScopeModeQueryHandler(
            tenantRepo,
            noTenantUser,
            localizer
        ).Handle(new GetCurrentTenantVenueScopeModeQuery(), CancellationToken.None);
        getNoTenant.IsFailure.Should().BeTrue();
        getNoTenant.Error.Code.Should().Be(ErrorCodes.Forbidden);

        // Branding-only admin (tenant_settings.update) cannot change VenueOperatorScopeMode
        var brandingAdmin = FakeCurrentUser
            .Authenticated()
            .ForTenant(tenantId)
            .WithId(adminId)
            .WithPermissions("tenant_settings.view", "tenant_settings.update");

        var getRes = await new GetCurrentTenantVenueScopeModeQueryHandler(
            tenantRepo,
            brandingAdmin,
            localizer
        ).Handle(new GetCurrentTenantVenueScopeModeQuery(), CancellationToken.None);
        getRes.IsSuccess.Should().BeTrue();
        getRes.Value.VenueOperatorScopeMode.Should().Be(VenueOperatorScopeMode.TenantWide);

        var forbidden = await new UpdateCurrentTenantVenueScopeModeCommandHandler(
            tenantRepo,
            brandingAdmin,
            uow,
            localizer
        ).Handle(
            new UpdateCurrentTenantVenueScopeModeCommand(
                VenueOperatorScopeMode.Restricted,
                initialRv
            ),
            CancellationToken.None
        );
        forbidden.IsFailure.Should().BeTrue();
        forbidden.Error.Code.Should().Be(ErrorCodes.Forbidden);

        // Security policy admin with valid RowVersion updates cleanly + stages audit
        var secAdmin = FakeCurrentUser
            .Authenticated()
            .ForTenant(tenantId)
            .WithId(adminId)
            .WithPermissions("tenant_security_policy.update");
        var ok = await new UpdateCurrentTenantVenueScopeModeCommandHandler(
            tenantRepo,
            secAdmin,
            uow,
            localizer,
            customizationRepository: customRepo
        ).Handle(
            new UpdateCurrentTenantVenueScopeModeCommand(
                VenueOperatorScopeMode.Restricted,
                initialRv
            ),
            CancellationToken.None
        );
        ok.IsSuccess.Should().BeTrue();
        ok.Value.VenueOperatorScopeMode.Should().Be(VenueOperatorScopeMode.Restricted);
        tenant.Settings.VenueOperatorScopeMode.Should().Be(VenueOperatorScopeMode.Restricted);
        stagedAudit.Should().NotBeNull();
        stagedAudit!.EventType.Should().Be("Tenant.SecurityPolicyUpdated");
    }

    [Fact]
    public async Task SqlitePersistence_RoundtripsNewAdminPreferenceAndTenantSettingsColumns()
    {
        await using var conn = new SqliteConnection("DataSource=:memory:");
        await conn.OpenAsync();
        var options = new DbContextOptionsBuilder<SqlServerIdentityDbContext>()
            .UseSqlite(conn)
            .Options;
        var sysUser = FakeCurrentUser.SystemProtectedAdmin().WithId(Guid.NewGuid());
        var tenantId = Guid.NewGuid();
        var adminId = Guid.NewGuid();

        await using (
            var db = new SqlServerIdentityDbContext(
                options,
                new DatabaseOptions { Provider = "SqlServer" },
                sysUser
            )
        )
        {
            await db.Database.EnsureCreatedAsync();
            db.Tenants.Add(
                new Tenant
                {
                    Id = tenantId,
                    Name = "Test Club",
                    Code = "TCLUB",
                }
            );
            db.Users.Add(
                new global::Identity.Domain.Entities.User
                {
                    Id = adminId,
                    TenantId = tenantId,
                    Username = "prefs.admin",
                    Email = "prefs@club.test",
                    PasswordHash = "hash",
                }
            );
            db.TenantSettings.Add(
                new TenantSettings
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    OverviewLayoutJson = """{"version":1,"widgets":[]}""",
                }
            );
            db.AdminPreferences.Add(
                new UserPreference
                {
                    Id = Guid.NewGuid(),
                    AdminId = adminId,
                    TenantId = tenantId,
                    HighContrastEnabled = true,
                    FontSizeScale = "xl",
                }
            );
            await db.SaveChangesAsync();
        }

        await using (
            var verifyDb = new SqlServerIdentityDbContext(
                options,
                new DatabaseOptions { Provider = "SqlServer" },
                sysUser
            )
        )
        {
            var pref = await verifyDb.AdminPreferences.IgnoreQueryFilters().SingleAsync();
            pref.HighContrastEnabled.Should().BeTrue();
            pref.FontSizeScale.Should().Be("xl");

            var settings = await verifyDb.TenantSettings.IgnoreQueryFilters().SingleAsync();
            settings.OverviewLayoutJson.Should().Be("""{"version":1,"widgets":[]}""");
        }
    }

    [Fact]
    public async Task ChildTenant_InheritsSettingsOnRead_RefusesLayoutOnlyFork_AndRootInitializesCleanly()
    {
        var parentId = Guid.NewGuid();
        var childId = Guid.NewGuid();
        var rootId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        var localizer = CreateLocalizer();

        var parentLayout =
            """{"version":1,"widgets":[{"id":"w-hero","widgetId":"heroBanner","colSpan":12,"visible":true,"customTitle":"HQ Command"}]}""";
        var inheritedSettings = new TenantSettings
        {
            TenantId = parentId,
            VenueOperatorScopeMode = VenueOperatorScopeMode.Restricted,
            OverviewLayoutJson = parentLayout,
        };
        var child = new Tenant
        {
            Id = childId,
            ParentTenantId = parentId,
            Name = "Branch Academy",
            Code = "BRANCH",
            Settings = null,
        };
        child.AdvanceRowVersion();
        var childRv = child.RowVersion!;

        var root = new Tenant
        {
            Id = rootId,
            ParentTenantId = null,
            Name = "Root Club",
            Code = "ROOT",
            Settings = null,
        };
        root.AdvanceRowVersion();
        var rootRv = root.RowVersion!;

        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo
            .GetByIdWithSettingsReadOnlyAsync(childId, Arg.Any<CancellationToken>())
            .Returns(child);
        tenantRepo.GetByIdWithSettingsAsync(childId, Arg.Any<CancellationToken>()).Returns(child);
        tenantRepo.GetByIdWithSettingsAsync(rootId, Arg.Any<CancellationToken>()).Returns(root);

        var secPolicy = Substitute.For<ISecurityPolicyService>();
        secPolicy
            .GetEffectiveTenantSettingsAsync(childId, Arg.Any<CancellationToken>())
            .Returns(inheritedSettings);

        var viewer = FakeCurrentUser
            .Authenticated()
            .ForTenant(childId)
            .WithId(adminId)
            .WithPermissions("tenant_settings.view", "tenant_settings.update");

        // 1. Child read inherits parent OverviewLayoutJson + Restricted VenueOperatorScopeMode while returning child RowVersion
        var layoutRead = await new GetCurrentTenantOverviewLayoutQueryHandler(
            tenantRepo,
            viewer,
            localizer,
            secPolicy
        ).Handle(new GetCurrentTenantOverviewLayoutQuery(), CancellationToken.None);
        layoutRead.IsSuccess.Should().BeTrue();
        layoutRead.Value.Widgets.Should().ContainSingle(w => w.WidgetId == "heroBanner");
        layoutRead.Value.RowVersion.Should().Equal(childRv);

        var venueRead = await new GetCurrentTenantVenueScopeModeQueryHandler(
            tenantRepo,
            viewer,
            localizer,
            secPolicy
        ).Handle(new GetCurrentTenantVenueScopeModeQuery(), CancellationToken.None);
        venueRead.IsSuccess.Should().BeTrue();
        venueRead.Value.VenueOperatorScopeMode.Should().Be(VenueOperatorScopeMode.Restricted);
        venueRead.Value.RowVersion.Should().Equal(childRv);

        // 2. Child layout-only save refuses to fork inherited parent auth/venue policy (409)
        var uow = Substitute.For<IIdentityUnitOfWork>();
        var childWrite = await new UpdateCurrentTenantOverviewLayoutCommandHandler(
            tenantRepo,
            viewer,
            uow,
            localizer
        ).Handle(
            new UpdateCurrentTenantOverviewLayoutCommand(
                new UpdateTenantOverviewLayoutRequest(
                    Version: 1,
                    Widgets: [new("w-kpi", "kpiCards", 12)],
                    RowVersion: childRv
                ),
                childRv
            ),
            CancellationToken.None
        );
        childWrite.IsFailure.Should().BeTrue();
        childWrite.Error.Code.Should().Be("Tenant.LocalSettingsRequired");
        child.Settings.Should().BeNull();

        // 3. Tenantless Platform Admin updating root tenant triggers PlatformCrossTenant RLS elevation
        var platformAdmin = Substitute.For<ICurrentUser>();
        platformAdmin.Id.Returns(adminId);
        platformAdmin.ClaimTenantId.Returns((Guid?)null);
        platformAdmin.EffectiveTenantId.Returns(rootId);
        platformAdmin.IsAdmin.Returns(true);
        platformAdmin.IsImpersonating.Returns(false);
        platformAdmin.HasPermission("tenant_settings.update").Returns(true);
        platformAdmin.CanAccessTenant(rootId).Returns(true);

        var rls = Substitute.For<IRlsElevationScope>();
        var rootWrite = await new UpdateCurrentTenantOverviewLayoutCommandHandler(
            tenantRepo,
            platformAdmin,
            uow,
            localizer,
            rlsElevation: rls
        ).Handle(
            new UpdateCurrentTenantOverviewLayoutCommand(
                new UpdateTenantOverviewLayoutRequest(
                    Version: 1,
                    Widgets: [new("w-kpi", "kpiCards", 12)],
                    RowVersion: rootRv
                ),
                rootRv
            ),
            CancellationToken.None
        );
        rootWrite.IsSuccess.Should().BeTrue();
        root.Settings.Should().NotBeNull();
        root.Settings!.OverviewLayoutJson.Should().Contain("kpiCards");
        rls.Received(1)
            .Begin(
                RlsElevationReason.PlatformCrossTenant,
                "UpdateCurrentTenantOverviewLayoutCommandHandler.Persist"
            );
    }

    [Fact]
    public void ParseForRead_FiltersTamperedLegacyRows_AndEmitsCanonicalSanitizedJson()
    {
        var tamperedJson =
            """{"version":1,"widgets":[{"id":"bad-1","widgetId":"heroBanner","colSpan":12,"visible":true,"customTitle":"<script>alert(1)</script>"},{"id":"bad-2","widgetId":"kpiCards","colSpan":5,"visible":true},{"id":"ok-hero","widgetId":"heroBanner","colSpan":12,"visible":true,"customTitle":"Safe Hero"},{"id":"bad-3","widgetId":"kpiCards","colSpan":12,"visible":true,"settings":{"css":"display:none"}}]}""";

        var (version, widgets, canonicalJson) = OverviewLayoutPolicyHelper.ParseForRead(
            tamperedJson
        );
        version.Should().Be(1);
        widgets.Should().ContainSingle(w => w.Id == "ok-hero" && w.WidgetId == "heroBanner");
        canonicalJson.Should().NotBeNull();
        canonicalJson.Should().NotContain("<script>");
        canonicalJson.Should().NotContain("display:none");
        canonicalJson.Should().Contain("Safe Hero");

        var (_, emptyWidgets, emptyCanonical) = OverviewLayoutPolicyHelper.ParseForRead(
            """{"version":1,"widgets":[{"id":"bad-1","widgetId":"rawHtml","colSpan":12}]}"""
        );
        emptyWidgets.Should().BeEmpty();
        emptyCanonical.Should().BeNull();
    }
}
