using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.Localization;
using NSubstitute;
using OrganizationCore.Application.Abstractions;
using OrganizationCore.Application.Commands;
using OrganizationCore.Domain.Interfaces;
using TestCommon.Helpers;
using Xunit;

namespace OrganizationCore.Application.Tests.Commands;

using Entity = OrganizationCore.Domain.Entities.Branch;

/// <summary>
/// Proves <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/> correctly guards
/// <see cref="UpdateBranchCommand"/> ("branches" resource, restriction candidate: <c>Name</c> --
/// a pure mandatory field with no nullable/omission-clears component; <c>TimeZone</c> is
/// locale/config, not a restrictable business field, and is intentionally out of scope), per
/// <c>SCRIPE_FieldLevelSecurity_Tier2_Rollout_Plan_2026-08-27.md</c> Wave 3.
///
/// Every test wires the real <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/>
/// in front of the real <see cref="UpdateBranchCommandHandler.Handle"/> as the pipeline's
/// <c>next</c> delegate -- only <see cref="IRestrictedFieldsResolver"/> and the handler's own
/// infra dependencies are mocked, so a rejection here means the handler genuinely never ran and
/// <c>Branch.Name</c> genuinely never changed, not merely that some layer returned an error.
/// </summary>
public sealed class UpdateBranchFieldRestrictionTests
{
    private readonly IBranchRepository _repository = Substitute.For<IBranchRepository>();
    private readonly IBusinessUnitRepository _businessUnitRepository =
        Substitute.For<IBusinessUnitRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IOrganizationCoreUnitOfWork _unitOfWork =
        Substitute.For<IOrganizationCoreUnitOfWork>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IOperationalScopeAccessResolver _scopeResolver =
        Substitute.For<IOperationalScopeAccessResolver>();
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver =
        Substitute.For<IRestrictedFieldsResolver>();

    private readonly UpdateBranchCommandHandler _handler;
    private readonly FieldRestrictionEnforcementBehavior<UpdateBranchCommand, Result> _behavior;
    private readonly Entity _entity;

    private readonly Guid _branchId = Guid.NewGuid();
    private readonly Guid _ownTenantId = Guid.NewGuid();
    private readonly Guid _businessUnitId = Guid.NewGuid();
    private const string EncryptedId = "enc-branch-id";
    private const string EncryptedBusinessUnitId = "enc-businessunit-id";
    private const string OriginalName = "Original Branch";

    public UpdateBranchFieldRestrictionTests()
    {
        _localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        _localizer[Arg.Any<string>(), Arg.Any<object>()]
            .Returns("Field is restricted for this resource");

        _currentUser.TenantId.Returns(_ownTenantId);
        _idEncryption.TryDecrypt(EncryptedId).Returns(_branchId);
        _idEncryption.TryDecrypt(EncryptedBusinessUnitId).Returns(_businessUnitId);

        _entity = new Entity
        {
            Id = _branchId,
            Name = OriginalName,
            BusinessUnitId = Guid.NewGuid(),
            TenantId = _ownTenantId,
        };
        _repository.GetByIdAsync(_branchId, Arg.Any<CancellationToken>()).Returns(_entity);
        _scopeResolver
            .CanAccessBranchAsync(
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        _scopeResolver
            .HasTenantWideScopeAsync(
                Arg.Any<Guid>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        _businessUnitRepository
            .GetByIdAsync(_businessUnitId, Arg.Any<CancellationToken>())
            .Returns(
                new OrganizationCore.Domain.Entities.BusinessUnit
                {
                    Id = _businessUnitId,
                    TenantId = _ownTenantId,
                }
            );

        _handler = new UpdateBranchCommandHandler(
            _repository,
            _businessUnitRepository,
            _idEncryption,
            _unitOfWork,
            _localizer,
            _currentUser,
            _scopeResolver
        );

        _behavior = new FieldRestrictionEnforcementBehavior<UpdateBranchCommand, Result>(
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

    private Task<Result> RunThroughBehavior(UpdateBranchCommand command) =>
        _behavior.Handle(
            command,
            () => _handler.Handle(command, CancellationToken.None),
            CancellationToken.None
        );

    // (b) Name NOT restricted, real value sent -> unchanged behavior, update succeeds.
    [Fact]
    public async Task Handle_NameNotRestricted_RealValueSent_UpdatesName()
    {
        SetRestrictedFields("branches"); // nothing restricted for "branches"

        var command = new UpdateBranchCommand(
            EncryptedId,
            "New Branch Name",
            EncryptedBusinessUnitId,
            null
        );

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _entity.Name.Should().Be("New Branch Name");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (a) Name restricted, real value sent -> Forbidden, entity left unchanged.
    [Fact]
    public async Task Handle_NameRestricted_RealValueSent_ReturnsForbidden_AndLeavesNameUnchanged()
    {
        SetRestrictedFields("branches", "Name");

        var command = new UpdateBranchCommand(
            EncryptedId,
            "Attacker Branch Name",
            EncryptedBusinessUnitId,
            null
        );

        var result = await RunThroughBehavior(command);

        var error = result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        error.Type.Should().Be(ErrorType.Forbidden);
        error.Message.Should().NotContain("Attacker Branch Name");
        error.Message.Should().NotContain("Name");
        _entity.Name.Should().Be(OriginalName);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (c) Name restricted, but the resolver's restriction is keyed on a DIFFERENT resource
    // ("sites", not this handler's "branches") -> passes through unaffected, proving the
    // resource-key scoping actually matters.
    [Fact]
    public async Task Handle_NameRestrictedForDifferentResource_PassesThrough()
    {
        SetRestrictedFields("sites", "Name");
        _restrictedFieldsResolver
            .GetRestrictedFieldsAsync("branches", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new HashSet<string>(StringComparer.OrdinalIgnoreCase)));

        var command = new UpdateBranchCommand(
            EncryptedId,
            "New Branch Name",
            EncryptedBusinessUnitId,
            null
        );

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _entity.Name.Should().Be("New Branch Name");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
