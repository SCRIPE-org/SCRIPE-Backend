using System.Linq.Expressions;
using AstraFlow.Mediator;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.Localization;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Editions.SetEditionFeature;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using NSubstitute;
using TestCommon.Helpers;

namespace Entitlements.Application.Tests;

/// <summary>
/// FLS write-path Tier 2: <see cref="SetEditionFeatureCommand"/> implements
/// <see cref="IBlanketRestrictedWrite"/> for the shared "editions" resource. This was a DECIDE
/// case: <see cref="IEditionRepository.UpsertFeatureValueAsync"/> treats its optional parameters
/// inconsistently -- <c>IsHighlight</c>/<c>HighlightOrder</c> genuinely skip-on-null
/// (<c>?? ef.IsHighlight</c> / <c>?? ef.HighlightOrder</c>), but <c>DisplayLabelEn</c>/
/// <c>DisplayLabelAr</c> are written via <c>SetProperty(..., displayLabelEn)</c> unconditionally
/// with no skip path at all. Mixing a precise-safe candidate with a precise-unsafe one on the
/// same marker is not possible (a command wires ONE marker), so Blanket is the safe choice --
/// see the command's own remarks for the full reasoning.
///
/// Wires the real <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/> in front
/// of the real <see cref="SetEditionFeatureCommandHandler"/> -- only
/// <see cref="IRestrictedFieldsResolver"/> and the handler's own repository/infra dependencies
/// are mocked.
/// </summary>
public sealed class SetEditionFeatureFieldRestrictionTests
{
    private readonly IEditionRepository _editionRepo = Substitute.For<IEditionRepository>();
    private readonly IFeatureRepository _featureRepo = Substitute.For<IFeatureRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IEntitlementsUnitOfWork _unitOfWork =
        Substitute.For<IEntitlementsUnitOfWork>();
    private readonly IFeatureCache _featureCache = Substitute.For<IFeatureCache>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();

    private readonly SetEditionFeatureCommandHandler _handler;

    private static readonly Guid EditionId = Guid.NewGuid();
    private static readonly Guid FeatureId = Guid.NewGuid();
    private const string EncodedEditionId = "edition-id";
    private const string EncodedFeatureId = "feature-id";

    public SetEditionFeatureFieldRestrictionTests()
    {
        _localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        _localizer[Arg.Any<string>(), Arg.Any<object>()].Returns(ci => ci.ArgAt<string>(0));
        _localizer.NotFound(Arg.Any<string>()).Returns(ci => $"{ci.Arg<string>()} not found");

        _idEncryption.TryDecrypt(EncodedEditionId).Returns(EditionId);
        _idEncryption.TryDecrypt(EncodedFeatureId).Returns(FeatureId);

        _editionRepo
            .ExistsAsync(Arg.Any<Expression<Func<Edition, bool>>>(), Arg.Any<CancellationToken>())
            .Returns(true);
        _featureRepo
            .ExistsAsync(Arg.Any<Expression<Func<Feature, bool>>>(), Arg.Any<CancellationToken>())
            .Returns(true);

        _handler = new SetEditionFeatureCommandHandler(
            _editionRepo,
            _featureRepo,
            _idEncryption,
            _unitOfWork,
            _featureCache,
            _localizer
        );
    }

    private static SetEditionFeatureCommand BuildCommand(string value = "25") =>
        new(EncodedEditionId, EncodedFeatureId, value);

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

    private FieldRestrictionEnforcementBehavior<SetEditionFeatureCommand, Result> BuildBehavior(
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
        var command = BuildCommand("25");

        var result = await behavior.Handle(
            command,
            () => _handler.Handle(command, CancellationToken.None),
            CancellationToken.None
        );

        result.ShouldBeSuccess();
        await _editionRepo
            .Received(1)
            .UpsertFeatureValueAsync(
                EditionId,
                FeatureId,
                "25",
                null,
                null,
                null,
                null,
                Arg.Any<CancellationToken>()
            );
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (a) Any field restricted on "editions" -> Forbidden, upsert never runs, no SaveChanges.
    [Fact]
    public async Task Handle_AnyFieldRestrictedOnEditions_ReturnsForbidden_AndUpsertNeverRuns()
    {
        var resolver = BuildResolver("editions", "SomeUnrelatedRestrictedField");
        var behavior = BuildBehavior(resolver);
        var command = BuildCommand("attacker-supplied-value");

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
        await _editionRepo
            .DidNotReceive()
            .UpsertFeatureValueAsync(
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<string>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<bool?>(),
                Arg.Any<int?>(),
                Arg.Any<CancellationToken>()
            );
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (c) Restriction configured on a DIFFERENT resource key -> unaffected passthrough.
    [Fact]
    public async Task Handle_RestrictionOnDifferentResource_DoesNotAffectEditionsWrite()
    {
        var resolver = Substitute.For<IRestrictedFieldsResolver>();
        resolver
            .GetRestrictedFieldsAsync("features", Arg.Any<CancellationToken>())
            .Returns(
                Task.FromResult(
                    new HashSet<string>(new[] { "Value" }, StringComparer.OrdinalIgnoreCase)
                )
            );
        resolver
            .GetRestrictedFieldsAsync("editions", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new HashSet<string>(StringComparer.OrdinalIgnoreCase)));
        var behavior = BuildBehavior(resolver);
        var command = BuildCommand("25");

        var result = await behavior.Handle(
            command,
            () => _handler.Handle(command, CancellationToken.None),
            CancellationToken.None
        );

        result.ShouldBeSuccess();
        await _editionRepo
            .Received(1)
            .UpsertFeatureValueAsync(
                EditionId,
                FeatureId,
                "25",
                null,
                null,
                null,
                null,
                Arg.Any<CancellationToken>()
            );
    }
}
