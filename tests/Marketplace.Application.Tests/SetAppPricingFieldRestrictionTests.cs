using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.Localization;
using Marketplace.Application.Abstractions;
using Marketplace.Application.Commands;
using Marketplace.Domain.Entities;
using Marketplace.Domain.Enums;
using Marketplace.Domain.Interfaces;
using NSubstitute;
using TestCommon.Helpers;
using Xunit;

namespace Marketplace.Application.Tests;

/// <summary>
/// Proves <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/> correctly guards
/// <see cref="SetAppPricingCommand"/>. <c>Price</c>, <c>Currency</c>, and <c>TrialDays</c> are all
/// non-nullable on this command -- there is no per-field presence signal structurally possible --
/// so it implements <see cref="IBlanketRestrictedWrite"/> rather than the precise per-property
/// <see cref="IHasRestrictableFields"/> check, per
/// <c>SCRIPE_FieldLevelSecurity_Tier2_Rollout_Plan_2026-08-27.md</c> Wave 4.
///
/// The resolved resource key is "appcatalog", shared with <see cref="UpdateAppListingCommand"/>
/// (same <c>AppCatalogController</c>, no <c>[Resource]</c> override) -- a restriction configured
/// for that command's <c>Description</c> field therefore also blanket-blocks every pricing write,
/// which the first rejection test below exercises directly.
///
/// Every test wires the real <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/>
/// in front of the real <see cref="SetAppPricingCommandHandler.Handle"/> as the pipeline's
/// <c>next</c> delegate -- only <see cref="IRestrictedFieldsResolver"/> and the handler's own
/// repository/unit-of-work/ownership dependencies are mocked, so a rejection here means the
/// handler genuinely never ran and no <see cref="AppPricing"/> row was ever written.
/// </summary>
public sealed class SetAppPricingFieldRestrictionTests
{
    private readonly IAppListingRepository _listingRepo = Substitute.For<IAppListingRepository>();
    private readonly IAppPricingRepository _pricingRepo = Substitute.For<IAppPricingRepository>();
    private readonly IDeveloperProfileRepository _devRepo =
        Substitute.For<IDeveloperProfileRepository>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IMarketplaceUnitOfWork _unitOfWork = Substitute.For<IMarketplaceUnitOfWork>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver =
        Substitute.For<IRestrictedFieldsResolver>();

    private readonly SetAppPricingCommandHandler _handler;
    private readonly FieldRestrictionEnforcementBehavior<
        SetAppPricingCommand,
        Result<Guid>
    > _behavior;
    private readonly AppListing _listing;

    private readonly Guid _listingId = Guid.NewGuid();
    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _developerProfileId = Guid.NewGuid();

    public SetAppPricingFieldRestrictionTests()
    {
        _localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        _localizer[Arg.Any<string>(), Arg.Any<object>()]
            .Returns("Field is restricted for this resource");

        _currentUser.TenantId.Returns(_tenantId);
        _devRepo
            .GetByTenantIdAsync(_tenantId, Arg.Any<CancellationToken>())
            .Returns(new DeveloperProfile { Id = _developerProfileId, TenantId = _tenantId });

        _listing = new AppListing { Id = _listingId, DeveloperProfileId = _developerProfileId };
        _listingRepo.GetByIdAsync(_listingId, Arg.Any<CancellationToken>()).Returns(_listing);
        _pricingRepo
            .GetByListingIdAsync(_listingId, Arg.Any<CancellationToken>())
            .Returns((AppPricing?)null);

        _handler = new SetAppPricingCommandHandler(
            _listingRepo,
            _pricingRepo,
            _devRepo,
            _currentUser,
            _unitOfWork
        );

        _behavior = new FieldRestrictionEnforcementBehavior<SetAppPricingCommand, Result<Guid>>(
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

    private Task<Result<Guid>> RunThroughBehavior(SetAppPricingCommand command) =>
        _behavior.Handle(
            command,
            () => _handler.Handle(command, CancellationToken.None),
            CancellationToken.None
        );

    private SetAppPricingCommand BuildCommand() =>
        new(_listingId, PricingModel.PaidOnce, 9.99m, "USD", 0);

    [Fact]
    public void Command_ImplementsBlanketRestrictedWrite_ForAppCatalogResource()
    {
        var command = BuildCommand();

        command.Should().BeAssignableTo<IBlanketRestrictedWrite>();
        ((IBlanketRestrictedWrite)command).RestrictableResource.Should().Be("appcatalog");
    }

    // (a) ANY field restricted on "appcatalog" -> Forbidden, no pricing row created, no
    // SaveChanges. Restricting "Description" here (a field that doesn't even exist on this
    // command) proves the shared-key/blanket mechanics: the specific field name is irrelevant,
    // and this is exactly the cross-command sharing UpdateAppListingCommand's restriction would
    // trigger against a pricing write.
    [Fact]
    public async Task Handle_AnyFieldRestrictedOnAppCatalog_ReturnsForbidden_AndDoesNotWritePricing()
    {
        SetRestrictedFields("appcatalog", "Description");

        var command = BuildCommand();

        var result = await RunThroughBehavior(command);

        var error = result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        error.Type.Should().Be(ErrorType.Forbidden);
        await _pricingRepo
            .DidNotReceive()
            .AddAsync(Arg.Any<AppPricing>(), Arg.Any<CancellationToken>());
        _pricingRepo.DidNotReceive().Update(Arg.Any<AppPricing>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (b) nothing restricted on "appcatalog" -> regression-safety passthrough, pricing is set.
    [Fact]
    public async Task Handle_NothingRestrictedOnAppCatalog_SetsPricing()
    {
        SetRestrictedFields("appcatalog"); // nothing restricted

        var command = BuildCommand();

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        await _pricingRepo
            .Received(1)
            .AddAsync(Arg.Any<AppPricing>(), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (c) restriction configured on a DIFFERENT resource key -> unaffected passthrough. The
    // behavior resolves restricted fields keyed strictly by "appcatalog"; a restriction on some
    // unrelated resource must not leak into this check.
    [Fact]
    public async Task Handle_RestrictionOnDifferentResource_DoesNotAffectPricingWrite()
    {
        SetRestrictedFields("plugincatalog", "Price");
        SetRestrictedFields("appcatalog"); // nothing restricted for this resource

        var command = BuildCommand();

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        await _pricingRepo
            .Received(1)
            .AddAsync(Arg.Any<AppPricing>(), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
