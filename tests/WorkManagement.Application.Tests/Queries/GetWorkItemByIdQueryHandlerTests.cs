using AstraFlow.Assertions;
using AstraFlow.Mapper;
using AstraFlow.Testing;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using NSubstitute;
using WorkManagement.Application.DTOs;
using WorkManagement.Application.Queries;
using WorkManagement.Domain.Entities;
using WorkManagement.Domain.Interfaces;

namespace WorkManagement.Application.Tests.Queries;

using Entity = WorkManagement.Domain.Entities.WorkItem;

public sealed class GetWorkItemByIdQueryHandlerTests
{
    private readonly IWorkItemRepository _repository = Substitute.For<IWorkItemRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly TestSecureIdCodec _codec = new();
    private readonly SecureIdMapper _ids;
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly GetWorkItemByIdQueryHandler _handler;

    public GetWorkItemByIdQueryHandlerTests()
    {
        _ids = new SecureIdMapper(_codec);
        _handler = new GetWorkItemByIdQueryHandler(_repository, _idEncryption, _ids, _l);
    }

    [Fact]
    public async Task Handle_ShouldReturnResponse_WhenEntityExists()
    {
        // Arrange
        var decryptedGuid = Guid.NewGuid();
        var query = new GetWorkItemByIdQuery(_codec.Encrypt(decryptedGuid));
        var existingEntity = new Entity { Id = decryptedGuid, Title = "Task" };
        var expectedResponse = new WorkItemResponse(
            _ids.Encrypt(decryptedGuid),
            "Task",
            null,
            WorkManagement.Domain.Enums.WorkItemStatus.Todo,
            WorkManagement.Domain.Enums.WorkItemPriority.Normal,
            null,
            null,
            null,
            null,
            null,
            true,
            existingEntity.CreatedAt,
            null
        );

        _idEncryption.TryDecrypt(query.Id).Returns(decryptedGuid);
        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns(existingEntity);
        // Act
        var result = await _handler.Handle(query, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeEquivalentTo(expectedResponse);
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenIdIsInvalid()
    {
        // Arrange
        var query = new GetWorkItemByIdQuery("invalid-id");
        _idEncryption.TryDecrypt(query.Id).Returns(Guid.Empty);

        // Act
        var result = await _handler.Handle(query, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenEntityDoesNotExist()
    {
        // Arrange
        var query = new GetWorkItemByIdQuery("encrypted-id");
        var decryptedGuid = Guid.NewGuid();

        _idEncryption.TryDecrypt(query.Id).Returns(decryptedGuid);
        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns((Entity?)null);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        // Act
        var result = await _handler.Handle(query, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
    }
}
