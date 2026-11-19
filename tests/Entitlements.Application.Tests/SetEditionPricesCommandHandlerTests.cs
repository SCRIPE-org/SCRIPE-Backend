using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Enums;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Editions.SetEditionPrices;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using NSubstitute;

namespace Entitlements.Application.Tests;

/// <summary>
/// FLS write-path P0 fix, Tier 2: <see cref="SetEditionPricesCommand"/> is a full-replace surface
/// (deletes every existing <c>EditionPrice</c> row for the edition and reinserts the request's
/// set), so it implements <see cref="IBlanketRestrictedWrite"/> rather than the precise
/// per-property <see cref="IHasRestrictableFields"/> check -- see the command's own remarks.
///
/// These tests wire the real <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/>
/// in front of the real <see cref="SetEditionPricesCommandHandler"/> (only
/// <see cref="IRestrictedFieldsResolver"/>, <see cref="ILocalizer"/>, and the handler's own
/// repository/unit-of-work dependencies are mocked) because the handler itself performs no
/// restriction check -- the behavior is what intercepts the call before the handler, and only the
/// two wired together demonstrate the command's opt-in actually protects this handler.
///
/// Two cases, per the FLS write-path implementation plan §6 "done" bar:
/// 1. Regression safety -- nothing restricted on "editions" -- behaves exactly as before.
/// 2. Refusal -- anything restricted on "editions" -- Forbidden, and the delete-then-reinsert
///    NEVER runs (asserted directly against the repository, not just the returned error), since
///    a partially-executed full-replace is the whole risk this handler carries.
/// </summary>
public sealed class SetEditionPricesCommandHandlerTests
{
    private readonly IEditionPriceRepository _priceRepo;
    private readonly IEditionRepository _editionRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly ILocalizer _localizer;
    private readonly ILogger<SetEditionPricesCommandHandler> _logger;
    private readonly SetEditionPricesCommandHandler _handler;

    private static readonly Guid EditionId = Guid.NewGuid();
    private const string EncodedEditionId = "edition-id";

    public SetEditionPricesCommandHandlerTests()
    {
        _priceRepo = Substitute.For<IEditionPriceRepository>();
        _editionRepo = Substitute.For<IEditionRepository>();
        _idEncryption = Substitute.For<IIdEncryptionService>();
        _unitOfWork = Substitute.For<IEntitlementsUnitOfWork>();
        _localizer = Substitute.For<ILocalizer>();
        _logger = Substitute.For<ILogger<SetEditionPricesCommandHandler>>();

        _localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        _localizer[Arg.Any<string>(), Arg.Any<object>()].Returns(ci => ci.ArgAt<string>(0));
        _localizer.NotFound(Arg.Any<string>()).Returns(ci => $"{ci.Arg<string>()} not found");

        _idEncryption.TryDecrypt(EncodedEditionId).Returns(EditionId);
        _editionRepo
            .GetByIdAsync(EditionId, Arg.Any<CancellationToken>())
            .Returns(
                new Edition
                {
                    Id = EditionId,
                    Name = "Enterprise",
                    IsDeleted = false,
                }
            );

        _handler = new SetEditionPricesCommandHandler(
            _priceRepo,
            _editionRepo,
            _idEncryption,
            _unitOfWork,
            _localizer,
            _logger
        );
    }

    private static SetEditionPricesCommand BuildCommand() =>
        new(EncodedEditionId, [new EditionPriceEntry(Currency.USD, BillingCycle.Monthly, 100m)]);

    private static IRestrictedFieldsResolver BuildResolver(params string[] restrictedFields)
    {
        var resolver = Substitute.For<IRestrictedFieldsResolver>();
        var set = new HashSet<string>(restrictedFields, StringComparer.OrdinalIgnoreCase);
        resolver
            .GetRestrictedFieldsAsync("editions", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(set));
        return resolver;
    }

    private FieldRestrictionEnforcementBehavior<SetEditionPricesCommand, Result> BuildBehavior(
        IRestrictedFieldsResolver resolver
    ) => new(resolver, _localizer);

    [Fact]
    public void Command_ImplementsBlanketRestrictedWrite_ForEditionsResource()
    {
        var command = BuildCommand();

        command.Should().BeAssignableTo<IBlanketRestrictedWrite>();
        ((IBlanketRestrictedWrite)command).RestrictableResource.Should().Be("editions");
    }

    [Fact]
    public async Task Handle_NothingRestrictedOnEditions_BehavesExactlyAsBefore()
    {
        // Regression-safety: this surface is called constantly; with no restriction configured
        // the behavior must be a pure passthrough into the unchanged handler logic.
        var resolver =
            BuildResolver( /* nothing restricted */
            );
        var behavior = BuildBehavior(resolver);
        var command = BuildCommand();

        RequestHandlerDelegate<Result> next = () =>
            _handler.Handle(command, CancellationToken.None);

        var result = await behavior.Handle(command, next, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        await _priceRepo.Received(1).DeleteByEditionAsync(EditionId, Arg.Any<CancellationToken>());
        await _priceRepo
            .Received(1)
            .UpsertAsync(
                Arg.Is<EditionPrice>(p =>
                    p.EditionId == EditionId
                    && p.Currency == Currency.USD
                    && p.BillingCycle == BillingCycle.Monthly
                    && p.Amount == 100m
                ),
                Arg.Any<CancellationToken>()
            );
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_AnyFieldRestrictedOnEditions_ReturnsForbidden_AndTableIsUnchanged()
    {
        // The restricted field doesn't even need to be a "price" field -- blanket means ANY
        // restriction on the resolved resource refuses the whole write, because a full-replace
        // command carries no per-property signal a generic behavior could inspect.
        var resolver = BuildResolver("SomeUnrelatedRestrictedField");
        var behavior = BuildBehavior(resolver);
        var command = BuildCommand();

        var handlerWasCalled = false;
        RequestHandlerDelegate<Result> next = () =>
        {
            handlerWasCalled = true;
            return _handler.Handle(command, CancellationToken.None);
        };

        var result = await behavior.Handle(command, next, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        result.Error.Code.Should().Be(ErrorCodes.FieldRestricted);

        // The part that matters most: the handler -- and therefore the delete-then-reinsert --
        // never ran at all. Not "ran and rolled back": never invoked.
        handlerWasCalled.Should().BeFalse();
        await _priceRepo
            .DidNotReceive()
            .DeleteByEditionAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await _priceRepo
            .DidNotReceive()
            .UpsertAsync(Arg.Any<EditionPrice>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
