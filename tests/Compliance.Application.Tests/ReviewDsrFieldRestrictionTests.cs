using AstraFlow.Assertions;
using Compliance.Application.Abstractions;
using Compliance.Application.Commands.Dsr;
using Compliance.Domain.Entities;
using Compliance.Domain.Enums;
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
/// <see cref="ReviewDsrCommand"/> for the "compliancedsr" resource -- Wave 3 of
/// <c>SCRIPE_FieldLevelSecurity_Tier2_Rollout_Plan_2026-08-27.md</c>.
///
/// Wires the real behavior in front of the real <see cref="ReviewDsrCommandHandler.Handle"/> as
/// the pipeline's <c>next</c> delegate -- only <see cref="IRestrictedFieldsResolver"/> and the
/// handler's own infra dependencies are mocked, so a rejection here means the handler genuinely
/// never ran and the DSR genuinely never changed.
///
/// Only <see cref="ReviewDsrCommand.Resolution"/> is exercised as a restriction candidate.
/// <see cref="ReviewDsrCommand.ReviewingUserId"/> is deliberately NOT tested as restrictable --
/// <c>ComplianceDsrController.ReviewDsr</c> always constructs it from <c>currentUser.Id</c>
/// (never from the request DTO, confirmed by reading the controller action), so it is a real
/// non-empty Guid on every call and marking it restricted would block the endpoint outright with
/// no legitimate bypass.
/// </summary>
public sealed class ReviewDsrFieldRestrictionTests
{
    private readonly IDataSubjectRequestRepository _dsrRepo =
        Substitute.For<IDataSubjectRequestRepository>();
    private readonly IComplianceUnitOfWork _uow = Substitute.For<IComplianceUnitOfWork>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver =
        Substitute.For<IRestrictedFieldsResolver>();

    private readonly ReviewDsrCommandHandler _handler;
    private readonly FieldRestrictionEnforcementBehavior<ReviewDsrCommand, Result> _behavior;
    private readonly DataSubjectRequest _dsr;

    private static readonly Guid TenantId = Guid.NewGuid();
    private static readonly Guid DsrId = Guid.NewGuid();
    private static readonly Guid ReviewingUserId = Guid.NewGuid();
    private const string OriginalResolution = "original resolution";

    public ReviewDsrFieldRestrictionTests()
    {
        _l[Arg.Any<string>(), Arg.Any<object>()].Returns("Field is restricted for this resource");
        _currentUser.TenantId.Returns(TenantId);

        _dsr = new DataSubjectRequest
        {
            Id = DsrId,
            TenantId = TenantId,
            SubjectType = SubjectType.CustomerAccount,
            SubjectId = Guid.NewGuid(),
            SubjectEmail = "subject@example.test",
            RequestType = DsrRequestType.Export,
            RegulationProfileId = Guid.NewGuid(),
            Status = DsrStatus.Pending,
            Deadline = DateTime.UtcNow.AddDays(30),
            Resolution = OriginalResolution,
        };
        _dsrRepo.GetWithHistoryForUpdateAsync(DsrId, Arg.Any<CancellationToken>()).Returns(_dsr);

        _handler = new ReviewDsrCommandHandler(_dsrRepo, _uow, _currentUser);

        _behavior = new FieldRestrictionEnforcementBehavior<ReviewDsrCommand, Result>(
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

    private Task<Result> RunThroughBehavior(ReviewDsrCommand command) =>
        _behavior.Handle(
            command,
            () => _handler.Handle(command, CancellationToken.None),
            CancellationToken.None
        );

    private static ReviewDsrCommand Command(string? resolution) =>
        new(DsrId, true, ReviewingUserId, resolution);

    // (a) Resolution restricted, real value sent -> Forbidden, DSR unchanged, no save.
    [Fact]
    public async Task Handle_ResolutionRestricted_RealValueSent_ReturnsForbidden_AndLeavesDsrUnchanged()
    {
        SetRestrictedFields("compliancedsr", "Resolution");

        var result = await RunThroughBehavior(Command(resolution: "attacker resolution"));

        var error = result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        error.Type.Should().Be(ErrorType.Forbidden);
        error.Message.Should().NotContain("attacker resolution");
        error.Message.Should().NotContain("Resolution");
        _dsr.Resolution.Should().Be(OriginalResolution);
        _dsr.Status.Should().Be(DsrStatus.Pending);
        await _uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (b) Resolution NOT restricted, real value sent -> unchanged behavior, review succeeds.
    [Fact]
    public async Task Handle_ResolutionNotRestricted_RealValueSent_UpdatesResolution()
    {
        SetRestrictedFields("compliancedsr"); // nothing restricted

        var result = await RunThroughBehavior(Command(resolution: "new resolution"));

        result.ShouldBeSuccess();
        _dsr.Resolution.Should().Be("new resolution");
        _dsr.Status.Should().Be(DsrStatus.Approved);
        await _uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (c) Restriction configured on a DIFFERENT resource key -> unaffected passthrough.
    [Fact]
    public async Task Handle_RestrictionOnDifferentResourceKey_DoesNotAffectDsrWrite()
    {
        SetRestrictedFields("someOtherResource", "Resolution");
        SetRestrictedFields("compliancedsr"); // this resource itself has nothing restricted

        var result = await RunThroughBehavior(Command(resolution: "new resolution"));

        result.ShouldBeSuccess();
        _dsr.Resolution.Should().Be("new resolution");
        await _uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (d) Resolution restricted, request OMITS Resolution (sends null) -> passthrough, not
    // rejected -- null is the CLR default, indistinguishable from "not sent" by this mechanism.
    // Documented limitation: the handler's own unconditional assignment still clears the field.
    [Fact]
    public async Task Handle_ResolutionRestricted_RequestOmitsResolution_PassesThrough_ButClearsField()
    {
        SetRestrictedFields("compliancedsr", "Resolution");

        var result = await RunThroughBehavior(Command(resolution: null));

        result.ShouldBeSuccess();
        _dsr.Resolution.Should().BeNull();
        await _uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
