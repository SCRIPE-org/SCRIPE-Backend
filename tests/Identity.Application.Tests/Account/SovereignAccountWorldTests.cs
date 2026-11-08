using AstraFlow.Mediator;
using AwesomeAssertions;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Seeding;
using Core.Application.Common;
using Identity.Application.Abstractions;
using Identity.Application.Behaviors;
using Identity.Application.Commands.Account;
using Identity.Application.DTOs.Account;
using Identity.Application.Queries.Account;
using Identity.Domain.Entities;
using Identity.Domain.Events;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Caching.Memory;
using NSubstitute;

namespace Identity.Application.Tests.Account;

/// <summary>
/// Unit tests for Sovereign Account World v3.0 handlers, Zero-Trust security evaluator,
/// Silent Duress Canary, Travel Shield, Plan/Quotas (-1 Unlimited), B2B Expense Persistence,
/// SSH Key / PAT creation, Signing PIN hashing, and AstraFlow security pipeline behavior.
/// </summary>
public sealed class SovereignAccountWorldTests
{
    private readonly ISovereignAccountRepository _sovereignRepo = Substitute.For<ISovereignAccountRepository>();
    private readonly IAdminRepository _adminRepo = Substitute.For<IAdminRepository>();
    private readonly IIdentityUnitOfWork _unitOfWork = Substitute.For<IIdentityUnitOfWork>();
    private readonly IAuditService _auditService = Substitute.For<IAuditService>();
    private readonly IPublisher _publisher = Substitute.For<IPublisher>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IMemoryCache _cache = new MemoryCache(new MemoryCacheOptions());

    [Fact]
    public async Task EvaluateSilentDuressCanary_ShouldPublishSecurityDuressTriggeredEvent_WhenPinMatchesHash()
    {
        var adminId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var duressPin = "911911";
        var profile = new AdminSecurityProfile
        {
            Id = Guid.NewGuid(),
            AdminId = adminId,
            TenantId = tenantId,
            DuressPinHash = SovereignAccountSecurityEvaluator.HashSha256(duressPin),
        };

        _sovereignRepo.GetOrCreateSecurityProfileAsync(adminId, tenantId, Arg.Any<CancellationToken>())
            .Returns(profile);

        var evaluator = new SovereignAccountSecurityEvaluator(_sovereignRepo, _publisher, _auditService, _cache);

        var matched = await evaluator.EvaluateSilentDuressCanaryAsync(adminId, tenantId, duressPin, "196.219.44.12");

        matched.Should().BeTrue();
        await _publisher.Received(1).Publish(
            Arg.Is<SecurityDuressTriggeredEvent>(e => e.AdminId == adminId && e.TenantId == tenantId),
            Arg.Any<CancellationToken>()
        );
    }

    [Fact]
    public async Task VerifyMutationPosture_ShouldBlockMutation_WhenTravelShieldActiveAndNoSudoSession()
    {
        var adminId = Guid.NewGuid();
        var profile = new AdminSecurityProfile
        {
            Id = Guid.NewGuid(),
            AdminId = adminId,
            TravelShieldEnabled = true,
            TravelShieldExpiresAtUtc = DateTime.UtcNow.AddHours(24),
        };

        _sovereignRepo.GetOrCreateSecurityProfileAsync(adminId, null, Arg.Any<CancellationToken>())
            .Returns(profile);

        var evaluator = new SovereignAccountSecurityEvaluator(_sovereignRepo, _publisher, _auditService, _cache);

        var blocked = await evaluator.VerifyMutationPostureAsync(adminId, null, false, true);
        blocked.IsFailure.Should().BeTrue();
        blocked.Error.Code.Should().Be("ACCOUNT_TRAVEL_SHIELD_ACTIVE");

        evaluator.GrantSudoSession(adminId);
        var allowedAfterSudo = await evaluator.VerifyMutationPostureAsync(adminId, null, false, true);
        allowedAfterSudo.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task GetAccountPlanQueryHandler_ShouldComputeUnlimitedQuotasAndThreeStateFeatureMatrixFromProviders()
    {
        var adminId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        _currentUser.Id.Returns(adminId);
        _currentUser.Permissions.Returns(new[] { "football.tactics.approve" });

        var admin = new Admin
        {
            Id = adminId,
            TenantId = tenantId,
            Username = "director",
            Email = "director@scripe.org",
            PasswordHash = "hash",
            IsActive = true,
        };
        _adminRepo.GetWithRolesAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);
        _sovereignRepo.GetOrCreateSecurityProfileAsync(adminId, tenantId, Arg.Any<CancellationToken>())
            .Returns(new AdminSecurityProfile { Id = Guid.NewGuid(), AdminId = adminId, SupportVerificationPin = "774411" });
        _sovereignRepo.GetResourceUsageCountsAsync(adminId, tenantId, Arg.Any<CancellationToken>())
            .Returns(new SovereignResourceUsageCounts(2, 3, 1, 5, 4));

        var subStatusProvider = Substitute.For<ISubscriptionStatusProvider>();
        subStatusProvider.GetTenantSubscriptionInfoAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(new TenantSubscriptionInfo("Active", "Sports Ultra", null, DateTime.UtcNow.AddMonths(8), 14));

        var subPricingSummary = Substitute.For<ISubscriptionPricingSummary>();
        subPricingSummary.GetForTenantAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(new TenantPricingSummaryDto("USD", 2400m, 2400m, "Annual", "Active", DateTime.UtcNow.AddMonths(8), false));

        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker.IsEnabledAsync(tenantId, "Football.TacticalBoard", Arg.Any<CancellationToken>()).Returns(true);
        featureChecker.IsEnabledAsync(tenantId, "Finance.TreasuryEscrow", Arg.Any<CancellationToken>()).Returns(true);
        featureChecker.IsEnabledAsync(tenantId, "AI.QuantumDroneScouting", Arg.Any<CancellationToken>()).Returns(false);
        featureChecker.GetLimitAsync(tenantId, "Identity.MaxAdminsPerTenant", Arg.Any<CancellationToken>()).Returns(-1);

        var featureProvider = Substitute.For<IModuleFeatureProvider>();
        featureProvider.GetFeatures().Returns(new[]
        {
            new FeatureDefinition("Football.TacticalBoard", "Tactical Board", "لوحة التكتيك", ValueType: "Boolean"),
            new FeatureDefinition("Finance.TreasuryEscrow", "Treasury Escrow", "حساب الضمان", ValueType: "Boolean"),
            new FeatureDefinition("AI.QuantumDroneScouting", "Quantum Scouting", "كشاف الذكاء", ValueType: "Boolean"),
            new FeatureDefinition("Identity.MaxAdminsPerTenant", "Max Admins", "الحد الأقصى للمديرين", ValueType: "Numeric", DefaultValue: "-1"),
        });

        var permProvider = Substitute.For<IModulePermissionProvider>();
        permProvider.GetPermissions().Returns(new[]
        {
            new PermissionDefinition("football.tactics", "approve", "Approve Tactics", "اعتماد", "Approve", "اعتماد", RequiredFeature: "Football.TacticalBoard"),
            new PermissionDefinition("finance.treasury", "sign", "Sign Treasury", "توقيع", "Sign", "توقيع", RequiredFeature: "Finance.TreasuryEscrow"),
        });

        var handler = new GetAccountPlanQueryHandler(
            _adminRepo,
            _sovereignRepo,
            subStatusProvider,
            subPricingSummary,
            featureChecker,
            new[] { featureProvider },
            new[] { permProvider },
            _currentUser
        );

        var result = await handler.Handle(new GetAccountPlanQuery(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.EditionCode.Should().Be("sports-ultra");
        result.Value.Quotas.Should().Contain(q => q.LimitValue == -1 && q.IsUnlimited);
        result.Value.FeaturesMatrix.Select(f => f.State).Should().Contain(new[]
        {
            "AllowedActive",
            "ClubOwnsRequestRole",
            "LockedUpgrade",
        });
    }

    [Fact]
    public async Task CreateAccountIntegrationItemCommandHandler_ShouldHashPatAndReturnOneTimeSecret()
    {
        var adminId = Guid.NewGuid();
        _currentUser.Id.Returns(adminId);

        PersonalAccessToken? capturedPat = null;
        _sovereignRepo.AddPersonalAccessTokenAsync(Arg.Do<PersonalAccessToken>(p => capturedPat = p), Arg.Any<CancellationToken>())
            .Returns(ci => ci.Arg<PersonalAccessToken>());

        var handler = new CreateAccountIntegrationItemCommandHandler(_sovereignRepo, _unitOfWork, _auditService, _currentUser);
        var cmd = new CreateAccountIntegrationItemCommand(new CreateAccountIntegrationItemRequest(
            "pat",
            "Matchday Analytics Notebook",
            new[] { "tactics:read", "telemetry:export" },
            60
        ));

        var result = await handler.Handle(cmd, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.OneTimePlaintextSecret.Should().NotBeNullOrWhiteSpace();
        result.Value.OneTimePlaintextSecret.Should().StartWith("scr_pat_");
        capturedPat.Should().NotBeNull();
        capturedPat!.TokenHash.Should().Be(SovereignAccountSecurityEvaluator.HashSha256(result.Value.OneTimePlaintextSecret!));
        capturedPat.TokenHash.Should().NotBe(result.Value.OneTimePlaintextSecret);
    }

    [Fact]
    public async Task CreateAccountIntegrationItemCommandHandler_ShouldCreateSshKey_ForSshKeyDiscriminator()
    {
        var adminId = Guid.NewGuid();
        _currentUser.Id.Returns(adminId);

        AdminSshKey? capturedKey = null;
        _sovereignRepo.AddSshKeyAsync(Arg.Do<AdminSshKey>(k => capturedKey = k), Arg.Any<CancellationToken>())
            .Returns(ci => ci.Arg<AdminSshKey>());

        var handler = new CreateAccountIntegrationItemCommandHandler(_sovereignRepo, _unitOfWork, _auditService, _currentUser);
        var cmd = new CreateAccountIntegrationItemCommand(new CreateAccountIntegrationItemRequest(
            "SSH_KEY",
            "MacBook Pro M4 Tactical Key",
            PublicKeyMaterial: "ssh-ed25519 AAAAC3NzaC1lZDI1NTE5AAAAITacticalKey2026"
        ));

        var result = await handler.Handle(cmd, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.IntegrationType.Should().Be("ssh");
        capturedKey.Should().NotBeNull();
        capturedKey!.Title.Should().Be("MacBook Pro M4 Tactical Key");
        capturedKey.FingerprintSha256.Should().StartWith("SHA256:");
    }

    [Fact]
    public async Task CreateAccountBillingItemCommandHandler_ShouldPersistExpenseIntoAdminPreferenceLedger()
    {
        var adminId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        _currentUser.Id.Returns(adminId);
        _currentUser.TenantId.Returns(tenantId);

        var pref = new AdminPreference
        {
            Id = Guid.NewGuid(),
            AdminId = adminId,
            TenantId = tenantId,
            ExpenseLedgerJson = "{\"corporateCardLast4\":\"8842\",\"monthlyLimitUsd\":15000,\"facilityCreditBalanceUsd\":2450,\"expenses\":[],\"invoices\":[]}",
        };
        _sovereignRepo.GetOrCreatePreferenceAsync(adminId, tenantId, Arg.Any<CancellationToken>()).Returns(pref);

        var createHandler = new CreateAccountBillingItemCommandHandler(_sovereignRepo, _unitOfWork, _auditService, _currentUser);
        var createResult = await createHandler.Handle(
            new CreateAccountBillingItemCommand(new CreateAccountBillingItemRequest("Scouting & Travel", "CAF Champions League Final Scouting", 620.00m, "USD")),
            CancellationToken.None
        );

        createResult.IsSuccess.Should().BeTrue();
        createResult.Value.Should().StartWith("RCP-");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());

        var queryHandler = new GetAccountBillingQueryHandler(_adminRepo, _sovereignRepo, _currentUser);
        var billingResult = await queryHandler.Handle(new GetAccountBillingQuery(), CancellationToken.None);

        billingResult.IsSuccess.Should().BeTrue();
        billingResult.Value.Expenses.Should().ContainSingle(e => e.Description == "CAF Champions League Final Scouting" && e.AmountUsd == 620.00m);
        billingResult.Value.MonthlySpentUsd.Should().Be(620.00m);
    }

    [Fact]
    public async Task UpsertAccountCredentialCommandHandler_ShouldPersistHashedSigningPin_WhenActionIsSetSigningPin()
    {
        var adminId = Guid.NewGuid();
        _currentUser.Id.Returns(adminId);

        var secProfile = new AdminSecurityProfile { Id = Guid.NewGuid(), AdminId = adminId };
        _sovereignRepo.GetOrCreateSecurityProfileAsync(adminId, null, Arg.Any<CancellationToken>()).Returns(secProfile);

        var handler = new UpsertAccountCredentialCommandHandler(_sovereignRepo, _unitOfWork, _auditService, _currentUser);
        var cmd = new UpsertAccountCredentialCommand(new UpsertAccountCredentialRequest(
            "SET_SIGNING_PIN",
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            "SCRIPE-SEAL-UEFA-PRO",
            "884422"
        ));

        var result = await handler.Handle(cmd, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        secProfile.SigningPinHash.Should().Be(SovereignAccountSecurityEvaluator.HashSha256("884422"));
        secProfile.DigitalSealSvg.Should().Be("SCRIPE-SEAL-UEFA-PRO");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SovereignAccountSecurityBehavior_ShouldBlockRespectTravelShieldCommand_UntilSudoElevated()
    {
        var adminId = Guid.NewGuid();
        _currentUser.Id.Returns(adminId);

        var profile = new AdminSecurityProfile
        {
            Id = Guid.NewGuid(),
            AdminId = adminId,
            TravelShieldEnabled = true,
            TravelShieldExpiresAtUtc = DateTime.UtcNow.AddHours(12),
        };
        _sovereignRepo.GetOrCreateSecurityProfileAsync(adminId, null, Arg.Any<CancellationToken>()).Returns(profile);

        var evaluator = new SovereignAccountSecurityEvaluator(_sovereignRepo, _publisher, _auditService, _cache);
        var behavior = new SovereignAccountSecurityBehavior<DeleteAccountCredentialCommand, Result>(evaluator, _currentUser);
        var cmd = new DeleteAccountCredentialCommand(Guid.NewGuid());

        var blocked = await behavior.Handle(cmd, () => Task.FromResult(Result.Success()), CancellationToken.None);
        blocked.IsFailure.Should().BeTrue();
        blocked.Error.Code.Should().Be("ACCOUNT_TRAVEL_SHIELD_ACTIVE");

        evaluator.GrantSudoSession(adminId);
        var allowed = await behavior.Handle(cmd, () => Task.FromResult(Result.Success()), CancellationToken.None);
        allowed.IsSuccess.Should().BeTrue();
    }
}
