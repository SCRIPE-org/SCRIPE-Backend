using AstraFlow.Assertions;
using Compliance.Application.Abstractions;
using Compliance.Application.Commands.Retention;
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
/// <see cref="UpdateRetentionPolicyCommand"/> for the "complianceretention" resource -- Wave 3 of
/// <c>SCRIPE_FieldLevelSecurity_Tier2_Rollout_Plan_2026-08-27.md</c>.
///
/// Wires the real behavior in front of the real
/// <see cref="UpdateRetentionPolicyCommandHandler.Handle"/> as the pipeline's <c>next</c>
/// delegate -- only <see cref="IRestrictedFieldsResolver"/> and the handler's own infra
/// dependencies are mocked, so a rejection here means the handler genuinely never ran and the
/// policy genuinely never changed.
///
/// No property on this command has a live PII/financial candidate (per the rollout plan); <see
/// cref="RetentionPolicy.ExpiryAction"/> is used as the test stand-in for the wired
/// <c>RestrictableResource</c> key, matching the command's own doc comment. ExpiryAction is
/// required and domain-validated ("Anonymize"/"Delete" only), so no omission/patch case applies.
/// </summary>
public sealed class UpdateRetentionPolicyFieldRestrictionTests
{
    private readonly IRetentionPolicyRepository _policyRepo =
        Substitute.For<IRetentionPolicyRepository>();
    private readonly IComplianceUnitOfWork _uow = Substitute.For<IComplianceUnitOfWork>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver =
        Substitute.For<IRestrictedFieldsResolver>();

    private readonly UpdateRetentionPolicyCommandHandler _handler;
    private readonly FieldRestrictionEnforcementBehavior<
        UpdateRetentionPolicyCommand,
        Result
    > _behavior;
    private readonly RetentionPolicy _policy;

    private static readonly Guid TenantId = Guid.NewGuid();
    private static readonly Guid PolicyId = Guid.NewGuid();

    public UpdateRetentionPolicyFieldRestrictionTests()
    {
        _l[Arg.Any<string>(), Arg.Any<object>()].Returns("Field is restricted for this resource");

        _policy = new RetentionPolicy
        {
            Id = PolicyId,
            TenantId = TenantId,
            RetentionDays = 90,
            MinRetentionDays = 30,
            MaxRetentionDays = 2555,
            ExpiryAction = "Anonymize",
        };
        _policyRepo.GetByIdAsync(PolicyId, Arg.Any<CancellationToken>()).Returns(_policy);

        _handler = new UpdateRetentionPolicyCommandHandler(_policyRepo, _uow);

        _behavior = new FieldRestrictionEnforcementBehavior<UpdateRetentionPolicyCommand, Result>(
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

    private Task<Result> RunThroughBehavior(UpdateRetentionPolicyCommand command) =>
        _behavior.Handle(
            command,
            () => _handler.Handle(command, CancellationToken.None),
            CancellationToken.None
        );

    private static UpdateRetentionPolicyCommand Command(string expiryAction) =>
        new(TenantId, PolicyId, 120, expiryAction, true);

    // (a) ExpiryAction restricted, real value sent -> Forbidden, policy unchanged, no save.
    [Fact]
    public async Task Handle_ExpiryActionRestricted_RealValueSent_ReturnsForbidden_AndLeavesPolicyUnchanged()
    {
        SetRestrictedFields("complianceretention", "ExpiryAction");

        var result = await RunThroughBehavior(Command("Delete"));

        var error = result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        error.Type.Should().Be(ErrorType.Forbidden);
        error.Message.Should().NotContain("Delete");
        error.Message.Should().NotContain("ExpiryAction");
        _policy.ExpiryAction.Should().Be("Anonymize");
        _policy.RetentionDays.Should().Be(90);
        await _uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (b) ExpiryAction NOT restricted, real value sent -> unchanged behavior, update succeeds.
    [Fact]
    public async Task Handle_ExpiryActionNotRestricted_RealValueSent_UpdatesExpiryAction()
    {
        SetRestrictedFields("complianceretention"); // nothing restricted

        var result = await RunThroughBehavior(Command("Delete"));

        result.ShouldBeSuccess();
        _policy.ExpiryAction.Should().Be("Delete");
        await _uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (c) Restriction configured on a DIFFERENT resource key -> unaffected passthrough.
    [Fact]
    public async Task Handle_RestrictionOnDifferentResourceKey_DoesNotAffectRetentionPolicyWrite()
    {
        SetRestrictedFields("someOtherResource", "ExpiryAction");
        SetRestrictedFields("complianceretention"); // this resource itself has nothing restricted

        var result = await RunThroughBehavior(Command("Delete"));

        result.ShouldBeSuccess();
        _policy.ExpiryAction.Should().Be("Delete");
        await _uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
