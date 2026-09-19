using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mapper;
using AwesomeAssertions;
using NSubstitute;
using PartyKernel.Application.Queries;
using PartyKernel.Application.DTOs;
using PartyKernel.Domain.Entities;
using PartyKernel.Domain.Enums;
using PartyKernel.Domain.Interfaces;

namespace PartyKernel.Application.Tests.Queries;

using Entity = PartyKernel.Domain.Entities.ContactPoint;

public sealed class GetContactPointByIdQueryHandlerTests
{
    private readonly IContactPointRepository _repository = Substitute.For<IContactPointRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IMapper _mapper = Substitute.For<IMapper>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly GetContactPointByIdQueryHandler _handler;

    public GetContactPointByIdQueryHandlerTests()
    {
        _handler = new GetContactPointByIdQueryHandler(_repository, _idEncryption, _mapper, _l);
    }

    [Fact]
    public async Task Handle_ShouldReturnResponse_WhenEntityExists()
    {
        var query = new GetContactPointByIdQuery("encrypted-id");
        var decryptedGuid = Guid.NewGuid();
        var partyId = Guid.NewGuid();
        var existingEntity = new Entity
        {
            Id = decryptedGuid,
            PartyId = partyId,
            Type = ContactPointType.Email,
            Value = "layla.haddad@sahara-sports.eg",
            IsPrimary = true
        };
        var expectedResponse = new ContactPointResponse(query.Id, partyId, "Email", "layla.haddad@sahara-sports.eg", true, DateTime.UtcNow, null);

        _idEncryption.TryDecrypt(query.Id).Returns(decryptedGuid);
        _repository.GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>()).Returns(existingEntity);
        _mapper.Map<ContactPointResponse>(existingEntity).Returns(expectedResponse);

        var result = await _handler.Handle(query, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(expectedResponse);
    }

    [Fact]
    public async Task Handle_ShouldReturnInvalidId_WhenIdIsInvalid()
    {
        var query = new GetContactPointByIdQuery("invalid-id");
        _idEncryption.TryDecrypt(query.Id).Returns(Guid.Empty);

        var result = await _handler.Handle(query, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenEntityDoesNotExist()
    {
        var query = new GetContactPointByIdQuery("encrypted-id");
        var decryptedGuid = Guid.NewGuid();

        _idEncryption.TryDecrypt(query.Id).Returns(decryptedGuid);
        _repository.GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>()).Returns((Entity?)null);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var result = await _handler.Handle(query, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
    }
}
