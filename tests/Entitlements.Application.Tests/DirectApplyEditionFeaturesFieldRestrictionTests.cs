using AstraFlow.Mediator;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.Events;
using Core.Application.Localization;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Features.DirectApplyEditionFeatures;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using NSubstitute;
using TestCommon.Helpers;

namespace Entitlements.Application.Tests;

/// <summary>
/// FLS write-path Tier 2: <see cref="DirectApplyEditionFeaturesCommand"/> implements
/// <see cref="IBlanketRestrictedWrite"/> for the shared "editions" resource -- structurally
/// forced, since <c>FeatureValues</c>/<c>DisplayLabelOverrides</c> are dictionaries with no named
/// property per field, so the precise per-property check has nothing to inspect.
///
/// Wires the real <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/> in front
/// of the real <see cref="DirectApplyEditionFeaturesCommandHandler"/> -- only
/// <see cref="IRestrictedFieldsResolver"/> and the handler's own repository/infra dependencies are
/// mocked -- so a rejection proves the handler (and therefore the feature-value mutation) never
/// ran, not merely that some layer returned an error.
/// </summary>
public sealed class DirectApplyEditionFeaturesFieldRestrictionTests
{
    private readonly IEditionRepository _editionRepo = Substitute.For<IEditionRepository>();
    private readonly IFeatureRepository _featureRepo = Substitute.For<IFeatureRepository>();
    private readonly ISubscriptionRepository _subscriptionRepo =
        Substitute.For<ISubscriptionRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IEntitlementsUnitOfWork _unitOfWork =
        Substitute.For<IEntitlementsUnitOfWork>();
    private readonly IFeatureCache _featureCache = Substitute.For<IFeatureCache>();
    private readonly IPublisher _publisher = Substitute.For<IPublisher>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly ITenantHierarchyService _hierarchyService =
        Substitute.For<ITenantHierarchyService>();
    private readonly ILogger<DirectApplyEditionFeaturesCommandHandler> _logger = Substitute.For<
        ILogger<DirectApplyEditionFeaturesCommandHandler>
    >();

    private readonly DirectApplyEditionFeaturesCommandHandler _handler;

    private static readonly Guid EditionId = Guid.NewGuid();
    private const string EncodedEditionId = "edition-id";
    private const string OriginalValue = "10";

    private readonly EditionFeature _editionFeature;

    public DirectApplyEditionFeaturesFieldRestrictionTests()
    {
        _localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        _localizer[Arg.Any<string>(), Arg.Any<object>()].Returns(ci => ci.ArgAt<string>(0));
        _localizer.NotFound(Arg.Any<string>()).Returns(ci => $"{ci.Arg<string>()} not found");

        _idEncryption.TryDecrypt(EncodedEditionId).Returns(EditionId);

        var feature = new Feature
        {
            Id = Guid.NewGuid(),
            Name = "MaxSeats",
            Module = "Entitlements",
            DefaultValue = "1",
        };
        _editionFeature = new EditionFeature
        {
            Id = Guid.NewGuid(),
            EditionId = EditionId,
            FeatureId = feature.Id,
            Feature = feature,
            Value = OriginalValue,
            IsDeleted = false,
        };
        var edition = new Edition
        {
            Id = EditionId,
            Name = "enterprise",
            IsDeleted = false,
            Features = new List<EditionFeature> { _editionFeature },
        };

        _editionRepo
            .GetWithFeaturesAndVersionsTrackedAsync(EditionId, Arg.Any<CancellationToken>())
            .Returns(edition);
        _subscriptionRepo
            .GetActiveSubscriptionsByEditionAsync(EditionId, Arg.Any<CancellationToken>())
            .Returns(new List<TenantSubscription>());

        _handler = new DirectApplyEditionFeaturesCommandHandler(
            _editionRepo,
            _featureRepo,
            _subscriptionRepo,
            _idEncryption,
            _unitOfWork,
            _featureCache,
            _publisher,
            _localizer,
            _currentUser,
            _hierarchyService,
            _logger
        );
    }

    private static DirectApplyEditionFeaturesCommand BuildCommand(string newValue = "25") =>
        new(EncodedEditionId, new Dictionary<string, string> { ["MaxSeats"] = newValue });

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

    private FieldRestrictionEnforcementBehavior<
        DirectApplyEditionFeaturesCommand,
        Result
    > BuildBehavior(IRestrictedFieldsResolver resolver) => new(resolver, _localizer);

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
        _editionFeature.Value.Should().Be("25");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (a) Any field restricted on "editions" -> Forbidden, feature value unchanged, no SaveChanges.
    [Fact]
    public async Task Handle_AnyFieldRestrictedOnEditions_ReturnsForbidden_AndFeatureValueUnchanged()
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
        _editionFeature.Value.Should().Be(OriginalValue);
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
                    new HashSet<string>(new[] { "MaxSeats" }, StringComparer.OrdinalIgnoreCase)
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
        _editionFeature.Value.Should().Be("25");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
