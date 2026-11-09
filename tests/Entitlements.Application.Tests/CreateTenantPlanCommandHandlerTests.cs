using AstraFlow.Mediator;
using AwesomeAssertions;
using Core.Application.Abstractions;
using Core.Application.Localization;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.TenantPlans.CreateTenantPlan;
using Entitlements.Application.DTOs;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using NSubstitute;

namespace Entitlements.Application.Tests;

/// <summary>
/// F-25: CreateTenantPlanCommandHandler's Features loop assigned
/// TenantFeatureDefinitionId from a decrypted client value with no existence/
/// tenant-ownership check -- the same gap fixed in
/// UpdateTenantPlanCommandHandlerTests, found in the sibling Create handler
/// (matching F-18b's precedent that a reference-reassignment gap in Update
/// often recurs in the paired Create handler). This handler had zero prior
/// test coverage.
/// </summary>
public sealed class CreateTenantPlanCommandHandlerTests
{
    private readonly ITenantPlanRepository _plans;
    private readonly ITenantFeatureDefinitionRepository _featureDefs;
    private readonly IIdEncryptionService _enc;
    private readonly IEntitlementsUnitOfWork _uow;
    private readonly ILocalizer _l;
    private readonly CreateTenantPlanCommandHandler _handler;

    private static readonly Guid TenantId = Guid.NewGuid();
    private static readonly Guid ForeignTenantId = Guid.NewGuid();
    private static readonly Guid FeatureDefId = Guid.NewGuid();

    public CreateTenantPlanCommandHandlerTests()
    {
        _plans = Substitute.For<ITenantPlanRepository>();
        _featureDefs = Substitute.For<ITenantFeatureDefinitionRepository>();
        _enc = Substitute.For<IIdEncryptionService>();
        _uow = Substitute.For<IEntitlementsUnitOfWork>();
        _l = Substitute.For<ILocalizer>();
        _l[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        _l[Arg.Any<string>(), Arg.Any<object>()].Returns(ci => ci.ArgAt<string>(0));

        _enc.TryDecrypt("tenant-id").Returns(TenantId);
        _enc.Encrypt(Arg.Any<Guid>()).Returns(ci => "encrypted-" + ci.Arg<Guid>());
        _plans
            .NameExistsAsync(TenantId, Arg.Any<string>(), null, Arg.Any<CancellationToken>())
            .Returns(false);

        _handler = new CreateTenantPlanCommandHandler(_plans, _featureDefs, _enc, _uow, _l);
    }

    private static CreateTenantPlanCommand BuildCommand(
        IReadOnlyList<UpsertTenantPlanFeatureRequest>? features
    ) =>
        new(
            TenantId: "tenant-id",
            Name: "New Plan",
            DisplayNameEn: null,
            DisplayNameAr: null,
            Description: null,
            Tagline: null,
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

        TenantPlan? added = null;
        await _plans.AddAsync(Arg.Do<TenantPlan>(p => added = p), Arg.Any<CancellationToken>());

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        added.Should().NotBeNull();
        added!.Features.Should().ContainSingle(f => f.TenantFeatureDefinitionId == FeatureDefId);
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

        TenantPlan? added = null;
        await _plans.AddAsync(Arg.Do<TenantPlan>(p => added = p), Arg.Any<CancellationToken>());

        var result = await _handler.Handle(command, CancellationToken.None);

        result
            .IsSuccess.Should()
            .BeTrue(
                "a foreign-tenant feature reference must not fail plan creation, just be excluded"
            );
        added.Should().NotBeNull();
        added!.Features.Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_FeatureDefinitionDoesNotExist_IsSilentlyExcluded_NotLinked()
    {
        _enc.TryDecrypt("feature-def-id").Returns(FeatureDefId);
        _featureDefs
            .GetByIdAsync(FeatureDefId, Arg.Any<CancellationToken>())
            .Returns((TenantFeatureDefinition?)null);
        var command = BuildCommand([new UpsertTenantPlanFeatureRequest("feature-def-id", "10")]);

        TenantPlan? added = null;
        await _plans.AddAsync(Arg.Do<TenantPlan>(p => added = p), Arg.Any<CancellationToken>());

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        added.Should().NotBeNull();
        added!.Features.Should().BeEmpty();
    }
}
