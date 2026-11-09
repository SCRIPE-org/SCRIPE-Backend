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

using Entity = Hrms.Domain.Entities.Certification;

public sealed class GetCertificationByIdQueryHandlerTests
{
    private readonly ICertificationRepository _repository =
        Substitute.For<ICertificationRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IMapper _mapper = Substitute.For<IMapper>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly GetCertificationByIdQueryHandler _handler;

    public GetCertificationByIdQueryHandlerTests()
    {
        _handler = new GetCertificationByIdQueryHandler(_repository, _idEncryption, _mapper, _l);
    }

    [Fact]
    public async Task Handle_ShouldReturnResponse_WhenEntityExists()
    {
        // Arrange
        var id = Guid.NewGuid();
        var existing = new Entity
        {
            Id = id,
            StaffMemberId = "stf_1",
            Name = "UEFA B License",
            Issuer = "UEFA",
            IssuedOn = new DateTime(2022, 9, 10),
            ExpiresOn = new DateTime(2027, 9, 10),
        };
        var response = new CertificationResponse(
            "enc-id",
            "stf_1",
            "UEFA B License",
            "UEFA",
            new DateTime(2022, 9, 10),
            new DateTime(2027, 9, 10),
            new DateTime(2022, 9, 10),
            null
        );

        _idEncryption.TryDecrypt("enc-id").Returns(id);
        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(existing);
        _mapper.Map<CertificationResponse>(existing).Returns(response);

        var query = new GetCertificationByIdQuery("enc-id");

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
        var query = new GetCertificationByIdQuery("bad");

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

        var query = new GetCertificationByIdQuery("enc-id");

        // Act
        var result = await _handler.Handle(query, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
    }
}
