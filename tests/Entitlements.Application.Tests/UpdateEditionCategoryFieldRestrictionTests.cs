using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.Localization;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.EditionCategories.UpdateEditionCategory;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using NSubstitute;
using TestCommon.Helpers;

namespace Entitlements.Application.Tests;

/// <summary>
/// FLS write-path Tier 2: <see cref="UpdateEditionCategoryCommand"/> implements
/// <see cref="IHasRestrictableFields"/> for resource "editioncategories" -- candidates Name,
/// DisplayNameEn, DisplayNameAr, Description. <c>Name</c>/<c>DisplayNameEn</c> are mandatory
/// (always non-default, so the check degenerates to "reject once restricted"); <c>DisplayNameAr</c>
/// and <c>Description</c> are nullable and assigned unconditionally by
/// <c>UpdateEditionCategoryCommandHandler</c> -- omission-clears is an accepted, documented
/// limitation (see the command's own remarks), not tested as a bug here.
///
/// Wires the real <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/> in front
/// of the real <see cref="UpdateEditionCategoryCommandHandler"/> -- only
/// <see cref="IRestrictedFieldsResolver"/> and the handler's own repository/unit-of-work
/// dependencies are mocked.
/// </summary>
public sealed class UpdateEditionCategoryFieldRestrictionTests
{
    private readonly IEditionCategoryRepository _repository =
        Substitute.For<IEditionCategoryRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IEntitlementsUnitOfWork _unitOfWork =
        Substitute.For<IEntitlementsUnitOfWork>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly IRestrictedFieldsResolver _resolver =
        Substitute.For<IRestrictedFieldsResolver>();

    private readonly UpdateEditionCategoryCommandHandler _handler;
    private readonly FieldRestrictionEnforcementBehavior<
        UpdateEditionCategoryCommand,
        Result
    > _behavior;

    private static readonly Guid CategoryId = Guid.NewGuid();
    private const string EncodedCategoryId = "category-id";
    private const string OriginalName = "erp";
    private const string OriginalDisplayNameEn = "ERP";

    private readonly EditionCategory _category;

    public UpdateEditionCategoryFieldRestrictionTests()
    {
        _localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        _localizer[Arg.Any<string>(), Arg.Any<object>()].Returns(ci => ci.ArgAt<string>(0));
        _localizer.NotFound(Arg.Any<string>()).Returns(ci => $"{ci.Arg<string>()} not found");
        _localizer
            .AlreadyExists(Arg.Any<string>())
            .Returns(ci => $"{ci.Arg<string>()} already exists");

        _idEncryption.TryDecrypt(EncodedCategoryId).Returns(CategoryId);

        _category = new EditionCategory
        {
            Id = CategoryId,
            Name = OriginalName,
            DisplayNameEn = OriginalDisplayNameEn,
            IsDeleted = false,
        };
        _repository.GetByIdAsync(CategoryId, Arg.Any<CancellationToken>()).Returns(_category);
        _repository
            .NameExistsAsync(Arg.Any<string>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(false);

        _handler = new UpdateEditionCategoryCommandHandler(
            _repository,
            _idEncryption,
            _unitOfWork,
            _localizer
        );

        _behavior = new FieldRestrictionEnforcementBehavior<UpdateEditionCategoryCommand, Result>(
            _resolver,
            _localizer
        );
    }

    private static UpdateEditionCategoryCommand BuildCommand(
        string displayNameEn = "ERP Systems",
        int sortOrder = 1
    ) => new(EncodedCategoryId, OriginalName, displayNameEn, null, null, sortOrder);

    private void SetRestrictedFields(params string[] fields)
    {
        var set = new HashSet<string>(fields, StringComparer.OrdinalIgnoreCase);
        _resolver
            .GetRestrictedFieldsAsync("editioncategories", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(set));
    }

    private Task<Result> RunThroughBehavior(UpdateEditionCategoryCommand command) =>
        _behavior.Handle(
            command,
            () => _handler.Handle(command, CancellationToken.None),
            CancellationToken.None
        );

    [Fact]
    public void Command_ImplementsHasRestrictableFields_ForEditionCategoriesResource()
    {
        var command = BuildCommand();

        command.Should().BeAssignableTo<IHasRestrictableFields>();
        ((IHasRestrictableFields)command).RestrictableResource.Should().Be("editioncategories");
    }

    // (b) DisplayNameEn NOT restricted, real value sent -> unchanged behavior, update succeeds.
    [Fact]
    public async Task Handle_DisplayNameEnNotRestricted_RealValueSent_UpdatesDisplayNameEn()
    {
        SetRestrictedFields(); // nothing restricted

        var command = BuildCommand("ERP Systems");

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _category.DisplayNameEn.Should().Be("ERP Systems");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (a) DisplayNameEn restricted, real value sent -> Forbidden, entity unchanged, no SaveChanges.
    [Fact]
    public async Task Handle_DisplayNameEnRestricted_RealValueSent_ReturnsForbidden_AndLeavesUnchanged()
    {
        SetRestrictedFields("DisplayNameEn");

        var command = BuildCommand("attacker-supplied-display-name");

        var result = await RunThroughBehavior(command);

        var error = result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        error.Type.Should().Be(ErrorType.Forbidden);
        error.Message.Should().NotContain("attacker-supplied-display-name");
        error.Message.Should().NotContain("DisplayNameEn");
        _category.DisplayNameEn.Should().Be(OriginalDisplayNameEn);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (c) Restriction on a DIFFERENT resource key -> unaffected passthrough.
    [Fact]
    public async Task Handle_RestrictionOnDifferentResource_DoesNotAffectEditionCategoriesWrite()
    {
        // Restricted on "features", not "editioncategories" -- must not affect this write.
        _resolver
            .GetRestrictedFieldsAsync("features", Arg.Any<CancellationToken>())
            .Returns(
                Task.FromResult(
                    new HashSet<string>(new[] { "DisplayNameEn" }, StringComparer.OrdinalIgnoreCase)
                )
            );
        SetRestrictedFields(); // nothing restricted for "editioncategories"

        var command = BuildCommand("ERP Systems");

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _category.DisplayNameEn.Should().Be("ERP Systems");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (d) DisplayNameAr restricted, request OMITS DisplayNameAr (sends null) -> passthrough, no
    // rejection -- proves the mechanism does not false-positive on ordinary omission.
    [Fact]
    public async Task Handle_DisplayNameArRestricted_RequestOmitsDisplayNameAr_PassesThrough()
    {
        SetRestrictedFields("DisplayNameAr");

        var command = BuildCommand("ERP Systems"); // DisplayNameAr omitted (null)

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
