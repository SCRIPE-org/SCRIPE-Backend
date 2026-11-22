using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.Localization;
using Hrms.Application.Abstractions;
using Hrms.Application.Commands;
using Hrms.Domain.Interfaces;
using NSubstitute;
using TestCommon.Helpers;
using Xunit;

namespace Hrms.Application.Tests.Commands;

using Entity = Hrms.Domain.Entities.StaffMember;

/// <summary>
/// Proves <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/> correctly guards
/// <see cref="UpdateStaffMemberCommand"/> ("staff-members" resource, restriction candidate:
/// <c>Email</c> -- one of FirstName/LastName/Email/JobTitle), per
/// <c>SCRIPE_FieldLevelSecurity_Tier2_Rollout_Plan_2026-08-27.md</c> Wave 1.
///
/// Every test wires the real <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/>
/// in front of the real <see cref="UpdateStaffMemberCommandHandler.Handle"/> as the pipeline's
/// <c>next</c> delegate -- only <see cref="IRestrictedFieldsResolver"/> and the handler's own
/// infra dependencies are mocked, so a rejection here means the handler genuinely never ran.
///
/// Unlike <c>UpdateAdminCommandHandler</c>, this handler assigns <c>Email</c>/<c>JobTitle</c>
/// unconditionally (no <c>!= null</c> guard) -- test (d) from the Wave 1 template (proving
/// omission passes through as a no-op) does not apply here, because omitting Email does not
/// leave it unchanged; it clears it. That accepted trade-off is documented on
/// <see cref="UpdateStaffMemberCommand.RestrictableResource"/> and is exercised, not hidden, by
/// <see cref="Handle_EmailRestricted_RequestOmitsEmail_PassesThrough_ButSilentlyClearsEmail"/>.
/// </summary>
public sealed class UpdateStaffMemberFieldRestrictionTests
{
    private readonly IStaffMemberRepository _repository = Substitute.For<IStaffMemberRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IHrmsUnitOfWork _unitOfWork = Substitute.For<IHrmsUnitOfWork>();
    private readonly IAdminReader _adminReader = Substitute.For<IAdminReader>();
    private readonly IUserReader _userReader = Substitute.For<IUserReader>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver =
        Substitute.For<IRestrictedFieldsResolver>();

    private readonly UpdateStaffMemberCommandHandler _handler;
    private readonly FieldRestrictionEnforcementBehavior<
        UpdateStaffMemberCommand,
        Result
    > _behavior;
    private readonly Entity _entity;

    private readonly Guid _id = Guid.NewGuid();
    private const string EncryptedId = "enc-id";
    private const string OriginalEmail = "layla.haddad@academy.eg";

    public UpdateStaffMemberFieldRestrictionTests()
    {
        _localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        _localizer[Arg.Any<string>(), Arg.Any<object>()]
            .Returns("Field is restricted for this resource");
        _idEncryption.TryDecrypt(EncryptedId).Returns(_id);

        _entity = new Entity
        {
            Id = _id,
            IdentityUserId = null,
            FirstName = "Layla",
            LastName = "Haddad",
            Email = OriginalEmail,
            JobTitle = "Assistant Coach",
            IsActive = true,
        };
        _repository.GetByIdAsync(_id, Arg.Any<CancellationToken>()).Returns(_entity);

        _handler = new UpdateStaffMemberCommandHandler(
            _repository,
            _idEncryption,
            _unitOfWork,
            _adminReader,
            _userReader,
            _localizer
        );

        _behavior = new FieldRestrictionEnforcementBehavior<UpdateStaffMemberCommand, Result>(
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

    private Task<Result> RunThroughBehavior(UpdateStaffMemberCommand command) =>
        _behavior.Handle(
            command,
            () => _handler.Handle(command, CancellationToken.None),
            CancellationToken.None
        );

    // (b) Email NOT restricted, real value sent -> unchanged behavior, update succeeds.
    [Fact]
    public async Task Handle_EmailNotRestricted_RealValueSent_UpdatesEmail()
    {
        SetRestrictedFields("staff-members"); // nothing restricted for "staff-members"

        var command = new UpdateStaffMemberCommand(
            EncryptedId,
            null,
            "Layla",
            "Haddad",
            "new@academy.eg",
            "Head Coach",
            true
        );

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _entity.Email.Should().Be("new@academy.eg");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (a) Email restricted, real value sent -> Forbidden, entity left unchanged.
    [Fact]
    public async Task Handle_EmailRestricted_RealValueSent_ReturnsForbidden_AndLeavesEntityUnchanged()
    {
        SetRestrictedFields("staff-members", "Email");

        var command = new UpdateStaffMemberCommand(
            EncryptedId,
            null,
            "Layla",
            "Haddad",
            "attacker@academy.eg",
            "Head Coach",
            true
        );

        var result = await RunThroughBehavior(command);

        var error = result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        error.Type.Should().Be(ErrorType.Forbidden);
        error.Message.Should().NotContain("attacker@academy.eg");
        error.Message.Should().NotContain("Email");
        _entity.Email.Should().Be(OriginalEmail);
        _entity.JobTitle.Should().Be("Assistant Coach");
        _repository.DidNotReceive().Update(Arg.Any<Entity>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (c) Email restricted, but the resolver's restriction is keyed on a DIFFERENT resource
    // ("staff-competencies", not this handler's "staff-members") -> passes through unaffected,
    // proving the resource-key scoping actually matters.
    [Fact]
    public async Task Handle_EmailRestrictedForDifferentResource_PassesThrough()
    {
        SetRestrictedFields("staff-competencies", "Email");
        _restrictedFieldsResolver
            .GetRestrictedFieldsAsync("staff-members", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new HashSet<string>(StringComparer.OrdinalIgnoreCase)));

        var command = new UpdateStaffMemberCommand(
            EncryptedId,
            null,
            "Layla",
            "Haddad",
            "new@academy.eg",
            "Head Coach",
            true
        );

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _entity.Email.Should().Be("new@academy.eg");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // Accepted limitation (documented on UpdateStaffMemberCommand.RestrictableResource, not a
    // bug fixed here): the handler assigns Email unconditionally, with no `!= null` guard. A
    // caller restricted from Email cannot write a non-default value through (case (a) above),
    // but CAN still send null (the ordinary "omit this field" shape) and have it pass the
    // behavior's default-value check -- which then silently clears the field, because the
    // handler has no patch-safety logic to fall back on. This locks in that known, accepted
    // product-wide trade-off so a future change to it is a deliberate, visible diff.
    [Fact]
    public async Task Handle_EmailRestricted_RequestOmitsEmail_PassesThrough_ButSilentlyClearsEmail()
    {
        SetRestrictedFields("staff-members", "Email");

        var command = new UpdateStaffMemberCommand(
            EncryptedId,
            null,
            "Layla",
            "Haddad",
            null,
            "Head Coach",
            true
        ); // Email omitted

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _entity.Email.Should().BeNull();
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
