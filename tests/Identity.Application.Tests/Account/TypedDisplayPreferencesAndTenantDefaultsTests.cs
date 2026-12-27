using System.Reflection;
using System.Text.Json;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.RowLevelSecurity;
using Core.Infrastructure.Services;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Account;
using Identity.Application.Commands.Tenant;
using Identity.Application.DTOs.Account;
using Identity.Application.DTOs.Tenant;
using Identity.Application.Queries.Account;
using Identity.Application.Queries.Tenant;
using Identity.Application.Services;
using Identity.Application.Validation;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.DataExchange;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using NSubstitute;
using TestCommon.Authorization;

namespace Identity.Application.Tests.Account;

/// <summary>
/// Unit, contract, security-boundary, and migration-invariant tests for typed personal workstation
/// preferences (<see cref="UserPreference.SidebarCollapsedByDefault"/>), typed tenant display defaults
/// (<see cref="TenantSettings.DefaultThemeMode"/>, <see cref="TenantSettings.DefaultLanguage"/>,
/// <see cref="TenantSettings.DefaultSidebarCollapsed"/>, <see cref="TenantSettings.AllowUserPreferenceOverride"/>,
/// <see cref="TenantSettings.AllowedUserPreferencePathsJson"/>), legacy fallback compatibility,
/// pre-authentication branding isolation, and hard security/audit/migration locks.
/// </summary>
public sealed class TypedDisplayPreferencesAndTenantDefaultsTests
{
    private static ILocalizer CreateLocalizer()
    {
        var l = Substitute.For<ILocalizer>();
        l[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        l[Arg.Any<string>(), Arg.Any<object>()].Returns(ci => ci.Arg<string>());
        l.NotFound(Arg.Any<string>()).Returns(ci => $"{ci.Arg<string>()} not found");
        l.Entity(Arg.Any<string>()).Returns(ci => ci.Arg<string>());
        return l;
    }

    private static EffectiveSecurityPolicyDto CreateDefaultEffectiveSecurityPolicy(
        Guid? tenantId = null
    ) =>
        new(
            tenantId,
            new PasswordPolicyDto(8, 128, true, false, true, false, null, 5, true),
            new LockoutPolicyDto(5, 15),
            new MfaPolicyDto(false),
            new SessionPolicyDto(15, 7, 30, null),
            new VerificationPolicyDto(10, 30, 5, 1, 5, 60)
        );

    [Fact]
    public async Task AccountPreferences_SidebarCollapsedByDefault_EnforcesRowVersionConcurrencyImpersonationAndRoundtrip()
    {
        var userId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var currentUser = FakeCurrentUser.Authenticated().ForTenant(tenantId).WithId(userId);
        var localizer = CreateLocalizer();

        // 1. Default read when no preference row exists -> SidebarCollapsedByDefault = false
        var emptyRepo = Substitute.For<ISovereignAccountRepository>();
        emptyRepo
            .GetPreferenceReadOnlyAsync(userId, Arg.Any<CancellationToken>())
            .Returns((UserPreference?)null);
        var defaultRead = await new GetAccountPreferencesQueryHandler(
            currentUser,
            emptyRepo,
            localizer
        ).Handle(new GetAccountPreferencesQuery(), CancellationToken.None);
        defaultRead.IsSuccess.Should().BeTrue();
        defaultRead.Value!.SidebarCollapsedByDefault.Should().BeFalse();

        // 2. Existing preference row requires valid matching RowVersion when mutating SidebarCollapsedByDefault
        var existing = new UserPreference
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            TenantId = tenantId,
            SidebarCollapsedByDefault = false,
        };
        existing.AdvanceRowVersion();
        var initialRv = existing.RowVersion!.ToArray();

        var repo = Substitute.For<ISovereignAccountRepository>();
        repo.GetPreferenceReadOnlyAsync(userId, Arg.Any<CancellationToken>()).Returns(existing);
        repo.GetOrCreatePreferenceTrackedAsync(
                userId,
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

        // Missing RowVersion -> 409 ConcurrencyConflict
        var missingRv = await putHandler.Handle(
            new UpdateAccountPreferencesCommand(
                new UpdateAccountPreferencesRequest(SidebarCollapsedByDefault: true)
            ),
            CancellationToken.None
        );
        missingRv.IsFailure.Should().BeTrue();
        missingRv.Error.Code.Should().Be(ErrorCodes.ConcurrencyConflict);
        existing.SidebarCollapsedByDefault.Should().BeFalse();

        // Stale RowVersion -> 409 ConcurrencyConflict
        var staleRv = await putHandler.Handle(
            new UpdateAccountPreferencesCommand(
                new UpdateAccountPreferencesRequest(SidebarCollapsedByDefault: true)
                {
                    RowVersion = Guid.NewGuid().ToByteArray(),
                }
            ),
            CancellationToken.None
        );
        staleRv.IsFailure.Should().BeTrue();
        staleRv.Error.Code.Should().Be(ErrorCodes.ConcurrencyConflict);
        existing.SidebarCollapsedByDefault.Should().BeFalse();

        // Valid RowVersion -> updates to true, advances RowVersion, roundtrips cleanly
        var updateTrue = await putHandler.Handle(
            new UpdateAccountPreferencesCommand(
                new UpdateAccountPreferencesRequest(SidebarCollapsedByDefault: true)
                {
                    RowVersion = initialRv,
                }
            ),
            CancellationToken.None
        );
        updateTrue.IsSuccess.Should().BeTrue();
        updateTrue.Value!.SidebarCollapsedByDefault.Should().BeTrue();
        existing.SidebarCollapsedByDefault.Should().BeTrue();
        existing.RowVersion!.SequenceEqual(initialRv).Should().BeFalse();

        // Toggle back to false with updated RowVersion
        var secondRv = existing.RowVersion!.ToArray();
        var updateFalse = await putHandler.Handle(
            new UpdateAccountPreferencesCommand(
                new UpdateAccountPreferencesRequest(SidebarCollapsedByDefault: false)
                {
                    RowVersion = secondRv,
                }
            ),
            CancellationToken.None
        );
        updateFalse.IsSuccess.Should().BeTrue();
        updateFalse.Value!.SidebarCollapsedByDefault.Should().BeFalse();

        // Impersonation -> 403 ImpersonationWriteForbidden
        var impersonator = Substitute.For<ICurrentUser>();
        impersonator.Id.Returns(userId);
        impersonator.TenantId.Returns(tenantId);
        impersonator.IsImpersonating.Returns(true);

        var impResult = await new UpdateAccountPreferencesCommandHandler(
            impersonator,
            repo,
            uow,
            sender,
            localizer
        ).Handle(
            new UpdateAccountPreferencesCommand(
                new UpdateAccountPreferencesRequest(SidebarCollapsedByDefault: true)
                {
                    RowVersion = existing.RowVersion,
                }
            ),
            CancellationToken.None
        );
        impResult.IsFailure.Should().BeTrue();
        impResult.Error.Code.Should().Be(ErrorCodes.ImpersonationWriteForbidden);
    }

    [Fact]
    public async Task CurrentTenantSettings_TypedDisplayDefaults_RoundtripNormalizedValues_AndOverrideStaleLegacyFlags()
    {
        var tenantId = Guid.NewGuid();
        var settings = new TenantSettings
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            DashboardThemeJson = """{"theme":"dark","language":"ar","sidebarCollapsed":true}""",
            AllowUserThemeOverride = true,
            AllowedUserSettingsJson = """["appearance.theme"]""",
        };
        var initialRv = settings.RowVersion!.ToArray();
        var tenant = new Tenant
        {
            Id = tenantId,
            Code = "ahly",
            Name = "Al-Ahly SC",
            IsActive = true,
            Settings = settings,
        };

        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo.GetByIdWithSettingsAsync(tenantId, Arg.Any<CancellationToken>()).Returns(tenant);
        tenantRepo
            .GetByIdWithSettingsReadOnlyAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(tenant);

        var secPolicy = Substitute.For<ISecurityPolicyService>();
        secPolicy
            .GetEffectivePolicyAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(CreateDefaultEffectiveSecurityPolicy());

        var customRepo = Substitute.For<ICustomizationRepository>();
        var uow = Substitute.For<IIdentityUnitOfWork>();
        var localizer = CreateLocalizer();
        var user = FakeCurrentUser
            .Authenticated()
            .WithId(Guid.NewGuid())
            .ForTenant(tenantId)
            .WithPermissions("tenant_settings.update", "tenant_settings.view");

        var updateHandler = new UpdateCurrentTenantSettingsCommandHandler(
            tenantRepo,
            customRepo,
            user,
            uow,
            localizer
        );

        // Stale RowVersion fails closed with 409
        var stale = await updateHandler.Handle(
            new UpdateCurrentTenantSettingsCommand(DefaultThemeMode: "light")
            {
                RowVersion = Guid.NewGuid().ToByteArray(),
            },
            CancellationToken.None
        );
        stale.IsFailure.Should().BeTrue();
        stale.Error.Code.Should().Be(ErrorCodes.ConcurrencyConflict);

        // Valid typed write normalizes case, persists explicit false over stale legacy true, and mirrors aliases
        var updateRes = await updateHandler.Handle(
            new UpdateCurrentTenantSettingsCommand(
                DefaultThemeMode: " LIGHT ",
                DefaultLanguage: " EN ",
                DefaultSidebarCollapsed: false,
                AllowUserPreferenceOverride: false,
                AllowedUserPreferencePathsJson: """["appearance.language","layout.density"]"""
            )
            {
                RowVersion = initialRv,
            },
            CancellationToken.None
        );

        updateRes.IsSuccess.Should().BeTrue();
        settings.DefaultThemeMode.Should().Be("light");
        settings.DefaultLanguage.Should().Be("en");
        settings.DefaultSidebarCollapsed.Should().Be(false);
        settings.AllowUserPreferenceOverride.Should().Be(false);
        settings.AllowUserThemeOverride.Should().BeFalse();
        settings
            .AllowedUserPreferencePathsJson.Should()
            .Be("""["appearance.language","layout.density"]""");
        settings
            .AllowedUserSettingsJson.Should()
            .Be("""["appearance.language","layout.density"]""");

        var readRes = await new GetCurrentTenantSettingsQueryHandler(
            tenantRepo,
            customRepo,
            secPolicy,
            user,
            localizer
        ).Handle(new GetCurrentTenantSettingsQuery(), CancellationToken.None);

        readRes.IsSuccess.Should().BeTrue();
        readRes.Value!.DefaultThemeMode.Should().Be("light");
        readRes.Value.DefaultLanguage.Should().Be("en");
        readRes.Value.DefaultSidebarCollapsed.Should().BeFalse();
        readRes.Value.AllowUserPreferenceOverride.Should().BeFalse();
        readRes.Value.AllowUserThemeOverride.Should().BeFalse();
        readRes
            .Value.AllowedUserPreferencePathsJson.Should()
            .Be("""["appearance.language","layout.density"]""");
        readRes
            .Value.AllowedUserSettingsJson.Should()
            .Be("""["appearance.language","layout.density"]""");
    }

    [Fact]
    public async Task DrilldownTenantSettings_TypedDisplayDefaults_RoundtripAndPreserveCompatibilityAliasSymmetry()
    {
        var tenantId = Guid.NewGuid();
        var encTenantId = "enc_target_tenant";
        var settings = new TenantSettings
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            AllowUserPreferenceOverride = true,
            AllowUserThemeOverride = false,
            AllowedUserPreferencePathsJson = """["appearance.theme"]""",
            AllowedUserSettingsJson = null,
        };
        var tenant = new Tenant
        {
            Id = tenantId,
            Code = "zamalek",
            Name = "Zamalek SC",
            IsActive = true,
            Settings = settings,
        };

        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo.GetByIdWithSettingsAsync(tenantId, Arg.Any<CancellationToken>()).Returns(tenant);
        tenantRepo
            .GetByIdWithSettingsReadOnlyAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(tenant);

        var enc = Substitute.For<IIdEncryptionService>();
        enc.TryDecrypt(encTenantId).Returns(tenantId);

        var dataScope = Substitute.For<IDataScopeService>();
        dataScope
            .GetAccessibleTenantIdsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<Guid>?)null);

        var secPolicy = Substitute.For<ISecurityPolicyService>();
        secPolicy
            .GetEffectivePolicyAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(CreateDefaultEffectiveSecurityPolicy());

        var platformUser = FakeCurrentUser
            .SystemProtectedUser()
            .WithId(Guid.NewGuid())
            .WithPermissions("tenants.view", "tenants.update", "tenant_settings.view");

        // 1. Typed-only row projects symmetric compatibility aliases on both GetTenantSettings and GetCurrentTenantSettings
        var getDrilldown = new GetTenantSettingsQueryHandler(
            tenantRepo,
            secPolicy,
            enc,
            dataScope,
            platformUser,
            CreateLocalizer()
        );
        var initialRead = await getDrilldown.Handle(
            new GetTenantSettingsQuery(encTenantId),
            CancellationToken.None
        );
        initialRead.IsSuccess.Should().BeTrue();
        initialRead.Value!.AllowUserPreferenceOverride.Should().BeTrue();
        initialRead.Value.AllowUserThemeOverride.Should().BeTrue();
        initialRead.Value.AllowedUserPreferencePathsJson.Should().Be("""["appearance.theme"]""");
        initialRead.Value.AllowedUserSettingsJson.Should().Be("""["appearance.theme"]""");

        var currentRead = await new GetCurrentTenantSettingsQueryHandler(
            tenantRepo,
            Substitute.For<ICustomizationRepository>(),
            secPolicy,
            FakeCurrentUser
                .Authenticated()
                .WithId(Guid.NewGuid())
                .ForTenant(tenantId)
                .WithPermissions("tenant_settings.view"),
            CreateLocalizer()
        ).Handle(new GetCurrentTenantSettingsQuery(), CancellationToken.None);
        currentRead.IsSuccess.Should().BeTrue();
        currentRead.Value!.AllowedUserSettingsJson.Should().Be("""["appearance.theme"]""");

        // 2. Drilldown UpdateTenantSettingsCommand writes typed defaults cleanly
        var updateDrilldown = new UpdateTenantSettingsCommandHandler(
            tenantRepo,
            enc,
            dataScope,
            Substitute.For<IIdentityUnitOfWork>(),
            Substitute.For<IPublisher>(),
            platformUser,
            CreateLocalizer()
        );
        var upd = await updateDrilldown.Handle(
            new UpdateTenantSettingsCommand(
                encTenantId,
                DefaultThemeMode: "system",
                DefaultLanguage: "ar",
                DefaultSidebarCollapsed: true,
                AllowUserPreferenceOverride: true,
                AllowedUserPreferencePathsJson: """["appearance.theme","appearance.language"]"""
            ),
            CancellationToken.None
        );
        upd.IsSuccess.Should().BeTrue();

        var afterRead = await getDrilldown.Handle(
            new GetTenantSettingsQuery(encTenantId),
            CancellationToken.None
        );
        afterRead.IsSuccess.Should().BeTrue();
        afterRead.Value!.DefaultThemeMode.Should().Be("system");
        afterRead.Value.DefaultLanguage.Should().Be("ar");
        afterRead.Value.DefaultSidebarCollapsed.Should().BeTrue();
    }

    [Fact]
    public async Task SystemUser_TypedDisplayDefaults_PersistIntoRetainedSystemDashboardThemeJson_AndRejectInvalidValues()
    {
        var sysSettings = new SystemSettings
        {
            Id = Guid.NewGuid(),
            DefaultCompanyName = "SCRIPE Platform",
            DashboardThemeJson =
                """{"theme":"dark","customPrimaryColor":"#C6FF00","_schemaVersion":1}""",
        };

        var customRepo = Substitute.For<ICustomizationRepository>();
        customRepo.GetSystemSettingsAsync(Arg.Any<CancellationToken>()).Returns(sysSettings);

        var secPolicy = Substitute.For<ISecurityPolicyService>();
        secPolicy
            .GetEffectivePolicyAsync(null, Arg.Any<CancellationToken>())
            .Returns(CreateDefaultEffectiveSecurityPolicy());

        var uow = Substitute.For<IIdentityUnitOfWork>();
        var localizer = CreateLocalizer();
        var sysAdmin = FakeCurrentUser
            .SystemProtectedUser()
            .WithId(Guid.NewGuid())
            .WithPermissions("system_settings.update", "system_settings.view");

        var updateHandler = new UpdateCurrentTenantSettingsCommandHandler(
            Substitute.For<ITenantRepository>(),
            customRepo,
            sysAdmin,
            uow,
            localizer
        );

        // Negative check: invalid typed theme or language fails closed without persisting
        var badTheme = await updateHandler.Handle(
            new UpdateCurrentTenantSettingsCommand(DefaultThemeMode: "neon"),
            CancellationToken.None
        );
        badTheme.IsFailure.Should().BeTrue();
        badTheme.Error.Code.Should().Be(ErrorCodes.ValidationFailed);

        var badLang = await updateHandler.Handle(
            new UpdateCurrentTenantSettingsCommand(DefaultLanguage: "fr"),
            CancellationToken.None
        );
        badLang.IsFailure.Should().BeTrue();
        badLang.Error.Code.Should().Be(ErrorCodes.ValidationFailed);

        // Positive check: typed-only payload merges into SystemSettings.DashboardThemeJson and reads back
        var ok = await updateHandler.Handle(
            new UpdateCurrentTenantSettingsCommand(
                DefaultThemeMode: " LIGHT ",
                DefaultLanguage: " AR ",
                DefaultSidebarCollapsed: true
            ),
            CancellationToken.None
        );
        ok.IsSuccess.Should().BeTrue();

        var sysRead = await new GetCurrentTenantSettingsQueryHandler(
            Substitute.For<ITenantRepository>(),
            customRepo,
            secPolicy,
            sysAdmin,
            localizer
        ).Handle(new GetCurrentTenantSettingsQuery(), CancellationToken.None);

        sysRead.IsSuccess.Should().BeTrue();
        sysRead.Value!.Mode.Should().Be("system");
        sysRead.Value.DefaultThemeMode.Should().Be("light");
        sysRead.Value.DefaultLanguage.Should().Be("ar");
        sysRead.Value.DefaultSidebarCollapsed.Should().BeTrue();
        sysSettings.DashboardThemeJson.Should().Contain("\"#C6FF00\"");
    }

    [Theory]
    [InlineData("", "en", null)]
    [InlineData("   ", "en", null)]
    [InlineData("solarized", "en", null)]
    [InlineData("<script>", "en", null)]
    [InlineData("dark", "", null)]
    [InlineData("dark", "   ", null)]
    [InlineData("dark", "fr", null)]
    [InlineData("dark", "en-US", null)]
    [InlineData("dark", "ar-SA", null)]
    [InlineData("dark", "en", "{not-valid-json")]
    [InlineData("dark", "en", "123")]
    [InlineData("dark", "en", """{"unexpected":true}""")]
    [InlineData("dark", "en", """["<script>alert(1)</script>"]""")]
    public async Task TenantDisplayDefaults_ValidatorsAndHandlers_RejectInvalidThemeLanguageAndAllowlistJson(
        string? themeMode,
        string? language,
        string? allowedPathsJson
    )
    {
        var currentCmd = new UpdateCurrentTenantSettingsCommand(
            DefaultThemeMode: themeMode,
            DefaultLanguage: language,
            AllowedUserPreferencePathsJson: allowedPathsJson
        );
        var drilldownCmd = new UpdateTenantSettingsCommand(
            "enc_tenant",
            DefaultThemeMode: themeMode,
            DefaultLanguage: language,
            AllowedUserPreferencePathsJson: allowedPathsJson
        );

        // If themeMode or language is invalid, FluentValidation rejects directly;
        // if JSON structure/content is invalid, handler sanitizer rejects fail-closed with ValidationFailed.
        if (allowedPathsJson is null)
        {
            new UpdateCurrentTenantSettingsCommandValidator()
                .Validate(currentCmd)
                .IsValid.Should()
                .BeFalse();
            new UpdateTenantSettingsCommandValidator()
                .Validate(drilldownCmd)
                .IsValid.Should()
                .BeFalse();
        }

        var tenantId = Guid.NewGuid();
        var settings = new TenantSettings
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            DefaultThemeMode = "dark",
            DefaultLanguage = "en",
        };
        var tenant = new Tenant
        {
            Id = tenantId,
            Code = "club",
            Name = "Club",
            IsActive = true,
            Settings = settings,
        };
        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo.GetByIdWithSettingsAsync(tenantId, Arg.Any<CancellationToken>()).Returns(tenant);
        var uow = Substitute.For<IIdentityUnitOfWork>();

        var handler = new UpdateCurrentTenantSettingsCommandHandler(
            tenantRepo,
            Substitute.For<ICustomizationRepository>(),
            FakeCurrentUser
                .Authenticated()
                .WithId(Guid.NewGuid())
                .ForTenant(tenantId)
                .WithPermissions("tenant_settings.update"),
            uow,
            CreateLocalizer()
        );

        var res = await handler.Handle(currentCmd, CancellationToken.None);
        res.IsFailure.Should().BeTrue();
        res.Error.Code.Should().Be(ErrorCodes.ValidationFailed);
        await uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task LegacyTenantSettings_WhenTypedColumnsAreUnset_FallBackToLegacyJsonAndEnforceOverridePolicy()
    {
        var tenantId = Guid.NewGuid();
        var legacySettings = new TenantSettings
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            DefaultThemeMode = null,
            DefaultLanguage = null,
            DefaultSidebarCollapsed = null,
            AllowUserPreferenceOverride = null,
            AllowedUserPreferencePathsJson = null,
            DashboardThemeJson = """{"theme":"light","language":"ar","sidebarCollapsed":true}""",
            AllowUserThemeOverride = true,
            AllowedUserSettingsJson = """["appearance.theme"]""",
        };
        var tenant = new Tenant
        {
            Id = tenantId,
            Code = "legacy-club",
            Name = "Legacy Club",
            IsActive = true,
            Settings = legacySettings,
        };

        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo.GetByIdWithSettingsAsync(tenantId, Arg.Any<CancellationToken>()).Returns(tenant);
        tenantRepo
            .GetByIdWithSettingsReadOnlyAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(tenant);

        var secPolicy = Substitute.For<ISecurityPolicyService>();
        secPolicy
            .GetEffectivePolicyAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(CreateDefaultEffectiveSecurityPolicy());

        var currentRead = await new GetCurrentTenantSettingsQueryHandler(
            tenantRepo,
            Substitute.For<ICustomizationRepository>(),
            secPolicy,
            FakeCurrentUser
                .Authenticated()
                .WithId(Guid.NewGuid())
                .ForTenant(tenantId)
                .WithPermissions("tenant_settings.view"),
            CreateLocalizer()
        ).Handle(new GetCurrentTenantSettingsQuery(), CancellationToken.None);

        currentRead.IsSuccess.Should().BeTrue();
        currentRead.Value!.DefaultThemeMode.Should().Be("light");
        currentRead.Value.DefaultLanguage.Should().Be("ar");
        currentRead.Value.DefaultSidebarCollapsed.Should().BeTrue();
        currentRead.Value.AllowUserPreferenceOverride.Should().BeTrue();
        currentRead.Value.AllowUserThemeOverride.Should().BeTrue();
        currentRead.Value.AllowedUserPreferencePathsJson.Should().Be("""["appearance.theme"]""");
        currentRead.Value.AllowedUserSettingsJson.Should().Be("""["appearance.theme"]""");

        // UserSettingsOverridePolicyHelper honors legacy allowlist symmetrically (nested + flat)
        // and forbids non-allowlisted paths in either vocabulary.
        var allowedNestedErr = await UserSettingsOverridePolicyHelper.ValidateOverridePolicyAsync(
            tenantId,
            """{"appearance":{"theme":"dark"}}""",
            featureChecker: null,
            tenantRepo,
            CancellationToken.None
        );
        allowedNestedErr.Should().BeNull();

        var allowedFlatErr = await UserSettingsOverridePolicyHelper.ValidateOverridePolicyAsync(
            tenantId,
            """{"theme":"dark"}""",
            featureChecker: null,
            tenantRepo,
            CancellationToken.None
        );
        allowedFlatErr.Should().BeNull();

        var disallowedNestedErr =
            await UserSettingsOverridePolicyHelper.ValidateOverridePolicyAsync(
                tenantId,
                """{"appearance":{"fontSize":"xl"}}""",
                featureChecker: null,
                tenantRepo,
                CancellationToken.None
            );
        disallowedNestedErr.Should().NotBeNull();
        disallowedNestedErr!.Code.Should().Be(ErrorCodes.Forbidden);

        var disallowedFlatErr = await UserSettingsOverridePolicyHelper.ValidateOverridePolicyAsync(
            tenantId,
            """{"fontSize":"xl"}""",
            featureChecker: null,
            tenantRepo,
            CancellationToken.None
        );
        disallowedFlatErr.Should().NotBeNull();
        disallowedFlatErr!.Code.Should().Be(ErrorCodes.Forbidden);
    }

    [Fact]
    public void DashboardThemeJsonValidator_NormalizesLogicalPreferenceContainers_AndFailsClosedOnUnsafeNestedContent()
    {
        var validNested = DashboardThemeJsonValidator.TryValidateStrict(
            """{"appearance":{"theme":"dark"},"layout":{"density":"compact","sidebarCollapsed":true}}"""
        );
        validNested.IsValid.Should().BeTrue();
        validNested.SanitizedJson.Should().NotBeNull();

        using (var doc = System.Text.Json.JsonDocument.Parse(validNested.SanitizedJson!))
        {
            doc.RootElement.GetProperty("theme").GetString().Should().Be("dark");
            doc.RootElement.GetProperty("spacingSize").GetString().Should().Be("compact");
            doc.RootElement.GetProperty("sidebarCollapsed").GetBoolean().Should().BeTrue();
            doc.RootElement.TryGetProperty("appearance", out _).Should().BeFalse();
            doc.RootElement.TryGetProperty("layout", out _).Should().BeFalse();
        }

        // Explicit top-level flat key takes precedence over nested logical alias
        var precedenceRes = DashboardThemeJsonValidator.TryValidateStrict(
            """{"appearance":{"theme":"dark"},"theme":"light"}"""
        );
        precedenceRes.IsValid.Should().BeTrue();
        using (var doc = System.Text.Json.JsonDocument.Parse(precedenceRes.SanitizedJson!))
        {
            doc.RootElement.GetProperty("theme").GetString().Should().Be("light");
        }

        var unsafeKeyRes = DashboardThemeJsonValidator.TryValidateStrict(
            """{"appearance":{"customCss":"body{}","theme":"dark"}}"""
        );
        unsafeKeyRes.IsValid.Should().BeFalse();

        var unsafeValueRes = DashboardThemeJsonValidator.TryValidateStrict(
            """{"appearance":{"theme":"javascript:alert(1)"}}"""
        );
        unsafeValueRes.IsValid.Should().BeFalse();

        var nonScalarRes = DashboardThemeJsonValidator.TryValidateStrict(
            """{"appearance":{"theme":{"nested":true}}}"""
        );
        nonScalarRes.IsValid.Should().BeFalse();
    }

    [Fact]
    public async Task PreAuthAndCrossTenantProjections_FailClosed_WithZeroDraftOrOverridePolicyLeak()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var tenant = new Tenant
        {
            Id = tenantA,
            Name = "Al-Ahly Sporting Club",
            Code = "ahly",
            IsActive = true,
            IsDeleted = false,
            Settings = new TenantSettings
            {
                TenantId = tenantA,
                CompanyName = "Al-Ahly SC",
                DefaultThemeMode = "light",
                DefaultLanguage = "ar",
                DefaultSidebarCollapsed = true,
                AllowUserPreferenceOverride = false,
                AllowUserThemeOverride = false,
                AllowedUserPreferencePathsJson = """["appearance.theme"]""",
                AllowedUserSettingsJson = """["appearance.theme"]""",
                DashboardThemeJson =
                    """{"theme":"dark","language":"en","sidebarCollapsed":false}""",
                LoginBrandingJson = """{"themeMode":"dark"}""",
                DraftBrandingJson = """{"logoUrl":"https://draft.example/secret-leak.png"}""",
                IsSafeMode = false,
            },
        };

        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo.GetByIdWithSettingsAsync(tenantA, Arg.Any<CancellationToken>()).Returns(tenant);

        var domainRepo = Substitute.For<ITenantDomainRepository>();
        domainRepo
            .GetByDomainAsync("login.ahly.example", Arg.Any<CancellationToken>())
            .Returns(
                new TenantDomain
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantA,
                    Domain = "login.ahly.example",
                    IsVerified = true,
                    IsActive = true,
                    IsDeleted = false,
                    Tenant = tenant,
                }
            );

        var enc = Substitute.For<IIdEncryptionService>();
        enc.Encrypt(tenantA).Returns("enc_ahly");
        enc.TryDecrypt("enc_tenant_b").Returns(tenantB);

        var publicHandler = new ResolveTenantByDomainQueryHandler(
            tenantRepo,
            domainRepo,
            Substitute.For<ICustomizationRepository>(),
            Substitute.For<ISecurityPolicyService>(),
            enc,
            CreateLocalizer(),
            Substitute.For<IHostEnvironment>()
        );
        var authBrandingHandler = new GetCurrentTenantBrandingQueryHandler(
            tenantRepo,
            Substitute.For<ICustomizationRepository>(),
            Substitute.For<ISecurityPolicyService>(),
            enc,
            new ConfigurationBuilder().Build(),
            FakeCurrentUser.Authenticated().ForTenant(tenantA).WithId(Guid.NewGuid())
        );

        // 1. Pre-auth (/customization/resolve): typed display defaults win, zero draft/override policy leak
        var pubRes = await publicHandler.Handle(
            new ResolveTenantByDomainQuery("login.ahly.example", null),
            CancellationToken.None
        );
        pubRes.IsSuccess.Should().BeTrue();
        pubRes.Value!.DefaultThemeMode.Should().Be("light");
        pubRes.Value.DefaultLanguage.Should().Be("ar");
        pubRes.Value.DefaultSidebarCollapsed.Should().BeTrue();
        pubRes.Value.GovernedThemeMode.Should().Be("light");
        pubRes.Value.DraftBrandingJson.Should().BeNull();
        pubRes.Value.AllowedUserPreferencePathsJson.Should().BeNull();
        pubRes.Value.AllowedUserSettingsJson.Should().BeNull();
        pubRes.Value.AllowUserPreferenceOverride.Should().BeTrue();
        pubRes.Value.AllowUserThemeOverride.Should().BeTrue();

        // 2. Authenticated (/customization/branding): exposes enforced override policy & allowlist, zero draft leak
        var authRes = await authBrandingHandler.Handle(
            new GetCurrentTenantBrandingQuery(),
            CancellationToken.None
        );
        authRes.IsSuccess.Should().BeTrue();
        authRes.Value!.AllowUserPreferenceOverride.Should().BeFalse();
        authRes.Value.AllowUserThemeOverride.Should().BeFalse();
        authRes.Value.AllowedUserPreferencePathsJson.Should().Be("""["appearance.theme"]""");
        authRes.Value.AllowedUserSettingsJson.Should().Be("""["appearance.theme"]""");
        authRes.Value.DraftBrandingJson.Should().BeNull();

        // 3. SafeMode on pre-auth clears tenant display defaults & custom features fail-closed
        tenant.Settings.IsSafeMode = true;
        var safeRes = await publicHandler.Handle(
            new ResolveTenantByDomainQuery("login.ahly.example", null),
            CancellationToken.None
        );
        safeRes.IsSuccess.Should().BeTrue();
        safeRes.Value!.IsSafeMode.Should().BeTrue();
        safeRes.Value.DefaultThemeMode.Should().BeNull();
        safeRes.Value.DefaultLanguage.Should().BeNull();
        safeRes.Value.DefaultSidebarCollapsed.Should().BeFalse();
        safeRes.Value.GovernedThemeMode.Should().Be("system");
        safeRes.Value.CustomFeaturesJson.Should().BeNull();

        // 4. Cross-tenant GetTenantSettingsQuery fails closed with 404 (zero cross-tenant existence oracle)
        var scopedDataScope = Substitute.For<IDataScopeService>();
        scopedDataScope
            .GetAccessibleTenantIdsAsync("tenants.view", Arg.Any<CancellationToken>())
            .Returns(new List<Guid> { tenantA });

        var crossTenantCaller = FakeCurrentUser
            .Authenticated()
            .WithId(Guid.NewGuid())
            .ForTenant(tenantA)
            .WithPermissions("tenants.view");

        var rlsElevation = Substitute.For<IRlsElevationScope>();
        var crossRes = await new GetTenantSettingsQueryHandler(
            tenantRepo,
            Substitute.For<ISecurityPolicyService>(),
            enc,
            scopedDataScope,
            crossTenantCaller,
            CreateLocalizer(),
            rlsElevation
        ).Handle(new GetTenantSettingsQuery("enc_tenant_b"), CancellationToken.None);

        crossRes.IsFailure.Should().BeTrue();
        crossRes.Error.Code.Should().Be(ErrorCodes.NotFound);
        await tenantRepo
            .DidNotReceive()
            .GetByIdWithSettingsAsync(tenantB, Arg.Any<CancellationToken>());
        rlsElevation.DidNotReceiveWithAnyArgs().Begin(default, Arg.Any<string>());
    }

    [Fact]
    public void HardSecurityAuditAndMigrationLocks_PreserveBlockedColumnsHistoricalAuditAndZeroDropColumn()
    {
        // S-2: UserSettingsJson remains blocked in IdentityDataExchangeHelpers
        IdentityDataExchangeHelpers
            .BlockedSensitiveColumnNames.Contains("UserSettingsJson")
            .Should()
            .BeTrue();
        IdentityDataExchangeHelpers
            .BlockedSensitiveColumnNames.Contains("usersettingsjson")
            .Should()
            .BeTrue();

        // S-1: Historical LoginTheme entity type continues mapping to Identity in AuditService
        var detectMethod = typeof(AuditService).GetMethod(
            "DetectModuleFromEntityType",
            BindingFlags.NonPublic | BindingFlags.Static
        );
        detectMethod.Should().NotBeNull();
        detectMethod!.Invoke(null, ["LoginTheme"]).Should().Be("Identity");

        // B-3: SettingsAuditSnapshotHelper tolerantly snapshots historical & new typed properties
        var sampleSettings = new TenantSettings
        {
            TenantId = Guid.NewGuid(),
            DefaultThemeMode = "dark",
            DefaultLanguage = "ar",
            DefaultSidebarCollapsed = true,
            AllowUserPreferenceOverride = false,
            CustomFeaturesJson = """{"archetype":"sports_club","_schemaVersion":1}""",
        };
        var entitySnap = SettingsAuditSnapshotHelper.BuildSanitizedEntitySnapshot(sampleSettings);
        using (var snapDoc = JsonDocument.Parse(entitySnap))
        {
            snapDoc.RootElement.GetProperty("DefaultThemeMode").GetString().Should().Be("dark");
            snapDoc.RootElement.GetProperty("DefaultLanguage").GetString().Should().Be("ar");
            snapDoc
                .RootElement.GetProperty("DefaultSidebarCollapsed")
                .GetBoolean()
                .Should()
                .BeTrue();
            snapDoc
                .RootElement.GetProperty("AllowUserPreferenceOverride")
                .GetBoolean()
                .Should()
                .BeFalse();
        }

        var historicalSnap = SettingsAuditSnapshotHelper.BuildPublishedBrandingSnapshot(
            "tenant",
            "{malformed-historical-json",
            dashboardThemeJson: """{"theme":"dark"}""",
            includeDashboardThemeField: true
        );
        historicalSnap.Should().Contain("\"_schemaVersion\":1");

        // All 15 deferred columns + retained SystemSettings.DashboardThemeJson remain physically present on domain types
        string[] deferredTenantSettingsCols =
        [
            "DashboardThemeJson",
            "SlotConfigJson",
            "CustomFeaturesJson",
            "AllowUserThemeOverride",
            "AllowedUserSettingsJson",
            "AllowedLayoutsJson",
            "AuthPagesBrandingJson",
            "DraftDashboardThemeJson",
            "DraftAuthPagesBrandingJson",
        ];
        foreach (var col in deferredTenantSettingsCols)
        {
            typeof(TenantSettings).GetProperty(col).Should().NotBeNull();
        }

        typeof(User).GetProperty("UserSettingsJson").Should().NotBeNull();

        string[] systemSettingsCols =
        [
            "DefaultThemeJson",
            "LayoutCatalogJson",
            "SlotRegistryJson",
            "SlotConfigJson",
            "DraftDashboardThemeJson",
            "DashboardThemeJson",
        ];
        foreach (var col in systemSettingsCols)
        {
            typeof(SystemSettings).GetProperty(col).Should().NotBeNull();
        }

        // Verify 3-DB AddTypedUserAndTenantDisplayPreferences migrations have 0 DropColumn/DropTable in Up()
        var repoRoot = FindBackendRepoRoot();
        var migrationsRoot = Path.Combine(
            repoRoot,
            "src",
            "Modules",
            "Identity",
            "Identity.Infrastructure",
            "Migrations"
        );

        foreach (var provider in new[] { "SqlServer", "PostgreSql", "Oracle" })
        {
            var providerDir = Path.Combine(
                AppContext.BaseDirectory,
                "RetainedMigrations",
                "Identity",
                provider
            );
            Assert.Single(Directory.GetFiles(Path.Combine(migrationsRoot, provider), "*_Init.cs"));
            Microsoft.EntityFrameworkCore.Migrations.Migration init = provider switch
            {
                "SqlServer" => new global::Identity.Infrastructure.Migrations.SqlServer.Init
                {
                    ActiveProvider = "Microsoft.EntityFrameworkCore.SqlServer",
                },
                "PostgreSql" => new global::Identity.Infrastructure.Migrations.PostgreSql.Init
                {
                    ActiveProvider = "Npgsql.EntityFrameworkCore.PostgreSQL",
                },
                _ => new global::Identity.Infrastructure.Migrations.Oracle.Init
                {
                    ActiveProvider = "Oracle.EntityFrameworkCore",
                },
            };
            var tables = init
                .UpOperations.OfType<Microsoft.EntityFrameworkCore.Migrations.Operations.CreateTableOperation>()
                .ToDictionary(t => t.Name.Replace("_", ""), StringComparer.OrdinalIgnoreCase);
            var personal = tables["UserPreferences"]
                .Columns.Single(c =>
                    c.Name.Replace("_", "")
                        .Equals("SidebarCollapsedByDefault", StringComparison.OrdinalIgnoreCase)
                );
            Assert.False(personal.IsNullable);
            Assert.False(Assert.IsType<bool>(personal.DefaultValue));
            foreach (
                var name in new[]
                {
                    "AllowUserPreferenceOverride",
                    "AllowedUserPreferencePathsJson",
                    "DefaultLanguage",
                    "DefaultSidebarCollapsed",
                    "DefaultThemeMode",
                }
            )
            {
                var column = tables["TenantSettings"]
                    .Columns.Single(c =>
                        c.Name.Replace("_", "").Equals(name, StringComparison.OrdinalIgnoreCase)
                    );
                Assert.True(column.IsNullable);
            }

            var files = Directory
                .GetFiles(providerDir, "*_AddTypedUserAndTenantDisplayPreferences.cs")
                .Where(f => !f.EndsWith(".Designer.cs", StringComparison.OrdinalIgnoreCase))
                .ToArray();
            files.Should().HaveCount(1);

            var src = File.ReadAllText(files[0]);
            var upStart = src.IndexOf("protected override void Up(", StringComparison.Ordinal);
            var downStart = src.IndexOf("protected override void Down(", StringComparison.Ordinal);
            upStart.Should().BeGreaterThan(0);
            downStart.Should().BeGreaterThan(upStart);

            var upBody = src[upStart..downStart];
            upBody.Contains("DropColumn", StringComparison.Ordinal).Should().BeFalse();
            upBody.Contains("DropTable", StringComparison.Ordinal).Should().BeFalse();
            var addColumnCount = upBody.Split("AddColumn<", StringSplitOptions.None).Length - 1;
            addColumnCount.Should().Be(6);
        }
    }

    private static string FindBackendRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "SCRIPE-Backend.slnx")))
                return dir.FullName;
            dir = dir.Parent;
        }

        throw new InvalidOperationException("Could not locate SCRIPE-Backend.slnx root.");
    }
}
