using Core.Application.Abstractions;
using Core.Application.Abstractions.Commercial;
using Core.Domain.Enums;
using CRM.Application.Commands.Settings;
using CRM.Application.Queries.Settings;
using CRM.Domain.Entities;
using CRM.Domain.Interfaces;

namespace CRM.Application.Tests;

/// <summary>
/// Unit tests for CRM Settings CQRS query and command handlers (Tenant settings, User preferences, and Live Exchange Rates).
/// </summary>
public class CrmSettingsHandlersTests
{
    private static readonly Guid TestTenantId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid TestUserId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    [Fact]
    public async Task GetCrmSettingsQuery_ShouldReturnTenantAndUserSettingsWithExchangeRates()
    {
        // Arrange
        var repo = Substitute.For<ICrmSettingsRepository>();
        var currentUser = Substitute.For<ICurrentUser>();
        var exchange = Substitute.For<ICurrencyExchangeService>();

        currentUser.EffectiveTenantId.Returns(TestTenantId);
        currentUser.Id.Returns(TestUserId);
        currentUser.HasPermission("crm.overview.read").Returns(true);

        repo.GetOrCreateTenantSettingsAsync(TestTenantId, Arg.Any<CancellationToken>())
            .Returns(
                new CrmTenantSettings
                {
                    Id = Guid.NewGuid(),
                    TenantId = TestTenantId,
                    BaseCurrencyCode = "EGP",
                    DefaultDealCurrencyCode = "USD",
                    AutoConvertAmountsToBase = true,
                    ShowDualCurrencyBadges = true,
                }
            );

        repo.GetOrCreateUserPreferencesAsync(TestTenantId, TestUserId, Arg.Any<CancellationToken>())
            .Returns(
                new CrmUserPreferenceSettings
                {
                    Id = Guid.NewGuid(),
                    TenantId = TestTenantId,
                    UserId = TestUserId,
                    OverrideCurrencyCode = null,
                    DefaultDealViewMode = "Kanban",
                }
            );

        exchange
            .GetAllRatesAsync(Currency.USD)
            .Returns(
                new Dictionary<Currency, decimal>
                {
                    [Currency.USD] = 1.0m,
                    [Currency.EGP] = 49.50m,
                    [Currency.SAR] = 3.75m,
                }
            );

        var handler = new GetCrmSettingsQueryHandler(repo, currentUser, exchange);

        // Act
        var result = await handler.Handle(new GetCrmSettingsQuery(), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.EffectiveBaseCurrencyCode.Should().Be("EGP");
        result.Value.TenantSettings.BaseCurrencyCode.Should().Be("EGP");
        result.Value.TenantSettings.DefaultDealCurrencyCode.Should().Be("USD");
        result.Value.ExchangeRatesUsdBase["EGP"].Should().Be(49.50m);
        result.Value.ExchangeRatesUsdBase["SAR"].Should().Be(3.75m);
    }

    [Fact]
    public async Task UpdateCrmTenantSettingsCommand_ShouldPersistTenantSettingsAndValidateCurrency()
    {
        // Arrange
        var repo = Substitute.For<ICrmSettingsRepository>();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.EffectiveTenantId.Returns(TestTenantId);
        currentUser.Id.Returns(TestUserId);
        currentUser.HasPermission("crm.overview.read").Returns(true);
        currentUser.HasPermission("crm.settings.manage").Returns(true);

        var tenantRecord = new CrmTenantSettings
        {
            Id = Guid.NewGuid(),
            TenantId = TestTenantId,
            BaseCurrencyCode = "SAR",
            DefaultDealCurrencyCode = "SAR",
        };

        repo.GetOrCreateTenantSettingsAsync(TestTenantId, Arg.Any<CancellationToken>())
            .Returns(tenantRecord);

        repo.GetOrCreateUserPreferencesAsync(TestTenantId, TestUserId, Arg.Any<CancellationToken>())
            .Returns(
                new CrmUserPreferenceSettings
                {
                    Id = Guid.NewGuid(),
                    TenantId = TestTenantId,
                    UserId = TestUserId,
                }
            );

        var handler = new UpdateCrmTenantSettingsCommandHandler(repo, currentUser);

        var command = new UpdateCrmTenantSettingsCommand(
            BaseCurrencyCode: "EGP",
            DefaultDealCurrencyCode: "USD",
            AutoConvertAmountsToBase: true,
            ShowDualCurrencyBadges: true,
            StageGateStrictness: "strict",
            RequireVerifiedContactOnProposal: true,
            RequireCloseNotesOnWin: true,
            DefaultLeadSource: "Referral",
            SlaLeadResponseHours: 240,
            StalledDealThresholdDays: 10
        );

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.EffectiveBaseCurrencyCode.Should().Be("EGP");
        result.Value.TenantSettings.DefaultDealCurrencyCode.Should().Be("USD");
        result.Value.TenantSettings.DefaultLeadSource.Should().Be("Referral");
        result.Value.TenantSettings.SlaLeadResponseHours.Should().Be(240);
        await repo.Received(1)
            .UpdateTenantSettingsAsync(
                Arg.Is<CrmTenantSettings>(s =>
                    s.BaseCurrencyCode == "EGP"
                    && s.DefaultDealCurrencyCode == "USD"
                    && s.SlaLeadResponseHours == 240
                ),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task UpdateCrmUserPreferencesCommand_ShouldApplyUserCurrencyOverrideOverTenantBase()
    {
        // Arrange
        var repo = Substitute.For<ICrmSettingsRepository>();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.EffectiveTenantId.Returns(TestTenantId);
        currentUser.Id.Returns(TestUserId);
        currentUser.HasPermission("crm.overview.read").Returns(true);
        currentUser.HasPermission("crm.settings.manage").Returns(true);

        repo.GetOrCreateTenantSettingsAsync(TestTenantId, Arg.Any<CancellationToken>())
            .Returns(
                new CrmTenantSettings
                {
                    Id = Guid.NewGuid(),
                    TenantId = TestTenantId,
                    BaseCurrencyCode = "SAR",
                    DefaultDealCurrencyCode = "SAR",
                }
            );

        var userPrefs = new CrmUserPreferenceSettings
        {
            Id = Guid.NewGuid(),
            TenantId = TestTenantId,
            UserId = TestUserId,
            OverrideCurrencyCode = null,
        };

        repo.GetOrCreateUserPreferencesAsync(TestTenantId, TestUserId, Arg.Any<CancellationToken>())
            .Returns(userPrefs);

        var handler = new UpdateCrmUserPreferencesCommandHandler(repo, currentUser);

        // Act
        var result = await handler.Handle(
            new UpdateCrmUserPreferencesCommand(
                OverrideCurrencyCode: "USD",
                DefaultDealViewMode: "Table",
                AutoConvertAmountsOverride: true,
                ShowDualCurrencyBadgesOverride: true
            ),
            CancellationToken.None
        );

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.EffectiveBaseCurrencyCode.Should().Be("USD");
        result.Value.TenantSettings.BaseCurrencyCode.Should().Be("SAR");
        result.Value.UserPreferences.OverrideCurrencyCode.Should().Be("USD");
        result.Value.UserPreferences.DefaultDealViewMode.Should().Be("Table");
    }

    [Fact]
    public async Task UpdateCrmUserPreferencesCommand_WhenAllowUserCurrencyOverrideIsFalse_ShouldRejectCurrencyOverride()
    {
        // Arrange
        var repo = Substitute.For<ICrmSettingsRepository>();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.EffectiveTenantId.Returns(TestTenantId);
        currentUser.Id.Returns(TestUserId);
        currentUser.HasPermission("crm.overview.read").Returns(true);
        currentUser.HasPermission("crm.settings.manage").Returns(true);

        repo.GetOrCreateTenantSettingsAsync(TestTenantId, Arg.Any<CancellationToken>())
            .Returns(
                new CrmTenantSettings
                {
                    Id = Guid.NewGuid(),
                    TenantId = TestTenantId,
                    BaseCurrencyCode = "EGP",
                    DefaultDealCurrencyCode = "EGP",
                    AllowUserCurrencyOverride = false,
                }
            );

        var handler = new UpdateCrmUserPreferencesCommandHandler(repo, currentUser);

        // Act
        var result = await handler.Handle(
            new UpdateCrmUserPreferencesCommand(
                OverrideCurrencyCode: "USD",
                DefaultDealViewMode: "Kanban"
            ),
            CancellationToken.None
        );

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("CRM_CURRENCY_OVERRIDE_LOCKED");
        await repo.DidNotReceive()
            .UpdateUserPreferencesAsync(
                Arg.Any<CrmUserPreferenceSettings>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task UpdateCrmTenantSettingsCommand_WhenExpectedRowVersionMismatches_ShouldReturnConflict()
    {
        // Arrange
        var repo = Substitute.For<ICrmSettingsRepository>();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.EffectiveTenantId.Returns(TestTenantId);
        currentUser.Id.Returns(TestUserId);
        currentUser.HasPermission("crm.overview.read").Returns(true);
        currentUser.HasPermission("crm.settings.manage").Returns(true);

        var tenantRecord = new CrmTenantSettings
        {
            Id = Guid.NewGuid(),
            TenantId = TestTenantId,
            BaseCurrencyCode = "SAR",
            DefaultDealCurrencyCode = "SAR",
        };

        repo.GetOrCreateTenantSettingsAsync(TestTenantId, Arg.Any<CancellationToken>())
            .Returns(tenantRecord);

        var handler = new UpdateCrmTenantSettingsCommandHandler(repo, currentUser);

        var command = new UpdateCrmTenantSettingsCommand(
            BaseCurrencyCode: "EGP",
            DefaultDealCurrencyCode: "USD",
            AutoConvertAmountsToBase: true,
            ShowDualCurrencyBadges: true,
            StageGateStrictness: "strict",
            RequireVerifiedContactOnProposal: true,
            RequireCloseNotesOnWin: true,
            DefaultLeadSource: "Inbound",
            SlaLeadResponseHours: 4,
            StalledDealThresholdDays: 14,
            ExpectedRowVersion: "stale-row-version-token"
        );

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("CRM_CONCURRENCY_CONFLICT");
        await repo.DidNotReceive()
            .UpdateTenantSettingsAsync(Arg.Any<CrmTenantSettings>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public void UpdateCrmTenantSettingsCommandValidator_ShouldValidateBoundsAndCurrencies()
    {
        var validator = new UpdateCrmTenantSettingsCommandValidator();

        var validCmd = new UpdateCrmTenantSettingsCommand(
            BaseCurrencyCode: "SAR",
            DefaultDealCurrencyCode: "USD",
            AutoConvertAmountsToBase: true,
            ShowDualCurrencyBadges: true,
            StageGateStrictness: "strict",
            RequireVerifiedContactOnProposal: true,
            RequireCloseNotesOnWin: true,
            DefaultLeadSource: "Inbound",
            SlaLeadResponseHours: 24,
            StalledDealThresholdDays: 14
        );
        validator.Validate(validCmd).IsValid.Should().BeTrue();

        var invalidCmd = validCmd with
        {
            BaseCurrencyCode = "INVALID",
            SlaLeadResponseHours = 0,
            StalledDealThresholdDays = 500,
        };
        var invalidResult = validator.Validate(invalidCmd);
        invalidResult.IsValid.Should().BeFalse();
        invalidResult
            .Errors.Should()
            .Contain(e =>
                e.PropertyName == nameof(UpdateCrmTenantSettingsCommand.BaseCurrencyCode)
            );
        invalidResult
            .Errors.Should()
            .Contain(e =>
                e.PropertyName == nameof(UpdateCrmTenantSettingsCommand.SlaLeadResponseHours)
            );
        invalidResult
            .Errors.Should()
            .Contain(e =>
                e.PropertyName == nameof(UpdateCrmTenantSettingsCommand.StalledDealThresholdDays)
            );
    }

    [Fact]
    public void UpdateCrmUserPreferencesCommandValidator_ShouldValidateOptionalOverrideCurrency()
    {
        var validator = new UpdateCrmUserPreferencesCommandValidator();

        var validCmd = new UpdateCrmUserPreferencesCommand(
            OverrideCurrencyCode: "EUR",
            DefaultDealViewMode: "Kanban"
        );
        validator.Validate(validCmd).IsValid.Should().BeTrue();

        var invalidCmd = new UpdateCrmUserPreferencesCommand(
            OverrideCurrencyCode: "TOOLONG",
            DefaultDealViewMode: "Kanban"
        );
        var invalidResult = validator.Validate(invalidCmd);
        invalidResult.IsValid.Should().BeFalse();
        invalidResult
            .Errors.Should()
            .Contain(e =>
                e.PropertyName == nameof(UpdateCrmUserPreferencesCommand.OverrideCurrencyCode)
            );
    }

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(true, true, true)]
    public async Task SettingsHandlers_ShouldExposeIsSportsCoreAvailable_AndWorkWithoutSportsCore(
        bool sportsCoreDeployed,
        bool sportsCoreEnabled,
        bool expectedAvailable
    )
    {
        var repo = Substitute.For<ICrmSettingsRepository>();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.EffectiveTenantId.Returns(TestTenantId);
        currentUser.Id.Returns(TestUserId);
        currentUser.HasPermission("crm.overview.read").Returns(true);
        currentUser.HasPermission("crm.settings.manage").Returns(true);

        var capabilities = Substitute.For<ICommercialCapabilityResolver>();
        capabilities
            .ResolveAsync(TestTenantId, Arg.Any<CancellationToken>())
            .Returns(
                new CommercialCapabilities(
                    TenantId: TestTenantId,
                    CatalogPricingDeployed: false,
                    CatalogPricingEnabled: false,
                    FinanceDeployed: false,
                    FinanceEnabled: false,
                    VenueDeployed: false,
                    VenueEnabled: false,
                    SportsCoreDeployed: sportsCoreDeployed,
                    SportsCoreEnabled: sportsCoreEnabled
                )
            );

        repo.GetOrCreateTenantSettingsAsync(TestTenantId, Arg.Any<CancellationToken>())
            .Returns(
                new CrmTenantSettings
                {
                    Id = Guid.NewGuid(),
                    TenantId = TestTenantId,
                    BaseCurrencyCode = "USD",
                    DefaultDealCurrencyCode = "USD",
                }
            );
        repo.GetOrCreateUserPreferencesAsync(TestTenantId, TestUserId, Arg.Any<CancellationToken>())
            .Returns(
                new CrmUserPreferenceSettings
                {
                    Id = Guid.NewGuid(),
                    TenantId = TestTenantId,
                    UserId = TestUserId,
                }
            );

        var queryRes = await new GetCrmSettingsQueryHandler(
            repo,
            currentUser,
            capabilityResolver: capabilities
        ).Handle(new GetCrmSettingsQuery(), CancellationToken.None);

        queryRes.IsSuccess.Should().BeTrue();
        queryRes.Value.IsSportsCoreAvailable.Should().Be(expectedAvailable);

        var updateTenantRes = await new UpdateCrmTenantSettingsCommandHandler(
            repo,
            currentUser,
            capabilityResolver: capabilities
        ).Handle(
            new UpdateCrmTenantSettingsCommand(
                BaseCurrencyCode: "USD",
                DefaultDealCurrencyCode: "USD",
                AutoConvertAmountsToBase: true,
                ShowDualCurrencyBadges: false,
                StageGateStrictness: "strict",
                RequireVerifiedContactOnProposal: true,
                RequireCloseNotesOnWin: true,
                DefaultLeadSource: "Referral",
                SlaLeadResponseHours: 24,
                StalledDealThresholdDays: 10
            ),
            CancellationToken.None
        );

        updateTenantRes.IsSuccess.Should().BeTrue();
        updateTenantRes.Value.IsSportsCoreAvailable.Should().Be(expectedAvailable);

        var updateUserRes = await new UpdateCrmUserPreferencesCommandHandler(
            repo,
            currentUser,
            capabilityResolver: capabilities
        ).Handle(
            new UpdateCrmUserPreferencesCommand(
                OverrideCurrencyCode: "SAR",
                DefaultDealViewMode: "Kanban"
            ),
            CancellationToken.None
        );

        updateUserRes.IsSuccess.Should().BeTrue();
        updateUserRes.Value.IsSportsCoreAvailable.Should().Be(expectedAvailable);
    }
}
