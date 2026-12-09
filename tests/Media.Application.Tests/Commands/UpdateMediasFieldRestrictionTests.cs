using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.Localization;
using Media.Application.Abstractions;
using Media.Application.Commands;
using Media.Domain.Interfaces;
using NSubstitute;
using TestCommon.Helpers;
using Xunit;

namespace Media.Application.Tests.Commands;

using Entity = Media.Domain.Entities.Medias;

/// <summary>
/// Proves <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/> correctly guards
/// <see cref="UpdateMediasCommand"/> ("medias" resource) per
/// <c>SCRIPE_FieldLevelSecurity_Tier2_Rollout_Plan_2026-08-27.md</c> Wave 3.
///
/// Every test wires the real <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/>
/// in front of the real <see cref="UpdateMediasCommandHandler.Handle"/> as the pipeline's
/// <c>next</c> delegate -- only <see cref="IRestrictedFieldsResolver"/> and the handler's own
/// infra dependencies are mocked, so a rejection here means the handler genuinely never ran and
/// the entity's <c>Description</c> genuinely never changed.
///
/// No omission-passthrough case: <see cref="UpdateMediasCommandHandler"/> unconditionally
/// assigns <c>Description</c> (no <c>!= null</c> guard), so it is not patch-safe -- documented
/// as the accepted limitation on <see cref="UpdateMediasCommand.RestrictableResource"/>.
/// </summary>
public sealed class UpdateMediasFieldRestrictionTests
{
    private readonly IMediasRepository _repository = Substitute.For<IMediasRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IMediaUnitOfWork _unitOfWork = Substitute.For<IMediaUnitOfWork>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver =
        Substitute.For<IRestrictedFieldsResolver>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();

    private readonly UpdateMediasCommandHandler _handler;
    private readonly FieldRestrictionEnforcementBehavior<UpdateMediasCommand, Result> _behavior;
    private readonly Entity _entity;

    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _id = Guid.NewGuid();
    private const string EncryptedId = "encrypted-media-id";
    private const string OriginalDescription = "Original description";

    public UpdateMediasFieldRestrictionTests()
    {
        _currentUser.TenantId.Returns(_tenantId);
        _currentUser.EffectiveTenantId.Returns(_tenantId);
        _currentUser.CanAccessTenant(_tenantId).Returns(true);
        _localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        _localizer[Arg.Any<string>(), Arg.Any<object>()]
            .Returns("Field is restricted for this resource");
        _idEncryption.TryDecrypt(EncryptedId).Returns(_id);

        _entity = new Entity
        {
            Id = _id,
            TenantId = _tenantId,
            Name = "Old Name",
            Description = OriginalDescription,
        };
        _repository.GetByIdAsync(_id, Arg.Any<CancellationToken>()).Returns(_entity);
        _repository
            .NameExistsAsync(Arg.Any<string>(), _id, Arg.Any<CancellationToken>())
            .Returns(false);

        _handler = new UpdateMediasCommandHandler(
            _repository,
            _idEncryption,
            _unitOfWork,
            _localizer,
            _currentUser
        );

        _behavior = new FieldRestrictionEnforcementBehavior<UpdateMediasCommand, Result>(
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

    private Task<Result> RunThroughBehavior(UpdateMediasCommand command) =>
        _behavior.Handle(
            command,
            () => _handler.Handle(command, CancellationToken.None),
            CancellationToken.None
        );

    // (b) Description NOT restricted, real value sent -> unchanged behavior, update succeeds.
    [Fact]
    public async Task Handle_DescriptionNotRestricted_RealValueSent_UpdatesDescription()
    {
        SetRestrictedFields("medias"); // nothing restricted

        var command = new UpdateMediasCommand(EncryptedId, "New Name", "New description", true);

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _entity.Description.Should().Be("New description");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (a) Description restricted, real (non-default) value sent -> Forbidden, entity unchanged.
    [Fact]
    public async Task Handle_DescriptionRestricted_RealValueSent_ReturnsForbidden_AndLeavesEntityUnchanged()
    {
        SetRestrictedFields("medias", "Description");

        var command = new UpdateMediasCommand(
            EncryptedId,
            "New Name",
            "Attacker description",
            true
        );

        var result = await RunThroughBehavior(command);

        var error = result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        error.Type.Should().Be(ErrorType.Forbidden);
        error.Message.Should().NotContain("Description");
        error.Message.Should().NotContain("Attacker description");
        _entity.Description.Should().Be(OriginalDescription);
        _entity.Name.Should().Be("Old Name");
        _repository.DidNotReceive().Update(Arg.Any<Entity>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (c) Description restricted, but the resolver's restriction is keyed on a DIFFERENT
    // resource ("facilities", not this handler's "medias") -> passes through unaffected,
    // proving the resource-key scoping actually matters.
    [Fact]
    public async Task Handle_DescriptionRestrictedForDifferentResource_PassesThrough()
    {
        SetRestrictedFields("facilities", "Description");
        _restrictedFieldsResolver
            .GetRestrictedFieldsAsync("medias", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new HashSet<string>(StringComparer.OrdinalIgnoreCase)));

        var command = new UpdateMediasCommand(EncryptedId, "New Name", "New description", true);

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _entity.Description.Should().Be("New description");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
