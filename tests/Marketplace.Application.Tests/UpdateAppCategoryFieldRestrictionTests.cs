using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.Localization;
using Marketplace.Application.Abstractions;
using Marketplace.Application.Commands;
using Marketplace.Domain.Entities;
using Marketplace.Domain.Interfaces;
using NSubstitute;
using TestCommon.Helpers;
using Xunit;

namespace Marketplace.Application.Tests;

/// <summary>
/// Proves <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/> correctly guards
/// <see cref="UpdateAppCategoryCommand"/> ("appcategory" resource, restriction candidate:
/// <c>Description</c> -- wired for consistency on this low-sensitivity taxonomy row), per
/// <c>SCRIPE_FieldLevelSecurity_Tier2_Rollout_Plan_2026-08-27.md</c> Wave 4.
///
/// Every test wires the real <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/>
/// in front of the real <see cref="UpdateAppCategoryCommandHandler.Handle"/> as the pipeline's
/// <c>next</c> delegate -- only <see cref="IRestrictedFieldsResolver"/> and the handler's own
/// repository/unit-of-work dependencies are mocked, so a rejection here means the handler
/// genuinely never ran and the category genuinely never changed.
///
/// <c>Description</c> is a mandatory (non-nullable) positional field with no <c>!= null</c>
/// guard in the handler -- there is no patch-safe "omit this field" shape to test here. The
/// command's <c>Slug</c> is kept identical to the existing category's slug in every test so the
/// handler's slug-uniqueness re-check never engages -- unrelated to the FLS mechanism under test.
/// </summary>
public sealed class UpdateAppCategoryFieldRestrictionTests
{
    private readonly IAppCategoryRepository _repository = Substitute.For<IAppCategoryRepository>();
    private readonly IMarketplaceUnitOfWork _unitOfWork = Substitute.For<IMarketplaceUnitOfWork>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver =
        Substitute.For<IRestrictedFieldsResolver>();

    private readonly UpdateAppCategoryCommandHandler _handler;
    private readonly FieldRestrictionEnforcementBehavior<
        UpdateAppCategoryCommand,
        Result<bool>
    > _behavior;
    private readonly AppCategory _category;

    private readonly Guid _categoryId = Guid.NewGuid();
    private const string Slug = "productivity";
    private const string OriginalDescription = "Original category description.";

    public UpdateAppCategoryFieldRestrictionTests()
    {
        _localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        _localizer[Arg.Any<string>(), Arg.Any<object>()]
            .Returns("Field is restricted for this resource");

        _category = new AppCategory
        {
            Id = _categoryId,
            NameEn = "Productivity",
            NameAr = "الإنتاجية",
            Slug = Slug,
            Icon = "icon-productivity",
            Description = OriginalDescription,
            SortOrder = 1,
        };
        _repository.GetByIdAsync(_categoryId, Arg.Any<CancellationToken>()).Returns(_category);

        var platformAdmin = Substitute.For<ICurrentUser>();
        platformAdmin.IsSystemProtectedAdmin.Returns(true);
        _handler = new UpdateAppCategoryCommandHandler(_repository, platformAdmin, _unitOfWork);

        _behavior = new FieldRestrictionEnforcementBehavior<UpdateAppCategoryCommand, Result<bool>>(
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

    private Task<Result<bool>> RunThroughBehavior(UpdateAppCategoryCommand command) =>
        _behavior.Handle(
            command,
            () => _handler.Handle(command, CancellationToken.None),
            CancellationToken.None
        );

    private UpdateAppCategoryCommand BuildCommand(string description) =>
        new(_categoryId, "Productivity", "الإنتاجية", Slug, "icon-productivity", description, 1);

    // (b) Description NOT restricted, real value sent -> unchanged behavior, update succeeds.
    [Fact]
    public async Task Handle_DescriptionNotRestricted_RealValueSent_UpdatesDescription()
    {
        SetRestrictedFields("appcategory"); // nothing restricted

        var command = BuildCommand("New category description.");

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _category.Description.Should().Be("New category description.");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (a) Description restricted, real value sent -> Forbidden, category left unchanged.
    [Fact]
    public async Task Handle_DescriptionRestricted_RealValueSent_ReturnsForbidden_AndLeavesCategoryUnchanged()
    {
        SetRestrictedFields("appcategory", "Description");

        var command = BuildCommand("Attacker-controlled description.");

        var result = await RunThroughBehavior(command);

        var error = result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        error.Type.Should().Be(ErrorType.Forbidden);
        error.Message.Should().NotContain("Attacker-controlled description.");
        error.Message.Should().NotContain("Description");
        _category.Description.Should().Be(OriginalDescription);
        _repository.DidNotReceive().Update(Arg.Any<AppCategory>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (c) Description restricted, but the resolver's restriction is keyed on a DIFFERENT
    // resource ("appcatalog", not this handler's "appcategory") -> passes through unaffected,
    // proving the resource-key scoping actually matters.
    [Fact]
    public async Task Handle_DescriptionRestrictedForDifferentResource_PassesThrough()
    {
        SetRestrictedFields("appcatalog", "Description");
        SetRestrictedFields("appcategory"); // nothing restricted for this resource

        var command = BuildCommand("New category description.");

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _category.Description.Should().Be("New category description.");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
