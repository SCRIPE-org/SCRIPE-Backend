using AstraFlow.Mediator;
using AwesomeAssertions;
using Core.Application.Abstractions;
using Core.Application.Localization;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.TenantPlans.UpdateTenantPlan;
using Entitlements.Application.DTOs;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using NSubstitute;

namespace Entitlements.Application.Tests;

/// <summary>
/// F-25: UpdateTenantPlanCommandHandler's Features loop assigned
/// TenantFeatureDefinitionId from a decrypted client value with no existence/
/// tenant-ownership check -- a foreign or nonexistent feature-definition id
/// could be silently linked into this tenant's plan. These tests cover only
/// the new tenant-ownership guard; this handler had zero prior test coverage.
/// </summary>
public sealed class UpdateTenantPlanCommandHandlerTests
{
    private readonly ITenantPlanRepository _plans;
    private readonly ITenantFeatureDefinitionRepository _featureDefs;
    private readonly IIdEncryptionService _enc;
    private readonly IEntitlementsUnitOfWork _uow;
    private readonly ILocalizer _l;
    private readonly UpdateTenantPlanCommandHandler _handler;

    private static readonly Guid TenantId = Guid.NewGuid();
    private static readonly Guid ForeignTenantId = Guid.NewGuid();
    private static readonly Guid PlanId = Guid.NewGuid();
    private static readonly Guid FeatureDefId = Guid.NewGuid();

    public UpdateTenantPlanCommandHandlerTests()
    {
        _plans = Substitute.For<ITenantPlanRepository>();
        _featureDefs = Substitute.For<ITenantFeatureDefinitionRepository>();
        _enc = Substitute.For<IIdEncryptionService>();
        _uow = Substitute.For<IEntitlementsUnitOfWork>();
        _l = Substitute.For<ILocalizer>();
        _l[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        _l[Arg.Any<string>(), Arg.Any<object>()].Returns(ci => ci.ArgAt<string>(0));
        _l.NotFound(Arg.Any<string>()).Returns(ci => $"{ci.Arg<string>()} not found");

        _enc.TryDecrypt("plan-id").Returns(PlanId);
        _enc.TryDecrypt("tenant-id").Returns(TenantId);

        _plans
            .GetByIdAsync(PlanId, Arg.Any<CancellationToken>())
            .Returns(
                new TenantPlan
                {
                    Id = PlanId,
                    TenantId = TenantId,
                    Name = "Existing Plan",
                    Status = PlanStatus.Draft,
                }
            );
        _plans
            .NameExistsAsync(TenantId, Arg.Any<string>(), PlanId, Arg.Any<CancellationToken>())
            .Returns(false);

        _handler = new UpdateTenantPlanCommandHandler(_plans, _featureDefs, _enc, _uow, _l);
    }

    private static UpdateTenantPlanCommand BuildCommand(
        IReadOnlyList<UpsertTenantPlanFeatureRequest>? features
    ) =>
        new(
            Id: "plan-id",
            TenantId: "tenant-id",
            Name: "Existing Plan",
            DisplayNameEn: null,
            DisplayNameAr: null,
            Description: null,
            Tagline: null,
            IsActive: true,
            IsPublic: true,
            BadgeText: null,
            Color: null,
            IconName: null,
            MaxSubscribers: null,
            MaxUsers: 10,
            AllowMonthly: true,
            AllowYearly: true,
            AllowLifetime: false,
            AllowTrial: true,
            IsSelfServiceEnabled: true,
            IsContactSalesOnly: false,
            TrialDays: 14,
            GracePeriodDays: 3,
            FallbackPlanId: null,
            TierLevel: 1,
            SortOrder: 0,
            Features: features,
            Prices: null
        );

    [Fact]
    public async Task Handle_FeatureDefinitionOwnedBySameTenant_IsIncluded()
    {
        _enc.TryDecrypt("feature-def-id").Returns(FeatureDefId);
        _featureDefs
            .GetByIdAsync(FeatureDefId, Arg.Any<CancellationToken>())
            .Returns(
                new TenantFeatureDefinition
                {
                    Id = FeatureDefId,
                    TenantId = TenantId,
                    Key = "seats",
                }
            );
        var command = BuildCommand([new UpsertTenantPlanFeatureRequest("feature-def-id", "10")]);

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        await _plans
            .Received(1)
            .AddFeatureAsync(
                Arg.Is<TenantPlanFeature>(f => f.TenantFeatureDefinitionId == FeatureDefId),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Handle_FeatureDefinitionOwnedByForeignTenant_IsSilentlyExcluded_NotLinked()
    {
        _enc.TryDecrypt("feature-def-id").Returns(FeatureDefId);
        _featureDefs
            .GetByIdAsync(FeatureDefId, Arg.Any<CancellationToken>())
            .Returns(
                new TenantFeatureDefinition
                {
                    Id = FeatureDefId,
                    TenantId = ForeignTenantId, // belongs to a DIFFERENT tenant
                    Key = "seats",
                }
            );
        var command = BuildCommand([new UpsertTenantPlanFeatureRequest("feature-def-id", "10")]);

        var result = await _handler.Handle(command, CancellationToken.None);

        result
            .IsSuccess.Should()
            .BeTrue(
                "a foreign-tenant feature reference must not fail the whole update, just be excluded"
            );
        await _plans
            .DidNotReceive()
            .AddFeatureAsync(Arg.Any<TenantPlanFeature>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_FeatureDefinitionDoesNotExist_IsSilentlyExcluded_NotLinked()
    {
        _enc.TryDecrypt("feature-def-id").Returns(FeatureDefId);
        _featureDefs
            .GetByIdAsync(FeatureDefId, Arg.Any<CancellationToken>())
            .Returns((TenantFeatureDefinition?)null);
        var command = BuildCommand([new UpsertTenantPlanFeatureRequest("feature-def-id", "10")]);

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        await _plans
            .DidNotReceive()
            .AddFeatureAsync(Arg.Any<TenantPlanFeature>(), Arg.Any<CancellationToken>());
    }
}
