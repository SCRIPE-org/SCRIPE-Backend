using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.Localization;
using NSubstitute;
using OrganizationCore.Application.Abstractions;
using OrganizationCore.Application.Commands;
using OrganizationCore.Domain.Interfaces;
using TestCommon.Helpers;
using Xunit;

namespace OrganizationCore.Application.Tests.Commands;

using Entity = OrganizationCore.Domain.Entities.Site;

/// <summary>
/// Proves <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/> correctly guards
/// <see cref="UpdateSiteCommand"/> ("sites" resource, restriction candidates: <c>Name</c> and
/// <c>Address</c>; <c>TimeZone</c> is locale/config, not a restrictable business field, and is
/// intentionally out of scope), per
/// <c>SCRIPE_FieldLevelSecurity_Tier2_Rollout_Plan_2026-08-27.md</c> Wave 3.
///
/// Every test wires the real <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/>
/// in front of the real <see cref="UpdateSiteCommandHandler.Handle"/> as the pipeline's
/// <c>next</c> delegate -- only <see cref="IRestrictedFieldsResolver"/> and the handler's own
/// infra dependencies are mocked, so a rejection here means the handler genuinely never ran and
/// <c>Site.Address</c> genuinely never changed, not merely that some layer returned an error.
///
/// <c>UpdateSiteCommandHandler</c> assigns <c>Address</c> unconditionally (no <c>!= null</c>
/// guard) -- like <c>UpdateStaffMemberCommandHandler</c> in Wave 1, "omitting Address" does not
/// leave it unchanged; it clears it. That accepted trade-off is documented on
/// <see cref="UpdateSiteCommand.RestrictableResource"/> and is exercised, not hidden, by
/// <see cref="Handle_AddressRestricted_RequestOmitsAddress_PassesThrough_ButSilentlyClearsAddress"/>.
/// </summary>
public sealed class UpdateSiteFieldRestrictionTests
{
    private readonly ISiteRepository _repository = Substitute.For<ISiteRepository>();
    private readonly IBranchRepository _branchRepository = Substitute.For<IBranchRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IOrganizationCoreUnitOfWork _unitOfWork =
        Substitute.For<IOrganizationCoreUnitOfWork>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IOperationalScopeAccessResolver _scopeResolver =
        Substitute.For<IOperationalScopeAccessResolver>();
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver =
        Substitute.For<IRestrictedFieldsResolver>();

    private readonly UpdateSiteCommandHandler _handler;
    private readonly FieldRestrictionEnforcementBehavior<UpdateSiteCommand, Result> _behavior;
    private readonly Entity _entity;

    private readonly Guid _siteId = Guid.NewGuid();
    private readonly Guid _ownTenantId = Guid.NewGuid();
    private readonly Guid _branchId = Guid.NewGuid();
    private const string EncryptedId = "enc-site-id";
    private const string EncryptedBranchId = "enc-branch-id";
    private const string OriginalName = "Original Site";
    private const string OriginalAddress = "1 Original Way";

    public UpdateSiteFieldRestrictionTests()
    {
        _localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        _localizer[Arg.Any<string>(), Arg.Any<object>()]
            .Returns("Field is restricted for this resource");

        _currentUser.TenantId.Returns(_ownTenantId);
        _idEncryption.TryDecrypt(EncryptedId).Returns(_siteId);
        _idEncryption.TryDecrypt(EncryptedBranchId).Returns(_branchId);

        _entity = new Entity
        {
            Id = _siteId,
            Name = OriginalName,
            Address = OriginalAddress,
            BranchId = Guid.NewGuid(),
            TenantId = _ownTenantId,
        };
        _repository.GetByIdAsync(_siteId, Arg.Any<CancellationToken>()).Returns(_entity);
        _scopeResolver
            .CanAccessBranchAsync(
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        _branchRepository
            .GetByIdAsync(_branchId, Arg.Any<CancellationToken>())
            .Returns(
                new OrganizationCore.Domain.Entities.Branch
                {
                    Id = _branchId,
                    TenantId = _ownTenantId,
                }
            );

        _handler = new UpdateSiteCommandHandler(
            _repository,
            _branchRepository,
            _idEncryption,
            _unitOfWork,
            _localizer,
            _currentUser,
            _scopeResolver
        );

        _behavior = new FieldRestrictionEnforcementBehavior<UpdateSiteCommand, Result>(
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

    private Task<Result> RunThroughBehavior(UpdateSiteCommand command) =>
        _behavior.Handle(
            command,
            () => _handler.Handle(command, CancellationToken.None),
            CancellationToken.None
        );

    // (b) Address NOT restricted, real value sent -> unchanged behavior, update succeeds.
    [Fact]
    public async Task Handle_AddressNotRestricted_RealValueSent_UpdatesAddress()
    {
        SetRestrictedFields("sites"); // nothing restricted for "sites"

        var command = new UpdateSiteCommand(
            EncryptedId,
            OriginalName,
            EncryptedBranchId,
            "2 New Way",
            null
        );

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _entity.Address.Should().Be("2 New Way");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (a) Address restricted, real value sent -> Forbidden, entity left unchanged.
    [Fact]
    public async Task Handle_AddressRestricted_RealValueSent_ReturnsForbidden_AndLeavesAddressUnchanged()
    {
        SetRestrictedFields("sites", "Address");

        var command = new UpdateSiteCommand(
            EncryptedId,
            OriginalName,
            EncryptedBranchId,
            "Attacker Address",
            null
        );

        var result = await RunThroughBehavior(command);

        var error = result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        error.Type.Should().Be(ErrorType.Forbidden);
        error.Message.Should().NotContain("Attacker Address");
        error.Message.Should().NotContain("Address");
        _entity.Address.Should().Be(OriginalAddress);
        _entity.Name.Should().Be(OriginalName);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (c) Address restricted, but the resolver's restriction is keyed on a DIFFERENT resource
    // ("branches", not this handler's "sites") -> passes through unaffected, proving the
    // resource-key scoping actually matters.
    [Fact]
    public async Task Handle_AddressRestrictedForDifferentResource_PassesThrough()
    {
        SetRestrictedFields("branches", "Address");
        _restrictedFieldsResolver
            .GetRestrictedFieldsAsync("sites", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new HashSet<string>(StringComparer.OrdinalIgnoreCase)));

        var command = new UpdateSiteCommand(
            EncryptedId,
            OriginalName,
            EncryptedBranchId,
            "2 New Way",
            null
        );

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _entity.Address.Should().Be("2 New Way");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // Accepted limitation (documented on UpdateSiteCommand.RestrictableResource, not a bug fixed
    // here): the handler assigns Address unconditionally, with no `!= null` guard. A caller
    // restricted from Address cannot write a non-default value through (case (a) above), but CAN
    // still send null (the ordinary "omit this field" shape) and have it pass the behavior's
    // default-value check -- which then silently clears the field, because the handler has no
    // patch-safety logic to fall back on. This locks in that known, accepted product-wide
    // trade-off so a future change to it is a deliberate, visible diff.
    [Fact]
    public async Task Handle_AddressRestricted_RequestOmitsAddress_PassesThrough_ButSilentlyClearsAddress()
    {
        SetRestrictedFields("sites", "Address");

        var command = new UpdateSiteCommand(
            EncryptedId,
            OriginalName,
            EncryptedBranchId,
            null,
            null
        ); // Address omitted

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _entity.Address.Should().BeNull();
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
