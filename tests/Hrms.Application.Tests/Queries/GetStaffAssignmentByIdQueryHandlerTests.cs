using AstraFlow.Mapper;
using AwesomeAssertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Hrms.Application.DTOs;
using Hrms.Application.Queries;
using Hrms.Domain.Entities;
using Hrms.Domain.Interfaces;
using NSubstitute;

namespace Hrms.Application.Tests.Queries;

using Entity = Hrms.Domain.Entities.StaffAssignment;

public sealed class GetStaffAssignmentByIdQueryHandlerTests
{
    private readonly IStaffAssignmentRepository _repository =
        Substitute.For<IStaffAssignmentRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IMapper _mapper = Substitute.For<IMapper>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly GetStaffAssignmentByIdQueryHandler _handler;

    public GetStaffAssignmentByIdQueryHandlerTests()
    {
        _handler = new GetStaffAssignmentByIdQueryHandler(_repository, _idEncryption, _mapper, _l);
    }

    [Fact]
    public async Task Handle_ShouldReturnResponse_WhenAssignmentExists()
    {
        // Arrange
        var id = Guid.NewGuid();
        var existing = new Entity
        {
            Id = id,
            StaffMemberId = "stf_1",
            OrganizationUnitId = "site_9",
            AssignmentType = "Primary",
            ValidFrom = new DateTime(2025, 3, 1),
            ValidTo = null,
        };
        var response = new StaffAssignmentResponse(
            "enc-id",
            "stf_1",
            "site_9",
            "Primary",
            new DateTime(2025, 3, 1),
            null,
            new DateTime(2025, 2, 20),
            null
        );

        _idEncryption.TryDecrypt("enc-id").Returns(id);
        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(existing);
        _mapper.Map<StaffAssignmentResponse>(existing).Returns(response);

        var query = new GetStaffAssignmentByIdQuery("enc-id");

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

        var query = new GetStaffAssignmentByIdQuery("bad");

        // Act
        var result = await _handler.Handle(query, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenAssignmentDoesNotExist()
    {
        // Arrange
        var id = Guid.NewGuid();
        _idEncryption.TryDecrypt("enc-id").Returns(id);
        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns((Entity?)null);
        _l.NotFound(Arg.Any<string>()).Returns("nf");

        var query = new GetStaffAssignmentByIdQuery("enc-id");

        // Act
        var result = await _handler.Handle(query, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
    }
}
