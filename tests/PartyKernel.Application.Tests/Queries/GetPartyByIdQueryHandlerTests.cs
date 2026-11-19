using AstraFlow.Assertions;
using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using NSubstitute;
using PartyKernel.Application.DTOs;
using PartyKernel.Application.Mapping;
using PartyKernel.Application.Queries;
using PartyKernel.Domain.Entities;
using PartyKernel.Domain.Interfaces;

namespace PartyKernel.Application.Tests.Queries;

using Entity = PartyKernel.Domain.Entities.Party;

public sealed class GetPartyByIdQueryHandlerTests
{
    private readonly IPartyRepository _repository = Substitute.For<IPartyRepository>();
    private readonly SecureIdMapper _ids = new(new TestSecureIdCodec());
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly GetPartyByIdQueryHandler _handler;

    public GetPartyByIdQueryHandlerTests()
    {
        _handler = new GetPartyByIdQueryHandler(_repository, _ids, _l);
    }

    [Fact]
    public async Task Handle_ShouldReturnResponse_WhenEntityExists()
    {
        // Arrange
        var query = new GetPartyByIdQuery(Guid.NewGuid());
        var decryptedGuid = query.Id;
        var existingEntity = new Entity
        {
            Id = decryptedGuid,
            Type = PartyKernel.Domain.Enums.PartyType.Person,
            DisplayName = "Layla Haddad",
        };
        var expectedResponse = existingEntity.ToResponse(_ids);

        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns(existingEntity);

        // Act
        var result = await _handler.Handle(query, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(expectedResponse);
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenIdIsInvalid()
    {
        // Arrange
        var query = new GetPartyByIdQuery(Guid.Empty);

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
        var query = new GetPartyByIdQuery(Guid.NewGuid());
        var decryptedGuid = query.Id;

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
