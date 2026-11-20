using AstraFlow.Assertions;
using Compliance.Application.Abstractions;
using Compliance.Application.Commands.DataInventory;
using Compliance.Domain.Entities;
using Compliance.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.Localization;
using NSubstitute;
using TestCommon.Helpers;
using Xunit;

namespace Compliance.Application.Tests;

/// <summary>
/// Proves <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/> correctly guards
/// <see cref="UpdateDataInventoryCommand"/> for the "compliancedatainventory" resource -- Wave 3
/// of <c>SCRIPE_FieldLevelSecurity_Tier2_Rollout_Plan_2026-08-27.md</c>.
///
/// Wires the real behavior in front of the real
/// <see cref="UpdateDataInventoryCommandHandler.Handle"/> as the pipeline's <c>next</c> delegate
/// -- only <see cref="IRestrictedFieldsResolver"/> and the handler's own infra dependencies are
/// mocked, so a rejection here means the handler genuinely never ran and the item genuinely never
/// changed. The caller is set up as the item's own tenant so every case exercises the FLS
/// mechanism itself, not the unrelated tenant-ownership guard already covered by
/// <c>UpdateDataInventoryCommandHandlerTests</c>.
/// </summary>
public sealed class UpdateDataInventoryFieldRestrictionTests
{
    private readonly IComplianceUnitOfWork _unitOfWork = Substitute.For<IComplianceUnitOfWork>();
    private readonly IDataInventoryRepository _repository =
        Substitute.For<IDataInventoryRepository>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver =
        Substitute.For<IRestrictedFieldsResolver>();

    private readonly UpdateDataInventoryCommandHandler _handler;
    private readonly FieldRestrictionEnforcementBehavior<
        UpdateDataInventoryCommand,
        Result
    > _behavior;
    private readonly DataInventoryItem _item;

    private static readonly Guid TenantId = Guid.NewGuid();
    private static readonly Guid ItemId = Guid.NewGuid();
    private const string OriginalDescription = "original description";

    public UpdateDataInventoryFieldRestrictionTests()
    {
        _l[Arg.Any<string>(), Arg.Any<object>()].Returns("Field is restricted for this resource");
        _currentUser.TenantId.Returns(TenantId);

        _item = new DataInventoryItem
        {
            Id = ItemId,
            TenantId = TenantId,
            ModuleName = "Identity",
            EntityName = "User",
            FieldName = "Email",
            Description = OriginalDescription,
        };
        _repository.GetByIdAsync(ItemId, Arg.Any<CancellationToken>()).Returns(_item);

        _handler = new UpdateDataInventoryCommandHandler(_unitOfWork, _repository, _currentUser);

        _behavior = new FieldRestrictionEnforcementBehavior<UpdateDataInventoryCommand, Result>(
            _restrictedFieldsResolver,
            _l
        );
    }

    private void SetRestrictedFields(string resource, params string[] fields)
    {
        var set = new HashSet<string>(fields, StringComparer.OrdinalIgnoreCase);
        _restrictedFieldsResolver
            .GetRestrictedFieldsAsync(resource, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(set));
    }

    private Task<Result> RunThroughBehavior(UpdateDataInventoryCommand command) =>
        _behavior.Handle(
            command,
            () => _handler.Handle(command, CancellationToken.None),
            CancellationToken.None
        );

    private static UpdateDataInventoryCommand Command(string? description) =>
        new(ItemId, "Identity", "User", "Email", "PII", description, true, true, "Consent");

    // (a) Description restricted, real value sent -> Forbidden, item unchanged, no save.
    [Fact]
    public async Task Handle_DescriptionRestricted_RealValueSent_ReturnsForbidden_AndLeavesItemUnchanged()
    {
        SetRestrictedFields("compliancedatainventory", "Description");

        var result = await RunThroughBehavior(Command(description: "attacker description"));

        var error = result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        error.Type.Should().Be(ErrorType.Forbidden);
        error.Message.Should().NotContain("attacker description");
        error.Message.Should().NotContain("Description");
        _item.Description.Should().Be(OriginalDescription);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (b) Description NOT restricted, real value sent -> unchanged behavior, update succeeds.
    [Fact]
    public async Task Handle_DescriptionNotRestricted_RealValueSent_UpdatesDescription()
    {
        SetRestrictedFields("compliancedatainventory"); // nothing restricted

        var result = await RunThroughBehavior(Command(description: "new description"));

        result.ShouldBeSuccess();
        _item.Description.Should().Be("new description");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (c) Restriction configured on a DIFFERENT resource key -> unaffected passthrough.
    [Fact]
    public async Task Handle_RestrictionOnDifferentResourceKey_DoesNotAffectDataInventoryWrite()
    {
        SetRestrictedFields("someOtherResource", "Description");
        SetRestrictedFields("compliancedatainventory"); // this resource itself has nothing restricted

        var result = await RunThroughBehavior(Command(description: "new description"));

        result.ShouldBeSuccess();
        _item.Description.Should().Be("new description");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (d) Description restricted, request OMITS Description (sends null) -> passthrough, not
    // rejected -- null is the CLR default, indistinguishable from "not sent" by this mechanism.
    // Documented limitation: the handler's own unconditional assignment still clears the field.
    [Fact]
    public async Task Handle_DescriptionRestricted_RequestOmitsDescription_PassesThrough_ButClearsField()
    {
        SetRestrictedFields("compliancedatainventory", "Description");

        var result = await RunThroughBehavior(Command(description: null));

        result.ShouldBeSuccess();
        _item.Description.Should().BeNull();
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
