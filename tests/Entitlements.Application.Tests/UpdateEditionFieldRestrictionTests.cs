using AstraFlow.Mediator;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.Localization;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Editions.UpdateEdition;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using NSubstitute;
using TestCommon.Helpers;

namespace Entitlements.Application.Tests;

/// <summary>
/// FLS write-path Tier 2: <see cref="UpdateEditionCommand"/> implements
/// <see cref="IBlanketRestrictedWrite"/> rather than the precise per-property
/// <see cref="IHasRestrictableFields"/> check -- see the command's own remarks.
/// <c>UpdateEditionCommandHandler</c> assigns <c>Name</c>/<c>DisplayNameEn</c>/
/// <c>DisplayNameAr</c>/<c>Description</c>/<c>Tagline</c> unconditionally on every call with no
/// "leave unchanged" signal at all, so any restriction configured on "editions" must refuse the
/// whole write rather than risk a false-negative bypass via omission.
///
/// These tests wire the real <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/>
/// in front of the real <see cref="UpdateEditionCommandHandler"/> -- only
/// <see cref="IRestrictedFieldsResolver"/> and the handler's own repository/unit-of-work
/// dependencies are mocked -- so a rejection here proves the handler genuinely never ran and the
/// edition entity genuinely never changed, not merely that some layer returned an error.
/// </summary>
public sealed class UpdateEditionFieldRestrictionTests
{
    private readonly IEditionRepository _editionRepo = Substitute.For<IEditionRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IEntitlementsUnitOfWork _unitOfWork =
        Substitute.For<IEntitlementsUnitOfWork>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();

    private readonly UpdateEditionCommandHandler _handler;

    private static readonly Guid EditionId = Guid.NewGuid();
    private const string EncodedEditionId = "edition-id";
    private const string OriginalDisplayNameEn = "Original English Name";

    private readonly Edition _edition;

    public UpdateEditionFieldRestrictionTests()
    {
        _localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        _localizer[Arg.Any<string>(), Arg.Any<object>()].Returns(ci => ci.ArgAt<string>(0));
        _localizer.NotFound(Arg.Any<string>()).Returns(ci => $"{ci.Arg<string>()} not found");
        _localizer
            .AlreadyExists(Arg.Any<string>())
            .Returns(ci => $"{ci.Arg<string>()} already exists");

        _idEncryption.TryDecrypt(EncodedEditionId).Returns(EditionId);

        _edition = new Edition
        {
            Id = EditionId,
            Name = "enterprise",
            DisplayNameEn = OriginalDisplayNameEn,
            IsDeleted = false,
        };
        _editionRepo.GetByIdAsync(EditionId, Arg.Any<CancellationToken>()).Returns(_edition);
        _editionRepo
            .NameExistsAsync(Arg.Any<string>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(false);

        _handler = new UpdateEditionCommandHandler(
            _editionRepo,
            _idEncryption,
            _unitOfWork,
            _localizer
        );
    }

    private static UpdateEditionCommand BuildCommand(string displayNameEn = "New English Name") =>
        new(EncodedEditionId, "enterprise", displayNameEn, null, null, null, null, null, null);

    private static IRestrictedFieldsResolver BuildResolver(
        string resource,
        params string[] restrictedFields
    )
    {
        var resolver = Substitute.For<IRestrictedFieldsResolver>();
        var set = new HashSet<string>(restrictedFields, StringComparer.OrdinalIgnoreCase);
        resolver
            .GetRestrictedFieldsAsync(resource, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(set));
        return resolver;
    }

    private FieldRestrictionEnforcementBehavior<UpdateEditionCommand, Result> BuildBehavior(
        IRestrictedFieldsResolver resolver
    ) => new(resolver, _localizer);

    [Fact]
    public void Command_ImplementsBlanketRestrictedWrite_ForEditionsResource()
    {
        var command = BuildCommand();

        command.Should().BeAssignableTo<IBlanketRestrictedWrite>();
        ((IBlanketRestrictedWrite)command).RestrictableResource.Should().Be("editions");
    }

    // (b) Nothing restricted on "editions" -> pure passthrough, unchanged behavior.
    [Fact]
    public async Task Handle_NothingRestrictedOnEditions_BehavesExactlyAsBefore()
    {
        var resolver = BuildResolver(
            "editions" /* nothing restricted */
        );
        var behavior = BuildBehavior(resolver);
        var command = BuildCommand("New English Name");

        var result = await behavior.Handle(
            command,
            () => _handler.Handle(command, CancellationToken.None),
            CancellationToken.None
        );

        result.ShouldBeSuccess();
        _edition.DisplayNameEn.Should().Be("New English Name");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (a) DisplayNameEn restricted, real value sent -> Forbidden, entity unchanged, no SaveChanges.
    [Fact]
    public async Task Handle_DisplayNameEnRestricted_ReturnsForbidden_AndEditionUnchanged()
    {
        var resolver = BuildResolver("editions", "DisplayNameEn");
        var behavior = BuildBehavior(resolver);
        var command = BuildCommand("attacker-supplied-name");

        var handlerWasCalled = false;
        RequestHandlerDelegate<Result> next = () =>
        {
            handlerWasCalled = true;
            return _handler.Handle(command, CancellationToken.None);
        };

        var result = await behavior.Handle(command, next, CancellationToken.None);

        var error = result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        error.Type.Should().Be(ErrorType.Forbidden);

        handlerWasCalled.Should().BeFalse();
        _edition.DisplayNameEn.Should().Be(OriginalDisplayNameEn);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // Blanket means ANY restriction on the resource refuses the whole write, regardless of which
    // field is actually restricted -- the field doesn't even need to be one of the five unsafe ones.
    [Fact]
    public async Task Handle_UnrelatedFieldRestrictedOnEditions_ReturnsForbidden_AndEditionUnchanged()
    {
        var resolver = BuildResolver("editions", "TierLevel");
        var behavior = BuildBehavior(resolver);
        var command = BuildCommand();

        var result = await behavior.Handle(
            command,
            () => _handler.Handle(command, CancellationToken.None),
            CancellationToken.None
        );

        var error = result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        error.Type.Should().Be(ErrorType.Forbidden);
        _edition.DisplayNameEn.Should().Be(OriginalDisplayNameEn);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (c) Restriction configured on a DIFFERENT resource key -> unaffected passthrough.
    [Fact]
    public async Task Handle_RestrictionOnDifferentResource_DoesNotAffectEditionsWrite()
    {
        // Resolver has restrictions for "features", but this command resolves "editions" --
        // which has nothing restricted -- so the write must proceed normally.
        var resolver = Substitute.For<IRestrictedFieldsResolver>();
        resolver
            .GetRestrictedFieldsAsync("features", Arg.Any<CancellationToken>())
            .Returns(
                Task.FromResult(
                    new HashSet<string>(new[] { "DisplayNameEn" }, StringComparer.OrdinalIgnoreCase)
                )
            );
        resolver
            .GetRestrictedFieldsAsync("editions", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new HashSet<string>(StringComparer.OrdinalIgnoreCase)));
        var behavior = BuildBehavior(resolver);
        var command = BuildCommand("New English Name");

        var result = await behavior.Handle(
            command,
            () => _handler.Handle(command, CancellationToken.None),
            CancellationToken.None
        );

        result.ShouldBeSuccess();
        _edition.DisplayNameEn.Should().Be("New English Name");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
