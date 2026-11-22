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
/// <see cref="UpdateAppListingCommand"/> ("appcatalog" resource, restriction candidate:
/// <c>Description</c> -- <c>Name</c>/<c>Tagline</c>/<c>IconUrl</c>/<c>Version</c> are cosmetic
/// metadata, not candidates), per
/// <c>SCRIPE_FieldLevelSecurity_Tier2_Rollout_Plan_2026-08-27.md</c> Wave 4.
///
/// <c>appcatalog</c> is also the resource key for <see cref="SetAppPricingCommand"/> (same
/// <c>AppCatalogController</c>, no <c>[Resource]</c> override) -- see the shared-key note on
/// <see cref="UpdateAppListingCommand.RestrictableResource"/> -- but that cross-command sharing
/// is exercised by <see cref="SetAppPricingFieldRestrictionTests"/>, not duplicated here.
///
/// Every test wires the real <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/>
/// in front of the real <see cref="UpdateAppListingCommandHandler.Handle"/> as the pipeline's
/// <c>next</c> delegate -- only <see cref="IRestrictedFieldsResolver"/> and the handler's own
/// repository/unit-of-work/ownership dependencies are mocked, so a rejection here means the
/// handler genuinely never ran and the listing genuinely never changed.
///
/// <c>Description</c> is a mandatory (non-nullable) positional field with no <c>!= null</c>
/// guard in the handler -- there is no patch-safe "omit this field" shape to test here.
/// </summary>
public sealed class UpdateAppListingFieldRestrictionTests
{
    private readonly IAppListingRepository _repository = Substitute.For<IAppListingRepository>();
    private readonly IDeveloperProfileRepository _devRepo =
        Substitute.For<IDeveloperProfileRepository>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IMarketplaceUnitOfWork _unitOfWork = Substitute.For<IMarketplaceUnitOfWork>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver =
        Substitute.For<IRestrictedFieldsResolver>();

    private readonly UpdateAppListingCommandHandler _handler;
    private readonly FieldRestrictionEnforcementBehavior<
        UpdateAppListingCommand,
        Result<bool>
    > _behavior;
    private readonly AppListing _listing;

    private readonly Guid _listingId = Guid.NewGuid();
    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _developerProfileId = Guid.NewGuid();
    private const string OriginalDescription = "Original description.";

    public UpdateAppListingFieldRestrictionTests()
    {
        _localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        _localizer[Arg.Any<string>(), Arg.Any<object>()]
            .Returns("Field is restricted for this resource");

        _currentUser.TenantId.Returns(_tenantId);
        _devRepo
            .GetByTenantIdAsync(_tenantId, Arg.Any<CancellationToken>())
            .Returns(new DeveloperProfile { Id = _developerProfileId, TenantId = _tenantId });

        _listing = new AppListing
        {
            Id = _listingId,
            DeveloperProfileId = _developerProfileId,
            Name = "Existing App",
            Tagline = "Existing Tagline",
            Description = OriginalDescription,
            IconUrl = "https://icons.test/old.png",
            Version = "1.0.0",
        };
        _repository.GetByIdAsync(_listingId, Arg.Any<CancellationToken>()).Returns(_listing);

        _handler = new UpdateAppListingCommandHandler(
            _repository,
            _devRepo,
            _currentUser,
            _unitOfWork
        );

        _behavior = new FieldRestrictionEnforcementBehavior<UpdateAppListingCommand, Result<bool>>(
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

    private Task<Result<bool>> RunThroughBehavior(UpdateAppListingCommand command) =>
        _behavior.Handle(
            command,
            () => _handler.Handle(command, CancellationToken.None),
            CancellationToken.None
        );

    private UpdateAppListingCommand BuildCommand(string description) =>
        new(
            _listingId,
            "Existing App",
            "Existing Tagline",
            description,
            "https://icons.test/old.png",
            "1.0.0"
        );

    // (b) Description NOT restricted, real value sent -> unchanged behavior, update succeeds.
    [Fact]
    public async Task Handle_DescriptionNotRestricted_RealValueSent_UpdatesDescription()
    {
        SetRestrictedFields("appcatalog"); // nothing restricted

        var command = BuildCommand("New description.");

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _listing.Description.Should().Be("New description.");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (a) Description restricted, real value sent -> Forbidden, listing left unchanged.
    [Fact]
    public async Task Handle_DescriptionRestricted_RealValueSent_ReturnsForbidden_AndLeavesListingUnchanged()
    {
        SetRestrictedFields("appcatalog", "Description");

        var command = BuildCommand("Attacker-controlled description.");

        var result = await RunThroughBehavior(command);

        var error = result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        error.Type.Should().Be(ErrorType.Forbidden);
        error.Message.Should().NotContain("Attacker-controlled description.");
        error.Message.Should().NotContain("Description");
        _listing.Description.Should().Be(OriginalDescription);
        _repository.DidNotReceive().Update(Arg.Any<AppListing>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (c) Description restricted, but the resolver's restriction is keyed on a DIFFERENT
    // resource ("plugincatalog", not this handler's "appcatalog") -> passes through unaffected,
    // proving the resource-key scoping actually matters.
    [Fact]
    public async Task Handle_DescriptionRestrictedForDifferentResource_PassesThrough()
    {
        SetRestrictedFields("plugincatalog", "Description");
        SetRestrictedFields("appcatalog"); // nothing restricted for this resource

        var command = BuildCommand("New description.");

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _listing.Description.Should().Be("New description.");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
