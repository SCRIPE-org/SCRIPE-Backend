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

using Entity = Hrms.Domain.Entities.StaffMember;

public sealed class GetStaffMemberByIdQueryHandlerTests
{
    private readonly IStaffMemberRepository _repository = Substitute.For<IStaffMemberRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IMapper _mapper = Substitute.For<IMapper>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly GetStaffMemberByIdQueryHandler _handler;

    public GetStaffMemberByIdQueryHandlerTests()
    {
        _handler = new GetStaffMemberByIdQueryHandler(_repository, _idEncryption, _mapper, _l);
    }

    [Fact]
    public async Task Handle_ShouldReturnResponse_WhenEntityExists()
    {
        // Arrange
        var id = Guid.NewGuid();
        var existing = new Entity
        {
            Id = id,
            FirstName = "Layla",
            LastName = "Haddad",
        };
        var response = new StaffMemberResponse(
            "enc-id",
            "usr_123",
            "Layla",
            "Haddad",
            "layla.haddad@academy.eg",
            "Head Coach",
            true,
            DateTime.UtcNow,
            null
        );

        _idEncryption.TryDecrypt("enc-id").Returns(id);
        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(existing);
        _mapper.Map<StaffMemberResponse>(existing).Returns(response);

        var query = new GetStaffMemberByIdQuery("enc-id");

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

        var query = new GetStaffMemberByIdQuery("bad");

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

        var query = new GetStaffMemberByIdQuery("enc-id");

        // Act
        var result = await _handler.Handle(query, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
    }
}
