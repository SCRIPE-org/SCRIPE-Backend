using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using FluentAssertions;
using NSubstitute;
using CustomFields.Application.Abstractions;
using CustomFields.Application.Commands;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Interfaces;

namespace CustomFields.Application.Tests.Commands;

public sealed class ReorderFieldGroupsCommandHandlerTests
{
    private readonly IFieldGroupRepository _repository = Substitute.For<IFieldGroupRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly ICustomFieldsUnitOfWork _unitOfWork = Substitute.For<ICustomFieldsUnitOfWork>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly ReorderFieldGroupsCommandHandler _handler;

    public ReorderFieldGroupsCommandHandlerTests()
    {
        _handler = new ReorderFieldGroupsCommandHandler(_repository, _idEncryption, _unitOfWork, _currentUser, _l);
    }

    [Fact]
    public async Task Handle_ShouldApplyEveryItemsNewSortOrder_WhenAllValid()
    {
        var tenantId = Guid.NewGuid();
        var group1 = new FieldGroup { Id = Guid.NewGuid(), TenantId = tenantId, EntityTypeKey = "party.person", SortOrder = 0 };
        var group2 = new FieldGroup { Id = Guid.NewGuid(), TenantId = tenantId, EntityTypeKey = "party.person", SortOrder = 1 };

        _idEncryption.TryDecrypt("enc-1").Returns(group1.Id);
        _idEncryption.TryDecrypt("enc-2").Returns(group2.Id);
        _repository.GetByIdAsync(group1.Id, Arg.Any<CancellationToken>()).Returns(group1);
        _repository.GetByIdAsync(group2.Id, Arg.Any<CancellationToken>()).Returns(group2);
        _currentUser.TenantId.Returns(tenantId);

        var command = new ReorderFieldGroupsCommand(new List<FieldGroupReorderItem>
        {
            new("enc-1", 5),
            new("enc-2", 10),
        });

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
        var group = new FieldGroup { Id = Guid.NewGuid(), TenantId = tenantId, EntityTypeKey = "party.person", SortOrder = 0 };

        _idEncryption.TryDecrypt("enc-1").Returns(group.Id);
        _repository.GetByIdAsync(group.Id, Arg.Any<CancellationToken>()).Returns(group);
        _currentUser.TenantId.Returns(tenantId);

        var command = new ReorderFieldGroupsCommand(new List<FieldGroupReorderItem> { new("enc-1", 7) });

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
        var ownGroup = new FieldGroup { Id = Guid.NewGuid(), TenantId = tenantId, EntityTypeKey = "party.person", SortOrder = 0 };
        var foreignGroup = new FieldGroup { Id = Guid.NewGuid(), TenantId = otherTenantId, EntityTypeKey = "party.person", SortOrder = 0 };

        _idEncryption.TryDecrypt("enc-own").Returns(ownGroup.Id);
        _idEncryption.TryDecrypt("enc-foreign").Returns(foreignGroup.Id);
        _repository.GetByIdAsync(ownGroup.Id, Arg.Any<CancellationToken>()).Returns(ownGroup);
        _repository.GetByIdAsync(foreignGroup.Id, Arg.Any<CancellationToken>()).Returns(foreignGroup);
        _currentUser.TenantId.Returns(tenantId);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var command = new ReorderFieldGroupsCommand(new List<FieldGroupReorderItem>
        {
            new("enc-own", 5),
            new("enc-foreign", 10),
        });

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
        var command = new ReorderFieldGroupsCommand(new List<FieldGroupReorderItem> { new("bad-id", 1) });
        _idEncryption.TryDecrypt("bad-id").Returns((Guid?)null);

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
