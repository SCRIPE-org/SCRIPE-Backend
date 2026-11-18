using AstraFlow.Assertions;
using Compliance.Application.Abstractions;
using Compliance.Application.Commands.Regulations;
using Compliance.Domain.Entities;
using Compliance.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.Localization;
using NSubstitute;
using TestCommon.Helpers;
using Xunit;

namespace Compliance.Application.Tests;

/// <summary>
/// Proves <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/> correctly guards
/// <see cref="UpdateConsentPurposeCommand"/> for the "complianceregulations" resource -- Wave 3
/// of <c>SCRIPE_FieldLevelSecurity_Tier2_Rollout_Plan_2026-08-27.md</c>. This command shares its
/// resource key with <see cref="UpdateRegulationCommand"/> (same controller, no <c>[Resource]</c>
/// override), so a restriction configured for "complianceregulations" gates both writes.
///
/// Wires the real behavior in front of the real
/// <see cref="UpdateConsentPurposeCommandHandler.Handle"/> as the pipeline's <c>next</c> delegate
/// -- only <see cref="IRestrictedFieldsResolver"/> and the handler's own infra dependencies are
/// mocked, so a rejection here means the handler genuinely never ran and the purpose genuinely
/// never changed.
/// </summary>
public sealed class UpdateConsentPurposeFieldRestrictionTests
{
    private readonly IComplianceUnitOfWork _unitOfWork = Substitute.For<IComplianceUnitOfWork>();
    private readonly IConsentPurposeRepository _repository =
        Substitute.For<IConsentPurposeRepository>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver =
        Substitute.For<IRestrictedFieldsResolver>();

    private readonly UpdateConsentPurposeCommandHandler _handler;
    private readonly FieldRestrictionEnforcementBehavior<
        UpdateConsentPurposeCommand,
        Result
    > _behavior;
    private readonly ConsentPurpose _purpose;

    private static readonly Guid PurposeId = Guid.NewGuid();
    private const string OriginalDescription = "original description";

    public UpdateConsentPurposeFieldRestrictionTests()
    {
        _l[Arg.Any<string>(), Arg.Any<object>()].Returns("Field is restricted for this resource");

        _purpose = new ConsentPurpose
        {
            Id = PurposeId,
            Key = "marketing",
            Name = "Marketing",
            Description = OriginalDescription,
        };
        _repository.GetByIdAsync(PurposeId, Arg.Any<CancellationToken>()).Returns(_purpose);

        _handler = new UpdateConsentPurposeCommandHandler(_unitOfWork, _repository);

        _behavior = new FieldRestrictionEnforcementBehavior<UpdateConsentPurposeCommand, Result>(
            _restrictedFieldsResolver,
            _l
        );
    }

    private void SetRestrictedFields(string resource, params string[] fields)
    {
        var set = new HashSet<string>(fields, StringComparer.OrdinalIgnoreCase);
        _restrictedFieldsResolver
            .GetRestrictedFieldsAsync(resource, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(set));
    }

    private Task<Result> RunThroughBehavior(UpdateConsentPurposeCommand command) =>
        _behavior.Handle(
            command,
            () => _handler.Handle(command, CancellationToken.None),
            CancellationToken.None
        );

    private static UpdateConsentPurposeCommand Command(string? description) =>
        new(PurposeId, "marketing", "Marketing", description, "consent", false, 1);

    // (a) Description restricted, real value sent -> Forbidden, purpose unchanged, no save.
    [Fact]
    public async Task Handle_DescriptionRestricted_RealValueSent_ReturnsForbidden_AndLeavesPurposeUnchanged()
    {
        SetRestrictedFields("complianceregulations", "Description");

        var result = await RunThroughBehavior(Command(description: "attacker description"));

        var error = result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        error.Type.Should().Be(ErrorType.Forbidden);
        error.Message.Should().NotContain("attacker description");
        error.Message.Should().NotContain("Description");
        _purpose.Description.Should().Be(OriginalDescription);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (b) Description NOT restricted, real value sent -> unchanged behavior, update succeeds.
    [Fact]
    public async Task Handle_DescriptionNotRestricted_RealValueSent_UpdatesDescription()
    {
        SetRestrictedFields("complianceregulations"); // nothing restricted

        var result = await RunThroughBehavior(Command(description: "new description"));

        result.ShouldBeSuccess();
        _purpose.Description.Should().Be("new description");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (c) Restriction configured on a DIFFERENT resource key -> unaffected passthrough.
    [Fact]
    public async Task Handle_RestrictionOnDifferentResourceKey_DoesNotAffectConsentPurposeWrite()
    {
        SetRestrictedFields("someOtherResource", "Description");
        SetRestrictedFields("complianceregulations"); // this resource itself has nothing restricted

        var result = await RunThroughBehavior(Command(description: "new description"));

        result.ShouldBeSuccess();
        _purpose.Description.Should().Be("new description");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (d) Description restricted, request OMITS Description (sends null) -> passthrough, not
    // rejected -- null is the CLR default, indistinguishable from "not sent" by this mechanism.
    // Documented limitation: the handler's own unconditional assignment still clears the field.
    [Fact]
    public async Task Handle_DescriptionRestricted_RequestOmitsDescription_PassesThrough_ButClearsField()
    {
        SetRestrictedFields("complianceregulations", "Description");

        var result = await RunThroughBehavior(Command(description: null));

        result.ShouldBeSuccess();
        _purpose.Description.Should().BeNull();
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
