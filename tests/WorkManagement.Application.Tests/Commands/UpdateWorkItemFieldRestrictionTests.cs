using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.Localization;
using NSubstitute;
using TestCommon.Helpers;
using WorkManagement.Application.Abstractions;
using WorkManagement.Application.Commands;
using WorkManagement.Domain.Enums;
using WorkManagement.Domain.Interfaces;
using Xunit;

namespace WorkManagement.Application.Tests.Commands;

using Entity = WorkManagement.Domain.Entities.WorkItem;

/// <summary>
/// Proves <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/> correctly guards
/// <see cref="UpdateWorkItemCommand"/> for the "workitems" resource -- Wave 3 of
/// <c>SCRIPE_FieldLevelSecurity_Tier2_Rollout_Plan_2026-08-27.md</c>.
///
/// Wires the real behavior in front of the real <see cref="UpdateWorkItemCommandHandler.Handle"/>
/// as the pipeline's <c>next</c> delegate -- only <see cref="IRestrictedFieldsResolver"/> and the
/// handler's own infra dependencies are mocked, so a rejection here means the handler genuinely
/// never ran and the entity genuinely never changed, not merely that some layer returned an error.
///
/// Case (d) exercises the documented limitation on <c>UpdateWorkItemCommand.RestrictableResource</c>:
/// <see cref="UpdateWorkItemCommandHandler"/> assigns <c>Description</c> unconditionally (no
/// <c>!= null</c> guard), so a restricted caller "omitting" it by sending <c>null</c> is not
/// rejected (null is the CLR default, indistinguishable from "not sent") but still clears the
/// field as a side effect.
/// </summary>
public sealed class UpdateWorkItemFieldRestrictionTests
{
    private readonly IWorkItemRepository _repository = Substitute.For<IWorkItemRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IWorkManagementUnitOfWork _unitOfWork =
        Substitute.For<IWorkManagementUnitOfWork>();
    private readonly IAdminReader _adminReader = Substitute.For<IAdminReader>();
    private readonly ICustomerAccountReader _customerAccountReader =
        Substitute.For<ICustomerAccountReader>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver =
        Substitute.For<IRestrictedFieldsResolver>();

    private readonly UpdateWorkItemCommandHandler _handler;
    private readonly FieldRestrictionEnforcementBehavior<UpdateWorkItemCommand, Result> _behavior;
    private readonly Entity _entity;

    private static readonly Guid TenantId = Guid.NewGuid();
    private static readonly Guid EntityId = Guid.NewGuid();
    private const string EncryptedId = "encrypted-workitem-id";
    private const string OriginalDescription = "original description";

    public UpdateWorkItemFieldRestrictionTests()
    {
        _l[Arg.Any<string>(), Arg.Any<object>()].Returns("Field is restricted for this resource");
        _idEncryption.TryDecrypt(EncryptedId).Returns(EntityId);
        _currentUser.TenantId.Returns(TenantId);

        _entity = new Entity
        {
            Id = EntityId,
            TenantId = TenantId,
            Title = "Original title",
            Description = OriginalDescription,
            Status = WorkItemStatus.Todo,
            Priority = WorkItemPriority.Normal,
        };
        _repository.GetByIdAsync(EntityId, Arg.Any<CancellationToken>()).Returns(_entity);

        _handler = new UpdateWorkItemCommandHandler(
            _repository,
            _idEncryption,
            _unitOfWork,
            _adminReader,
            _customerAccountReader,
            _currentUser,
            _l
        );

        _behavior = new FieldRestrictionEnforcementBehavior<UpdateWorkItemCommand, Result>(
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

    private Task<Result> RunThroughBehavior(UpdateWorkItemCommand command) =>
        _behavior.Handle(
            command,
            () => _handler.Handle(command, CancellationToken.None),
            CancellationToken.None
        );

    private static UpdateWorkItemCommand Command(string? description) =>
        new(
            EncryptedId,
            "Updated title",
            description,
            WorkItemStatus.InProgress,
            WorkItemPriority.High,
            null,
            null,
            true
        );

    // (a) Description restricted, real value sent -> Forbidden, entity unchanged, no save.
    [Fact]
    public async Task Handle_DescriptionRestricted_RealValueSent_ReturnsForbidden_AndLeavesEntityUnchanged()
    {
        SetRestrictedFields("workitems", "Description");

        var result = await RunThroughBehavior(Command(description: "attacker description"));

        var error = result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        error.Type.Should().Be(ErrorType.Forbidden);
        error.Message.Should().NotContain("attacker description");
        error.Message.Should().NotContain("Description");
        _entity.Description.Should().Be(OriginalDescription);
        _entity.Title.Should().Be("Original title");
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (b) Description NOT restricted, real value sent -> unchanged behavior, update succeeds.
    [Fact]
    public async Task Handle_DescriptionNotRestricted_RealValueSent_UpdatesDescription()
    {
        SetRestrictedFields("workitems"); // nothing restricted for "workitems"

        var result = await RunThroughBehavior(Command(description: "new description"));

        result.ShouldBeSuccess();
        _entity.Description.Should().Be("new description");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (c) Restriction configured on a DIFFERENT resource key -> unaffected passthrough.
    [Fact]
    public async Task Handle_RestrictionOnDifferentResourceKey_DoesNotAffectWorkItemsWrite()
    {
        SetRestrictedFields("someOtherResource", "Description");
        SetRestrictedFields("workitems"); // "workitems" itself has nothing restricted

        var result = await RunThroughBehavior(Command(description: "new description"));

        result.ShouldBeSuccess();
        _entity.Description.Should().Be("new description");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (d) Description restricted, request OMITS Description (sends null) -> passthrough, not
    // rejected -- null is the CLR default, indistinguishable from "not sent" by this mechanism.
    // Documented limitation: the handler's own unconditional assignment still clears the field.
    [Fact]
    public async Task Handle_DescriptionRestricted_RequestOmitsDescription_PassesThrough_ButClearsField()
    {
        SetRestrictedFields("workitems", "Description");

        var result = await RunThroughBehavior(Command(description: null));

        result.ShouldBeSuccess();
        _entity.Description.Should().BeNull();
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
