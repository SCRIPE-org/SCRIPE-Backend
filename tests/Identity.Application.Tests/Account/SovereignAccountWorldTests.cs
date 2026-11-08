using AstraFlow.Mediator;
using AwesomeAssertions;
using Core.Application.Abstractions;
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
/// Silent Duress Canary, Travel Shield, Plan/Quotas (-1 Unlimited), and SHA-256 PAT creation.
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
    public async Task GetAccountPlanQueryHandler_ShouldReturnUnlimitedQuotasAndThreeStateFeatureMatrix()
    {
        var adminId = Guid.NewGuid();
        _currentUser.Id.Returns(adminId);

        var admin = new Admin
        {
            Id = adminId,
            Username = "director",
            Email = "director@scripe.org",
            PasswordHash = "hash",
        };
        _adminRepo.GetWithRolesAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);
        _sovereignRepo.GetOrCreateSecurityProfileAsync(adminId, null, Arg.Any<CancellationToken>())
            .Returns(new AdminSecurityProfile { Id = Guid.NewGuid(), AdminId = adminId, SupportVerificationPin = "774411" });

        var handler = new GetAccountPlanQueryHandler(_adminRepo, _sovereignRepo, _currentUser);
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
}
