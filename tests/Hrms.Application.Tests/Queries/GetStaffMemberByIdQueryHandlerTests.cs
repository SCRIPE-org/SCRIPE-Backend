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

using Entity = Hrms.Domain.Entities.StaffMember;

public sealed class GetStaffMemberByIdQueryHandlerTests
{
    private readonly IStaffMemberRepository _repository = Substitute.For<IStaffMemberRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly TestSecureIdCodec _codec = new();
    private readonly SecureIdMapper _ids;
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly GetStaffMemberByIdQueryHandler _handler;

    public GetStaffMemberByIdQueryHandlerTests()
    {
        _ids = new SecureIdMapper(_codec);
        _handler = new GetStaffMemberByIdQueryHandler(_repository, _idEncryption, _ids, _l);
    }

    [Fact]
    public async Task Handle_ShouldReturnResponse_WhenEntityExists()
    {
        // Arrange
        var id = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var createdAt = new DateTime(2024, 2, 10, 0, 0, 0, DateTimeKind.Utc);
        var existing = new Entity
        {
            Id = id,
            IdentityUserId = userId,
            FirstName = "Layla",
            LastName = "Haddad",
            Email = "layla.haddad@academy.eg",
            JobTitle = "Head Coach",
            IsActive = true,
            CreatedAt = createdAt,
        };
        var response = new StaffMemberResponse(
            _ids.Encrypt(id),
            _ids.Encrypt(userId),
            "Layla",
            "Haddad",
            "layla.haddad@academy.eg",
            "Head Coach",
            true,
            createdAt,
            null
        );

        _idEncryption.TryDecrypt("enc-id").Returns(id);
        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(existing);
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
