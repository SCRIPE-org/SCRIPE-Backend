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
/// <see cref="UpdateRegulationCommand"/> for the "complianceregulations" resource -- Wave 3 of
/// <c>SCRIPE_FieldLevelSecurity_Tier2_Rollout_Plan_2026-08-27.md</c>.
///
/// Wires the real behavior in front of the real <see cref="UpdateRegulationCommandHandler.Handle"/>
/// as the pipeline's <c>next</c> delegate -- only <see cref="IRestrictedFieldsResolver"/> and the
/// handler's own infra dependencies are mocked, so a rejection here means the handler genuinely
/// never ran and the regulation genuinely never changed.
///
/// No property on this command has a live PII/financial candidate (per the rollout plan); <see
/// cref="RegulationProfile.Name"/> is used as the test stand-in for the wired
/// <see cref="Compliance.Application.Commands.Regulations.UpdateRegulationCommand.RestrictableResource"/>
/// key, matching the command's own doc comment. Name is required and non-nullable, so no
/// omission/patch case applies -- there is no legitimate "send an update without a Name".
/// </summary>
public sealed class UpdateRegulationFieldRestrictionTests
{
    private readonly IComplianceUnitOfWork _unitOfWork = Substitute.For<IComplianceUnitOfWork>();
    private readonly IRegulationProfileRepository _repository =
        Substitute.For<IRegulationProfileRepository>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver =
        Substitute.For<IRestrictedFieldsResolver>();

    private readonly UpdateRegulationCommandHandler _handler;
    private readonly FieldRestrictionEnforcementBehavior<UpdateRegulationCommand, Result> _behavior;
    private readonly RegulationProfile _regulation;

    private static readonly Guid RegulationId = Guid.NewGuid();
    private const string OriginalName = "General Data Protection Regulation";

    public UpdateRegulationFieldRestrictionTests()
    {
        _l[Arg.Any<string>(), Arg.Any<object>()].Returns("Field is restricted for this resource");

        _regulation = new RegulationProfile
        {
            Id = RegulationId,
            Code = "GDPR",
            Name = OriginalName,
        };
        _repository.GetByIdAsync(RegulationId, Arg.Any<CancellationToken>()).Returns(_regulation);

        _handler = new UpdateRegulationCommandHandler(_unitOfWork, _repository);

        _behavior = new FieldRestrictionEnforcementBehavior<UpdateRegulationCommand, Result>(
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

    private Task<Result> RunThroughBehavior(UpdateRegulationCommand command) =>
        _behavior.Handle(
            command,
            () => _handler.Handle(command, CancellationToken.None),
            CancellationToken.None
        );

    private static UpdateRegulationCommand Command(string name) =>
        new(RegulationId, "GDPR", name, "EU", 30, null, null, true);

    // (a) Name restricted, real value sent -> Forbidden, regulation unchanged, no save.
    [Fact]
    public async Task Handle_NameRestricted_RealValueSent_ReturnsForbidden_AndLeavesRegulationUnchanged()
    {
        SetRestrictedFields("complianceregulations", "Name");

        var result = await RunThroughBehavior(Command("Attacker Name"));

        var error = result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        error.Type.Should().Be(ErrorType.Forbidden);
        error.Message.Should().NotContain("Attacker Name");
        error.Message.Should().NotContain("Name");
        _regulation.Name.Should().Be(OriginalName);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (b) Name NOT restricted, real value sent -> unchanged behavior, update succeeds.
    [Fact]
    public async Task Handle_NameNotRestricted_RealValueSent_UpdatesName()
    {
        SetRestrictedFields("complianceregulations"); // nothing restricted

        var result = await RunThroughBehavior(Command("New Regulation Name"));

        result.ShouldBeSuccess();
        _regulation.Name.Should().Be("New Regulation Name");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (c) Restriction configured on a DIFFERENT resource key -> unaffected passthrough.
    [Fact]
    public async Task Handle_RestrictionOnDifferentResourceKey_DoesNotAffectRegulationWrite()
    {
        SetRestrictedFields("someOtherResource", "Name");
        SetRestrictedFields("complianceregulations"); // this resource itself has nothing restricted

        var result = await RunThroughBehavior(Command("New Regulation Name"));

        result.ShouldBeSuccess();
        _regulation.Name.Should().Be("New Regulation Name");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
