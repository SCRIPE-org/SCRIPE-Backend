using AstraFlow.Mapper;
using AstraFlow.Testing;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Hrms.Application.DTOs;
using Hrms.Application.Queries;
using Hrms.Domain.Entities;
using Hrms.Domain.Interfaces;
using NSubstitute;

namespace Hrms.Application.Tests.Queries;

using Entity = Hrms.Domain.Entities.StaffAvailability;

public sealed class GetStaffAvailabilityByIdQueryHandlerTests
{
    private readonly IStaffAvailabilityRepository _repository =
        Substitute.For<IStaffAvailabilityRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly TestSecureIdCodec _codec = new();
    private readonly SecureIdMapper _ids;
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly GetStaffAvailabilityByIdQueryHandler _handler;

    public GetStaffAvailabilityByIdQueryHandlerTests()
    {
        _ids = new SecureIdMapper(_codec);
        _handler = new GetStaffAvailabilityByIdQueryHandler(
            _repository,
            _idEncryption,
            _ids,
            _l
        );
    }

    [Fact]
    public async Task Handle_ShouldReturnResponse_WhenEntityExists()
    {
        // Arrange
        var id = Guid.NewGuid();
        var createdAt = new DateTime(2024, 2, 10, 0, 0, 0, DateTimeKind.Utc);
        var existing = new Entity
        {
            Id = id,
            StaffMemberId = "stf_1",
            DayOfWeek = 1,
            StartTime = "16:00",
            EndTime = "20:00",
            IsAvailable = true,
            CreatedAt = createdAt,
        };
        var response = new StaffAvailabilityResponse(
            _ids.Encrypt(id),
            "stf_1",
            1,
            "16:00",
            "20:00",
            true,
            createdAt,
            null
        );

        _idEncryption.TryDecrypt("enc-id").Returns(id);
        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(existing);
        var query = new GetStaffAvailabilityByIdQuery("enc-id");

        // Act
        var result = await _handler.Handle(query, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(response);
    }

    [Fact]
    public async Task Handle_ShouldReturnInvalidId_WhenIdIsInvalid()
    {
        // Arrange
        _idEncryption.TryDecrypt("bad").Returns(Guid.Empty);
        var query = new GetStaffAvailabilityByIdQuery("bad");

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
        var id = Guid.NewGuid();
        _idEncryption.TryDecrypt("enc-id").Returns(id);
        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns((Entity?)null);
        _l.NotFound(Arg.Any<string>()).Returns("nf");

        var query = new GetStaffAvailabilityByIdQuery("enc-id");

        // Act
        var result = await _handler.Handle(query, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
    }
}
