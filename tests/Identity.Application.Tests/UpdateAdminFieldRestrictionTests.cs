using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Commands.User;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using NSubstitute;
using TestCommon.Helpers;
using Xunit;

namespace Identity.Application.Tests;

/// <summary>
/// Proves <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/> correctly guards
/// <see cref="UpdateAdminCommand"/> -- the ORIGINAL example
/// <c>SCRIPE_FieldLevelSecurity_Write_Path_Finding.md</c> §4a worked through, and the one
/// existing handler that already used patch semantics (<c>!= null</c> per field) before this
/// mechanism existed.
///
/// Unlike <c>FieldRestrictionEnforcementBehaviorTests</c> (which mocks <c>next</c> and never
/// touches a real handler), every test here wires the real behavior in front of the real
/// <see cref="UpdateAdminCommandHandler.Handle"/> as the pipeline's <c>next</c> delegate. Only
/// <see cref="IRestrictedFieldsResolver"/> and the handler's own infra dependencies are mocked --
/// so a rejection here means the handler genuinely never ran and <c>admin.Email</c> genuinely
/// never changed, not merely that some layer returned an error.
///
/// Case (d) is the specific gap the finding named: an empty string is not <c>null</c>, so
/// <c>UpdateAdminCommandHandler</c>'s own <c>!= null</c> guard alone would let a restricted
/// Email be erased by <c>""</c>. This behavior must reject <c>""</c> exactly like any other
/// non-default value.
/// </summary>
public sealed class UpdateAdminFieldRestrictionTests
{
    private readonly IUserRepository _adminRepository = Substitute.For<IUserRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IIdentityUnitOfWork _unitOfWork = Substitute.For<IIdentityUnitOfWork>();
    private readonly IDataScopeService _dataScopeService = Substitute.For<IDataScopeService>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver =
        Substitute.For<IRestrictedFieldsResolver>();

    private readonly UpdateUserCommandHandler _handler;
    private readonly FieldRestrictionEnforcementBehavior<UpdateUserCommand, Result> _behavior;
    private readonly global::Identity.Domain.Entities.User _admin;

    private readonly Guid _adminId = Guid.NewGuid();
    private const string EncryptedId = "encrypted-admin-id";
    private const string OriginalEmail = "original@example.test";

    public UpdateAdminFieldRestrictionTests()
    {
        _localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        _localizer[Arg.Any<string>(), Arg.Any<object>()]
            .Returns("Field is restricted for this resource");
        _idEncryption.TryDecrypt(EncryptedId).Returns(_adminId);

        _admin = new global::Identity.Domain.Entities.User
        {
            Id = _adminId,
            Username = "someadmin",
            Email = OriginalEmail,
        };
        _adminRepository.GetWithRolesAsync(_adminId, Arg.Any<CancellationToken>()).Returns(_admin);
        _dataScopeService
            .GetAccessibleTenantIdsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Guid>?>(null));

        _handler = new UpdateUserCommandHandler(
            _adminRepository,
            _idEncryption,
            _unitOfWork,
            _dataScopeService,
            _localizer
        );

        _behavior = new FieldRestrictionEnforcementBehavior<UpdateUserCommand, Result>(
            _restrictedFieldsResolver,
            _localizer
        );
    }

    private void SetRestrictedFields(params string[] fields)
    {
        var set = new HashSet<string>(fields, StringComparer.OrdinalIgnoreCase);
        _restrictedFieldsResolver
            .GetRestrictedFieldsAsync("admins", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(set));
    }

    private Task<Result> RunThroughBehavior(UpdateUserCommand command) =>
        _behavior.Handle(
            command,
            () => _handler.Handle(command, CancellationToken.None),
            CancellationToken.None
        );

    // (a) Email NOT restricted, real value sent -> unchanged behavior, update succeeds.
    [Fact]
    public async Task Handle_EmailNotRestricted_RealValueSent_UpdatesEmail()
    {
        SetRestrictedFields(); // nothing restricted for "admins"

        var command = new UpdateUserCommand(
            EncryptedId,
            null,
            null,
            null,
            "new@example.test",
            null,
            null
        );

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _admin.Email.Should().Be("new@example.test");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (b) Email restricted, real value sent -> Forbidden, admin.Email left unchanged.
    [Fact]
    public async Task Handle_EmailRestricted_RealValueSent_ReturnsForbidden_AndLeavesEmailUnchanged()
    {
        SetRestrictedFields("Email");

        var command = new UpdateUserCommand(
            EncryptedId,
            null,
            null,
            null,
            "attacker@example.test",
            null,
            null
        );

        var result = await RunThroughBehavior(command);

        var error = result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        error.Type.Should().Be(ErrorType.Forbidden);
        error.Message.Should().NotContain("attacker@example.test");
        error.Message.Should().NotContain("Email");
        _admin.Email.Should().Be(OriginalEmail);
        _adminRepository.DidNotReceive().Update(Arg.Any<global::Identity.Domain.Entities.User>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (c) Email restricted, request OMITS Email (sends null, the normal patch "not touching
    // this field" case) -> passthrough, no rejection, admin.Email left unchanged because the
    // handler's own `!= null` guard never assigns it -- proves the mechanism does not
    // false-positive on ordinary patch-omission.
    [Fact]
    public async Task Handle_EmailRestricted_RequestOmitsEmail_PassesThrough_AndLeavesEmailUnchanged()
    {
        SetRestrictedFields("Email");

        var command = new UpdateUserCommand(
            EncryptedId,
            "NewFirstName",
            null,
            null,
            null, // Email omitted
            null,
            null
        );

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _admin.Email.Should().Be(OriginalEmail);
        _admin.FirstName.Should().Be("NewFirstName");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (d) Email restricted, request sends "" -> Forbidden. THE finding's §4a gap:
    // "" != null, so the handler's own guard alone would persist it as an erasure. This
    // behavior must catch it before the handler ever runs.
    [Fact]
    public async Task Handle_EmailRestricted_RequestSendsEmptyString_ReturnsForbidden_AndLeavesEmailUnchanged()
    {
        SetRestrictedFields("Email");

        var command = new UpdateUserCommand(EncryptedId, null, null, null, "", null, null);

        var result = await RunThroughBehavior(command);

        var error = result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        error.Type.Should().Be(ErrorType.Forbidden);
        _admin.Email.Should().Be(OriginalEmail);
        _adminRepository.DidNotReceive().Update(Arg.Any<global::Identity.Domain.Entities.User>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
