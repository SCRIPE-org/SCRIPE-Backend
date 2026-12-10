using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.Localization;
using Hrms.Application.Abstractions;
using Hrms.Application.Commands;
using Hrms.Domain.Entities;
using Hrms.Domain.Interfaces;
using NSubstitute;
using TestCommon.Helpers;
using Xunit;

namespace Hrms.Application.Tests.Commands;

using Entity = Hrms.Domain.Entities.Qualification;

/// <summary>
/// Proves <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/> correctly guards
/// <see cref="UpdateQualificationCommand"/> for the "qualifications" FLS resource key, per
/// Wave 1 of <c>SCRIPE_FieldLevelSecurity_Tier2_Rollout_Plan_2026-08-27.md</c>.
///
/// Every test wires the real behavior in front of the real
/// <see cref="UpdateQualificationCommandHandler.Handle"/> as the pipeline's <c>next</c>
/// delegate. Only <see cref="IRestrictedFieldsResolver"/> and the handler's own infra
/// dependencies are mocked -- so a rejection here means the handler genuinely never ran and
/// the qualification's fields genuinely never changed, not merely that some layer returned
/// an error.
/// </summary>
public sealed class UpdateQualificationFieldRestrictionTests
{
    private readonly IQualificationRepository _repository =
        Substitute.For<IQualificationRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IHrmsUnitOfWork _unitOfWork = Substitute.For<IHrmsUnitOfWork>();
    private readonly IStaffReader _staffReader = Substitute.For<IStaffReader>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IStaffMemberRepository _staffRepository =
        Substitute.For<IStaffMemberRepository>();
    private readonly IOperationalScopeAccessResolver _scopeResolver =
        Substitute.For<IOperationalScopeAccessResolver>();
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver =
        Substitute.For<IRestrictedFieldsResolver>();

    private readonly UpdateQualificationCommandHandler _handler;
    private readonly FieldRestrictionEnforcementBehavior<
        UpdateQualificationCommand,
        Result
    > _behavior;
    private readonly Entity _qualification;

    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _staffMemberId = Guid.NewGuid();
    private readonly Guid _qualificationId = Guid.NewGuid();
    private const string EncryptedId = "enc-id";
    private const string OriginalInstitution = "Original University";

    public UpdateQualificationFieldRestrictionTests()
    {
        _currentUser.TenantId.Returns(_tenantId);
        _l[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        _l[Arg.Any<string>(), Arg.Any<object>()].Returns("Field is restricted for this resource");
        _idEncryption.TryDecrypt(EncryptedId).Returns(_qualificationId);
        _idEncryption.TryDecrypt("stf_1").Returns(_staffMemberId);
        _staffRepository
            .GetByIdAsync(_staffMemberId, Arg.Any<CancellationToken>())
            .Returns(new StaffMember { Id = _staffMemberId, TenantId = _tenantId });
        _staffReader
            .GetByIdAsync(_tenantId, _staffMemberId, Arg.Any<CancellationToken>())
            .Returns(
                new StaffSummary(_staffMemberId, _tenantId, "Test Staff", "test@example.com", true)
            );
        _scopeResolver
            .HasTenantWideScopeAsync(
                _tenantId,
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        _scopeResolver
            .CanAccessBranchAsync(
                _tenantId,
                Arg.Any<Guid>(),
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);

        _qualification = new Entity
        {
            Id = _qualificationId,
            TenantId = _tenantId,
            StaffMemberId = "stf_1",
            Title = "BSc Sports Science",
            Institution = OriginalInstitution,
            AwardedOn = new DateTime(2019, 6, 1),
        };
        _repository
            .GetByIdAsync(_qualificationId, Arg.Any<CancellationToken>())
            .Returns(_qualification);

        _handler = new UpdateQualificationCommandHandler(
            _repository,
            _idEncryption,
            _unitOfWork,
            _staffReader,
            _l,
            _currentUser,
            _staffRepository,
            _scopeResolver
        );

        _behavior = new FieldRestrictionEnforcementBehavior<UpdateQualificationCommand, Result>(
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

    private Task<Result> RunThroughBehavior(UpdateQualificationCommand command) =>
        _behavior.Handle(
            command,
            () => _handler.Handle(command, CancellationToken.None),
            CancellationToken.None
        );

    private static UpdateQualificationCommand MakeCommand(string? institution) =>
        new(EncryptedId, "stf_1", "BSc Sports Science", institution, new DateTime(2019, 6, 1));

    // (a) Institution restricted for "qualifications", real non-default value sent ->
    // Forbidden, qualification left unchanged, nothing saved.
    [Fact]
    public async Task Handle_InstitutionRestricted_RealValueSent_ReturnsForbidden_AndLeavesEntityUnchanged()
    {
        SetRestrictedFields("qualifications", "Institution");

        var command = MakeCommand("Attacker Institute");

        var result = await RunThroughBehavior(command);

        var error = result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        error.Type.Should().Be(ErrorType.Forbidden);
        error.Message.Should().NotContain("Attacker Institute");
        error.Message.Should().NotContain("Institution");
        _qualification.Institution.Should().Be(OriginalInstitution);
        _repository.DidNotReceive().Update(Arg.Any<Entity>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (b) Institution NOT restricted, same value sent -> update succeeds normally.
    [Fact]
    public async Task Handle_InstitutionNotRestricted_RealValueSent_UpdatesInstitution()
    {
        SetRestrictedFields("qualifications"); // nothing restricted for "qualifications"

        var command = MakeCommand("New Institute");

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _qualification.Institution.Should().Be("New Institute");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (c) Institution restricted, but only under a DIFFERENT resource key
    // ("certifications", not "qualifications") -> passes through unaffected. Proves the
    // resource-key scoping actually matters, not just "any restriction blocks everything".
    [Fact]
    public async Task Handle_InstitutionRestrictedUnderDifferentResource_PassesThrough_AndUpdatesInstitution()
    {
        SetRestrictedFields("qualifications"); // nothing restricted for the real resource
        SetRestrictedFields("certifications", "Institution"); // restricted only under a different key

        var command = MakeCommand("New Institute");

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _qualification.Institution.Should().Be("New Institute");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (d) Institution restricted, but the handler is NOT patch-safe for this field -- sending
    // null unconditionally clears it (the accepted limitation documented on
    // UpdateQualificationCommand.RestrictableResource). Institution's runtime value is then
    // default(string) = null, so the behavior cannot distinguish "omitted" from "explicit
    // null" and lets the write proceed, silently clearing the field. This is the known,
    // accepted trade-off -- not asserted as a bug -- documented here so the gap stays visible.
    [Fact]
    public async Task Handle_InstitutionRestricted_NullSent_PassesThrough_AndClearsInstitution()
    {
        SetRestrictedFields("qualifications", "Institution");

        var command = MakeCommand(null);

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _qualification.Institution.Should().BeNull();
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
