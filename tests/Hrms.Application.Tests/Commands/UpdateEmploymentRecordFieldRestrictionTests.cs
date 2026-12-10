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

using Entity = Hrms.Domain.Entities.EmploymentRecord;

/// <summary>
/// Proves <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/> correctly guards
/// <see cref="UpdateEmploymentRecordCommand"/> for the "employment-records" FLS resource key,
/// per Wave 1 of <c>SCRIPE_FieldLevelSecurity_Tier2_Rollout_Plan_2026-08-27.md</c>.
///
/// Every test wires the real behavior in front of the real
/// <see cref="UpdateEmploymentRecordCommandHandler.Handle"/> as the pipeline's <c>next</c>
/// delegate. Only <see cref="IRestrictedFieldsResolver"/> and the handler's own infra
/// dependencies are mocked -- so a rejection here means the handler genuinely never ran and
/// the employment record's fields genuinely never changed, not merely that some layer
/// returned an error.
/// </summary>
public sealed class UpdateEmploymentRecordFieldRestrictionTests
{
    private readonly IEmploymentRecordRepository _repository =
        Substitute.For<IEmploymentRecordRepository>();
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

    private readonly UpdateEmploymentRecordCommandHandler _handler;
    private readonly FieldRestrictionEnforcementBehavior<
        UpdateEmploymentRecordCommand,
        Result
    > _behavior;
    private readonly Entity _employmentRecord;

    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _staffMemberId = Guid.NewGuid();
    private readonly Guid _employmentRecordId = Guid.NewGuid();
    private const string EncryptedId = "enc-id";
    private const string OriginalEmploymentType = "FullTime";

    public UpdateEmploymentRecordFieldRestrictionTests()
    {
        _currentUser.TenantId.Returns(_tenantId);
        _l[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        _l[Arg.Any<string>(), Arg.Any<object>()].Returns("Field is restricted for this resource");
        _idEncryption.TryDecrypt(EncryptedId).Returns(_employmentRecordId);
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

        _employmentRecord = new Entity
        {
            Id = _employmentRecordId,
            TenantId = _tenantId,
            StaffMemberId = "stf_1",
            EmploymentType = OriginalEmploymentType,
            StartDate = new DateTime(2022, 9, 10),
            EndDate = null,
        };
        _repository
            .GetByIdAsync(_employmentRecordId, Arg.Any<CancellationToken>())
            .Returns(_employmentRecord);

        _handler = new UpdateEmploymentRecordCommandHandler(
            _repository,
            _idEncryption,
            _unitOfWork,
            _staffReader,
            _l,
            _currentUser,
            _staffRepository,
            _scopeResolver
        );

        _behavior = new FieldRestrictionEnforcementBehavior<UpdateEmploymentRecordCommand, Result>(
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

    private Task<Result> RunThroughBehavior(UpdateEmploymentRecordCommand command) =>
        _behavior.Handle(
            command,
            () => _handler.Handle(command, CancellationToken.None),
            CancellationToken.None
        );

    private static UpdateEmploymentRecordCommand MakeCommand(string employmentType) =>
        new(EncryptedId, "stf_1", employmentType, new DateTime(2023, 3, 15), null);

    // (a) EmploymentType restricted for "employment-records", real non-default value sent ->
    // Forbidden, employment record left unchanged, nothing saved.
    [Fact]
    public async Task Handle_EmploymentTypeRestricted_RealValueSent_ReturnsForbidden_AndLeavesEntityUnchanged()
    {
        SetRestrictedFields("employment-records", "EmploymentType");

        var command = MakeCommand("PartTime");

        var result = await RunThroughBehavior(command);

        var error = result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        error.Type.Should().Be(ErrorType.Forbidden);
        error.Message.Should().NotContain("PartTime");
        error.Message.Should().NotContain("EmploymentType");
        _employmentRecord.EmploymentType.Should().Be(OriginalEmploymentType);
        _repository.DidNotReceive().Update(Arg.Any<Entity>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (b) EmploymentType NOT restricted, same value sent -> update succeeds normally.
    [Fact]
    public async Task Handle_EmploymentTypeNotRestricted_RealValueSent_UpdatesEmploymentType()
    {
        SetRestrictedFields("employment-records"); // nothing restricted for "employment-records"

        var command = MakeCommand("PartTime");

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _employmentRecord.EmploymentType.Should().Be("PartTime");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (c) EmploymentType restricted, but only under a DIFFERENT resource key
    // ("qualifications", not "employment-records") -> passes through unaffected. Proves the
    // resource-key scoping actually matters, not just "any restriction blocks everything".
    [Fact]
    public async Task Handle_EmploymentTypeRestrictedUnderDifferentResource_PassesThrough_AndUpdatesEmploymentType()
    {
        SetRestrictedFields("employment-records"); // nothing restricted for the real resource
        SetRestrictedFields("qualifications", "EmploymentType"); // restricted only under a different key

        var command = MakeCommand("PartTime");

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _employmentRecord.EmploymentType.Should().Be("PartTime");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
