using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.Localization;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.TenantPlans.UpdateTenantPlan;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using NSubstitute;
using TestCommon.Helpers;
using Xunit;

namespace Entitlements.Application.Tests;

/// <summary>
/// FLS write-path Tier 2: <see cref="UpdateTenantPlanCommand"/> is a full-replace surface for its
/// <c>Features</c>/<c>Prices</c> child collections (soft-delete-all-then-rebuild), so it
/// implements <see cref="IBlanketRestrictedWrite"/> rather than the precise per-property
/// <see cref="IHasRestrictableFields"/> check -- see the command's own remarks.
///
/// Wires the real <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/> in front
/// of the real <see cref="UpdateTenantPlanCommandHandler.Handle"/> (only
/// <see cref="IRestrictedFieldsResolver"/> and the handler's own repository/unit-of-work
/// dependencies are mocked), so a rejection here means the handler genuinely never ran and the
/// plan's fields genuinely never changed.
/// </summary>
public sealed class UpdateTenantPlanFieldRestrictionTests
{
    private readonly ITenantPlanRepository _plans = Substitute.For<ITenantPlanRepository>();
    private readonly ITenantFeatureDefinitionRepository _featureDefs =
        Substitute.For<ITenantFeatureDefinitionRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IEntitlementsUnitOfWork _unitOfWork =
        Substitute.For<IEntitlementsUnitOfWork>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver =
        Substitute.For<IRestrictedFieldsResolver>();

    private readonly UpdateTenantPlanCommandHandler _handler;
    private readonly FieldRestrictionEnforcementBehavior<UpdateTenantPlanCommand, Result> _behavior;
    private readonly TenantPlan _plan;

    private static readonly Guid PlanId = Guid.NewGuid();
    private static readonly Guid TenantId = Guid.NewGuid();
    private const string EncodedPlanId = "encrypted-plan-id";
    private const string EncodedTenantId = "encrypted-tenant-id";
    private const string OriginalName = "Original Plan Name";

    public UpdateTenantPlanFieldRestrictionTests()
    {
        _localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        _localizer[Arg.Any<string>(), Arg.Any<object>()].Returns(ci => ci.ArgAt<string>(0));
        _localizer.NotFound(Arg.Any<string>()).Returns(ci => $"{ci.Arg<string>()} not found");

        _idEncryption.TryDecrypt(EncodedPlanId).Returns(PlanId);
        _idEncryption.TryDecrypt(EncodedTenantId).Returns(TenantId);

        _plan = new TenantPlan
        {
            Id = PlanId,
            TenantId = TenantId,
            Name = OriginalName,
            Status = PlanStatus.Draft,
            IsDeleted = false,
        };
        _plans.GetByIdAsync(PlanId, Arg.Any<CancellationToken>()).Returns(_plan);
        _plans
            .NameExistsAsync(
                TenantId,
                Arg.Any<string>(),
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(false);

        _handler = new UpdateTenantPlanCommandHandler(
            _plans,
            _featureDefs,
            _idEncryption,
            _unitOfWork,
            _localizer
        );

        _behavior = new FieldRestrictionEnforcementBehavior<UpdateTenantPlanCommand, Result>(
            _restrictedFieldsResolver,
            _localizer
        );
    }

    private void SetRestrictedFields(string resource, params string[] fields)
    {
        var set = new HashSet<string>(fields, StringComparer.OrdinalIgnoreCase);
        _restrictedFieldsResolver
            .GetRestrictedFieldsAsync(resource, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(set));
    }

    private static UpdateTenantPlanCommand BuildCommand(string name = "New Plan Name") =>
        new(
            EncodedPlanId,
            EncodedTenantId,
            name,
            null,
            null,
            null,
            null,
            true,
            true,
            null,
            null,
            null,
            null,
            0,
            true,
            true,
            false,
            true,
            true,
            false,
            0,
            0,
            null,
            0,
            0,
            null,
            null
        );

    private Task<Result> RunThroughBehavior(UpdateTenantPlanCommand command) =>
        _behavior.Handle(
            command,
            () => _handler.Handle(command, CancellationToken.None),
            CancellationToken.None
        );

    [Fact]
    public void Command_ImplementsBlanketRestrictedWrite_ForTenantPlansResource()
    {
        var command = BuildCommand();

        command.Should().BeAssignableTo<IBlanketRestrictedWrite>();
        ((IBlanketRestrictedWrite)command).RestrictableResource.Should().Be("tenantplans");
    }

    // (a)/(b) regression safety -- nothing restricted on "tenantplans" -- behaves exactly as
    // before, update proceeds and persists.
    [Fact]
    public async Task Handle_NothingRestrictedOnTenantPlans_UpdatesPlan()
    {
        SetRestrictedFields("tenantplans"); // nothing restricted

        var command = BuildCommand("New Plan Name");

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _plan.Name.Should().Be("New Plan Name");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (a) ANY field restricted on "tenantplans" -> Forbidden, entity unchanged, no SaveChanges.
    // Blanket means the specific restricted field name is irrelevant -- there is no per-property
    // signal a generic check could inspect on a full-replace command.
    [Fact]
    public async Task Handle_AnyFieldRestrictedOnTenantPlans_ReturnsForbidden_AndLeavesPlanUnchanged()
    {
        SetRestrictedFields("tenantplans", "SomeUnrelatedRestrictedField");

        var command = BuildCommand("Attacker Plan Name");

        var result = await RunThroughBehavior(command);

        var error = result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        error.Type.Should().Be(ErrorType.Forbidden);
        error.Message.Should().NotContain("Attacker Plan Name");
        _plan.Name.Should().Be(OriginalName);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
        await _plans
            .DidNotReceive()
            .SoftDeleteFeaturesAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await _plans
            .DidNotReceive()
            .SoftDeletePricesAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    // (c) restriction configured on a DIFFERENT resource key -> unaffected passthrough. The
    // behavior resolves restricted fields keyed strictly by "tenantplans"; a restriction on some
    // unrelated resource must not leak into this check.
    [Fact]
    public async Task Handle_RestrictionOnDifferentResource_DoesNotAffectTenantPlansWrite()
    {
        SetRestrictedFields("admins", "Email");
        SetRestrictedFields("tenantplans"); // nothing restricted for this resource

        var command = BuildCommand("New Plan Name");

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _plan.Name.Should().Be("New Plan Name");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
