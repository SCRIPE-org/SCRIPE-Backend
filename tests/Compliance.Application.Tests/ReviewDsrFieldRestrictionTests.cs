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
using Core.Application.Services;
using NSubstitute;
using TestCommon.Helpers;
using Xunit;

namespace Compliance.Application.Tests;

/// <summary>
/// Exercises the cached permission resolver, write pipeline and tracked DSR together.
/// </summary>
public sealed class ReviewDsrFieldRestrictionTests
{
    private readonly IDataSubjectRequestRepository _dsrRepo =
        Substitute.For<IDataSubjectRequestRepository>();
    private readonly IComplianceUnitOfWork _uow = Substitute.For<IComplianceUnitOfWork>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly Dictionary<string, List<string>> _restrictions = new();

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
        _currentUser.EffectiveTenantId.Returns(TenantId);
        _currentUser.RestrictedFields.Returns(_restrictions);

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
            new RestrictedFieldsResolver(_currentUser),
            _l
        );
    }

    private Task<Result> RunThroughBehavior(ReviewDsrCommand command) =>
        _behavior.Handle(
            command,
            () => _handler.Handle(command, CancellationToken.None),
            CancellationToken.None
        );

    private static ReviewDsrCommand Command(string? resolution) =>
        new(DsrId, true, ReviewingUserId, resolution);

    [Theory]
    [InlineData("compliance_dsr", "Notes")]
    [InlineData("ComplianceDsr", "StatusHistory.Notes")]
    [InlineData("compliance_dsr", "Resolution")]
    [InlineData("compliance_dsr", "Reason")]
    public async Task RestrictedCancellation_RejectsReasonBeforeChangingHistory(
        string resource,
        string field
    )
    {
        _restrictions[resource] = [field];
        var handler = new CancelDsrCommandHandler(_dsrRepo, _uow, _currentUser);
        var command = new CancelDsrCommand(DsrId, ReviewingUserId, "private reason");

        var result = await handler.Handle(command, default);

        var error = result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        error.Type.Should().Be(ErrorType.Forbidden);
        error.Message.Should().NotContain("private reason");
        _dsr.Status.Should().Be(DsrStatus.Pending);
        _dsr.StatusHistory.Should().BeEmpty();
        await _uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(true, null, "Cancelled")]
    [InlineData(false, "requested by subject", "requested by subject")]
    public async Task Cancellation_AllowsSystemNoteOrAuthorizedReason(
        bool restrictNotes,
        string? reason,
        string expected
    )
    {
        if (restrictNotes)
            _restrictions["compliance_dsr"] = ["Notes"];
        var handler = new CancelDsrCommandHandler(_dsrRepo, _uow, _currentUser);
        var command = new CancelDsrCommand(DsrId, ReviewingUserId, reason);

        (await handler.Handle(command, default)).ShouldBeSuccess();

        _dsr.Status.Should().Be(DsrStatus.Cancelled);
        var entry = _dsr.StatusHistory.Single();
        entry.Notes.Should().Be(expected);
        entry.ChangedByUserId.Should().Be(ReviewingUserId);
        await _uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("compliance_dsr", "Resolution")]
    [InlineData("compliancedsr", "Resolution")]
    [InlineData("COMPLIANCE_DSR", "resolution")]
    [InlineData("compliance_dsr", "StatusHistory.Notes")]
    public async Task RestrictedReview_RefusesTextBeforeMutation(string resource, string field)
    {
        _restrictions[resource] = [field];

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
        _restrictions["someOtherResource"] = ["Resolution"];

        var result = await RunThroughBehavior(Command(resolution: "new resolution"));

        result.ShouldBeSuccess();
        _dsr.Resolution.Should().Be("new resolution");
        await _uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("compliancedsr")]
    [InlineData("compliance_dsr")]
    public async Task RestrictedReview_OmissionPreservesResolutionAndAuditsActor(string resource)
    {
        _restrictions[resource] = ["Resolution"];

        var result = await RunThroughBehavior(Command(null));

        result.ShouldBeSuccess();
        _dsr.Resolution.Should().Be(OriginalResolution);
        _dsr.AssignedToUserId.Should().Be(ReviewingUserId);
        _dsr.StatusHistory.Single().ChangedByUserId.Should().Be(ReviewingUserId);
        _dsr.StatusHistory.Single().Notes.Should().BeNull();
        await _uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RestrictedDirectReview_DoesNotScheduleErasureOrChangeHistory()
    {
        _dsr.RequestType = DsrRequestType.Erasure;
        _restrictions["compliance_dsr"] = ["Resolution"];

        var result = await _handler.Handle(Command("text"), CancellationToken.None);

        result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        _dsr.Status.Should().Be(DsrStatus.Pending);
        _dsr.ErasureExecuteAfter.Should().BeNull();
        _dsr.Resolution.Should().Be(OriginalResolution);
        _dsr.StatusHistory.Count.Should().Be(0);
        await _uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UnrestrictedReview_OmissionStillClearsResolution()
    {
        (await RunThroughBehavior(Command(null))).ShouldBeSuccess();
        _dsr.Resolution.Should().BeNull();
    }

    [Fact]
    public async Task MixedKeys_UnionRestrictionsWithoutChangingThePermissionCache()
    {
        _restrictions["compliance_dsr"] = ["SubjectEmail"];
        _restrictions["ComplianceDsr"] = ["Resolution"];

        (await RunThroughBehavior(Command("text"))).ShouldBeFailure(ErrorCodes.FieldRestricted);
        _restrictions["compliance_dsr"].Single().Should().Be("SubjectEmail");
        _currentUser.IsSystemProtectedAdmin.Returns(true);
        (await RunThroughBehavior(Command("authorized"))).ShouldBeSuccess();
    }
}
