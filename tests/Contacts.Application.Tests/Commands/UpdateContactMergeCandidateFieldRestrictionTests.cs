using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.Localization;
using NSubstitute;
using Contacts.Application.Abstractions;
using Contacts.Application.Commands;
using Contacts.Domain.Entities;
using Contacts.Domain.Enums;
using Contacts.Domain.Interfaces;
using TestCommon.Helpers;

namespace Contacts.Application.Tests.Commands;

using Entity = Contacts.Domain.Entities.ContactMergeCandidate;

/// <summary>
/// Proves <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/> correctly guards
/// <see cref="UpdateMergeCandidateCommand"/>'s <c>Reason</c> field (free-text notes) -- SCRIPE FLS
/// write-path Tier 2 rollout, Contacts module (see
/// <c>SCRIPE_FieldLevelSecurity_Tier2_Rollout_Plan_2026-08-27.md</c>).
///
/// Every test here wires the real behavior in front of the real
/// <see cref="UpdateMergeCandidateCommandHandler.Handle"/> as the pipeline's <c>next</c>
/// delegate. Only <see cref="IRestrictedFieldsResolver"/> is mocked beyond the handler's own
/// infra dependencies -- so a rejection here means the handler genuinely never ran and the
/// entity's <c>Reason</c> genuinely never changed, not merely that some layer returned an error.
///
/// Test (d) from the rollout plan's template (omitting a restricted nullable field passes
/// through unaffected) does not apply here: unlike <c>UpdateUserCommandHandler</c>,
/// <see cref="UpdateMergeCandidateCommandHandler"/> assigns <c>Reason</c> unconditionally with
/// no <c>!= null</c> guard, so sending <c>null</c> is not "leave unchanged" -- it is a real
/// (unblocked) erasure. That is the accepted limitation documented on
/// <see cref="UpdateMergeCandidateCommand.RestrictableResource"/>, not a case this suite asserts
/// a passthrough for.
/// </summary>
public sealed class UpdateMergeCandidateFieldRestrictionTests
{
    private readonly IMergeCandidateRepository _repository =
        Substitute.For<IMergeCandidateRepository>();
    private readonly IContactRepository _contactRepository = Substitute.For<IContactRepository>();
    private readonly IContactsUnitOfWork _unitOfWork = Substitute.For<IContactsUnitOfWork>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver =
        Substitute.For<IRestrictedFieldsResolver>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();

    private readonly UpdateMergeCandidateCommandHandler _handler;
    private readonly FieldRestrictionEnforcementBehavior<
        UpdateMergeCandidateCommand,
        Result
    > _behavior;
    private readonly Entity _entity;

    private readonly Guid _entityId = Guid.NewGuid();
    private readonly Guid _primaryContactId = Guid.NewGuid();
    private readonly Guid _duplicateContactId = Guid.NewGuid();
    private readonly Guid _tenantId = Guid.NewGuid();
    private const string OriginalReason = "Matching surname";

    public UpdateMergeCandidateFieldRestrictionTests()
    {
        _currentUser.TenantId.Returns(_tenantId);
        _l[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        _l[Arg.Any<string>(), Arg.Any<object>()].Returns("Field is restricted for this resource");
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        _entity = new Entity
        {
            Id = _entityId,
            TenantId = _tenantId,
            PrimaryContactId = _primaryContactId,
            DuplicateContactId = _duplicateContactId,
            Status = MergeCandidateStatus.Pending,
            MatchScore = 70.0m,
            Reason = OriginalReason,
        };
        _repository.GetByIdAsync(_entityId, Arg.Any<CancellationToken>()).Returns(_entity);
        _contactRepository
            .GetByIdAsync(_primaryContactId, Arg.Any<CancellationToken>())
            .Returns(new Contact { Id = _primaryContactId, TenantId = _tenantId });
        _contactRepository
            .GetByIdAsync(_duplicateContactId, Arg.Any<CancellationToken>())
            .Returns(new Contact { Id = _duplicateContactId, TenantId = _tenantId });

        _handler = new UpdateMergeCandidateCommandHandler(
            _repository,
            _contactRepository,
            _unitOfWork,
            _l,
            _currentUser
        );

        _behavior = new FieldRestrictionEnforcementBehavior<UpdateMergeCandidateCommand, Result>(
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

    private UpdateMergeCandidateCommand BuildCommand(string? reason) =>
        new(
            _entityId,
            _primaryContactId,
            _duplicateContactId,
            MergeCandidateStatus.Confirmed,
            95.5m,
            reason
        );

    private Task<Result> RunThroughBehavior(UpdateMergeCandidateCommand command) =>
        _behavior.Handle(
            command,
            () => _handler.Handle(command, CancellationToken.None),
            CancellationToken.None
        );

    // (a) Reason NOT restricted, real non-default value sent -> unchanged behavior, update
    // succeeds.
    [Fact]
    public async Task Handle_ReasonNotRestricted_RealValueSent_UpdatesEntity()
    {
        SetRestrictedFields("merge-candidates"); // nothing restricted for "merge-candidates"

        var command = BuildCommand("Confirmed by data steward");

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _entity.Reason.Should().Be("Confirmed by data steward");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (b) Reason restricted, real non-default value sent -> Forbidden, entity left unchanged,
    // no save.
    [Fact]
    public async Task Handle_ReasonRestricted_RealValueSent_ReturnsForbidden_AndLeavesEntityUnchanged()
    {
        SetRestrictedFields("merge-candidates", "Reason");

        var command = BuildCommand("Confirmed by data steward");

        var result = await RunThroughBehavior(command);

        var error = result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        error.Type.Should().Be(ErrorType.Forbidden);
        error.Message.Should().NotContain("Confirmed by data steward");
        error.Message.Should().NotContain("Reason");
        _entity.Reason.Should().Be(OriginalReason);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (c) Reason restricted, but keyed to a DIFFERENT resource than "merge-candidates" -> passes
    // through unaffected. Proves the resource-key scoping actually matters, not just "any
    // restriction blocks everything".
    [Fact]
    public async Task Handle_ReasonRestrictedForDifferentResource_PassesThroughUnaffected()
    {
        SetRestrictedFields("someotherresource", "Reason");
        SetRestrictedFields("merge-candidates"); // nothing restricted for THIS resource

        var command = BuildCommand("Confirmed by data steward");

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _entity.Reason.Should().Be("Confirmed by data steward");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
