using System.Linq.Expressions;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.Abstractions;
using CustomFields.Application.Commands;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Interfaces;
using NSubstitute;

namespace CustomFields.Application.Tests.Commands;

public sealed class ReorderFieldGroupsCommandHandlerTests
{
    private readonly IFieldGroupRepository _repository = Substitute.For<IFieldGroupRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly ICustomFieldsUnitOfWork _unitOfWork =
        Substitute.For<ICustomFieldsUnitOfWork>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly ReorderFieldGroupsCommandHandler _handler;

    public ReorderFieldGroupsCommandHandlerTests()
    {
        _handler = new ReorderFieldGroupsCommandHandler(
            _repository,
            _idEncryption,
            _unitOfWork,
            _currentUser,
            _l
        );
    }

    /// <summary>
    /// Fix round 1 (M-1): the handler bulk-resolves via IReadRepository.FindAsync instead of
    /// a per-item GetByIdAsync loop -- this stubs FindAsync to return exactly the given set,
    /// regardless of the predicate expression's content (mirrors this suite's existing
    /// convention of exercising the HANDLER's own guards against a mocked repository, not
    /// re-simulating EF's global tenant filter inside the mock).
    /// </summary>
    private void StubFindAsyncReturns(params FieldGroup[] groups) =>
        _repository
            .FindAsync(Arg.Any<Expression<Func<FieldGroup, bool>>>(), Arg.Any<CancellationToken>())
            .Returns(groups.ToList());

    [Fact]
    public async Task Handle_ShouldApplyEveryItemsNewSortOrder_WhenAllValid()
    {
        var tenantId = Guid.NewGuid();
        var group1 = new FieldGroup
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            EntityTypeKey = "contacts.person",
            SortOrder = 0,
        };
        var group2 = new FieldGroup
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            EntityTypeKey = "contacts.person",
            SortOrder = 1,
        };

        _idEncryption.TryDecrypt("enc-1").Returns(group1.Id);
        _idEncryption.TryDecrypt("enc-2").Returns(group2.Id);
        StubFindAsyncReturns(group1, group2);
        _currentUser.TenantId.Returns(tenantId);

        var command = new ReorderFieldGroupsCommand(
            new List<FieldGroupReorderItem> { new("enc-1", 5), new("enc-2", 10) }
        );

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        group1.SortOrder.Should().Be(5);
        group2.SortOrder.Should().Be(10);
        _repository.Received(1).Update(group1);
        _repository.Received(1).Update(group2);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldBeIdempotent_WhenTheSamePayloadIsAppliedTwice()
    {
        var tenantId = Guid.NewGuid();
        var group = new FieldGroup
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            EntityTypeKey = "contacts.person",
            SortOrder = 0,
        };

        _idEncryption.TryDecrypt("enc-1").Returns(group.Id);
        StubFindAsyncReturns(group);
        _currentUser.TenantId.Returns(tenantId);

        var command = new ReorderFieldGroupsCommand(
            new List<FieldGroupReorderItem> { new("enc-1", 7) }
        );

        var firstResult = await _handler.Handle(command, CancellationToken.None);
        var secondResult = await _handler.Handle(command, CancellationToken.None);

        firstResult.IsSuccess.Should().BeTrue();
        secondResult.IsSuccess.Should().BeTrue();
        group.SortOrder.Should().Be(7);
    }

    [Fact]
    public async Task Handle_ShouldFailWithoutMutatingAnyRow_WhenOneItemFailsOwnershipCheck()
    {
        // Safety: the whole reorder must fail atomically rather than partially apply.
        var tenantId = Guid.NewGuid();
        var otherTenantId = Guid.NewGuid();
        var ownGroup = new FieldGroup
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            EntityTypeKey = "contacts.person",
            SortOrder = 0,
        };
        var foreignGroup = new FieldGroup
        {
            Id = Guid.NewGuid(),
            TenantId = otherTenantId,
            EntityTypeKey = "contacts.person",
            SortOrder = 0,
        };

        _idEncryption.TryDecrypt("enc-own").Returns(ownGroup.Id);
        _idEncryption.TryDecrypt("enc-foreign").Returns(foreignGroup.Id);
        StubFindAsyncReturns(ownGroup, foreignGroup);
        _currentUser.TenantId.Returns(tenantId);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var command = new ReorderFieldGroupsCommand(
            new List<FieldGroupReorderItem> { new("enc-own", 5), new("enc-foreign", 10) }
        );

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        ownGroup.SortOrder.Should().Be(0); // untouched -- nothing partially applied
        _repository.DidNotReceiveWithAnyArgs().Update(default!);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnInvalidId_WhenAnItemIdCannotBeDecrypted()
    {
        var command = new ReorderFieldGroupsCommand(
            new List<FieldGroupReorderItem> { new("bad-id", 1) }
        );
        _idEncryption.TryDecrypt("bad-id").Returns((Guid?)null);

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenAnItemIdIsNotInTheBulkResult()
    {
        // Covers the "missing from FindAsync's result" branch specifically -- distinct from
        // the decrypt-failure and ownership-failure branches above, this is what a
        // nonexistent or soft-deleted group id looks like post fix-round-1's bulk swap.
        var tenantId = Guid.NewGuid();
        _idEncryption.TryDecrypt("enc-missing").Returns(Guid.NewGuid());
        StubFindAsyncReturns(); // bulk fetch finds nothing
        _currentUser.TenantId.Returns(tenantId);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var command = new ReorderFieldGroupsCommand(
            new List<FieldGroupReorderItem> { new("enc-missing", 1) }
        );

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnValidation_WhenPayloadHasMoreThanMaxReorderItems()
    {
        // Fix round 1 (M-1): the module's own batch-cap idiom
        // (GetBulkEntityCustomFieldValuesQueryHandler.MaxOwnerIds), applied here as
        // ReorderFieldGroupsCommandHandler.MaxReorderItems = 100.
        var items = Enumerable
            .Range(0, 101)
            .Select(i => new FieldGroupReorderItem($"enc-{i}", i))
            .ToList();
        var command = new ReorderFieldGroupsCommand(items);

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.ValidationFailed);
        _idEncryption.DidNotReceive().TryDecrypt(Arg.Any<string>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnValidation_WhenPayloadContainsDuplicateIds()
    {
        // Fix round 1 (M-9): a payload that reuses the same group id twice must be rejected
        // up front, not silently let the last occurrence win.
        var tenantId = Guid.NewGuid();
        var group = new FieldGroup
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            EntityTypeKey = "contacts.person",
            SortOrder = 0,
        };
        _idEncryption.TryDecrypt("enc-dup").Returns(group.Id);
        _currentUser.TenantId.Returns(tenantId);

        var command = new ReorderFieldGroupsCommand(
            new List<FieldGroupReorderItem> { new("enc-dup", 1), new("enc-dup", 2) }
        );

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.ValidationFailed);
        await _repository
            .DidNotReceiveWithAnyArgs()
            .FindAsync(default(Expression<Func<FieldGroup, bool>>)!, default);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnValidation_WhenPayloadMixesMoreThanOneEntityType()
    {
        // Fix round 1 (M-9): SortOrder only has meaning within one entity type's own group
        // list (GetFieldGroupsQueryHandler filters by EntityTypeKey before ordering), so a
        // payload spanning two entity types would silently produce a nonsense ordering.
        var tenantId = Guid.NewGuid();
        var personGroup = new FieldGroup
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            EntityTypeKey = "contacts.person",
            SortOrder = 0,
        };
        var orgGroup = new FieldGroup
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            EntityTypeKey = "contacts.organization",
            SortOrder = 0,
        };

        _idEncryption.TryDecrypt("enc-person").Returns(personGroup.Id);
        _idEncryption.TryDecrypt("enc-org").Returns(orgGroup.Id);
        StubFindAsyncReturns(personGroup, orgGroup);
        _currentUser.TenantId.Returns(tenantId);

        var command = new ReorderFieldGroupsCommand(
            new List<FieldGroupReorderItem> { new("enc-person", 1), new("enc-org", 2) }
        );

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.ValidationFailed);
        personGroup.SortOrder.Should().Be(0); // untouched
        orgGroup.SortOrder.Should().Be(0);
        _repository.DidNotReceiveWithAnyArgs().Update(default!);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
