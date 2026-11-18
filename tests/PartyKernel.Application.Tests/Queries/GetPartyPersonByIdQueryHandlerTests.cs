using AstraFlow.Mapper;
using AstraFlow.Assertions;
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

using Entity = PartyKernel.Domain.Entities.PartyPerson;

public sealed class GetPartyPersonByIdQueryHandlerTests
{
    private readonly IPartyPersonRepository _repository = Substitute.For<IPartyPersonRepository>();
    private readonly SecureIdMapper _ids = new(new TestSecureIdCodec());
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly GetPartyPersonByIdQueryHandler _handler;

    public GetPartyPersonByIdQueryHandlerTests()
    {
        _handler = new GetPartyPersonByIdQueryHandler(_repository, _ids, _l);
    }

    [Fact]
    public async Task Handle_ShouldReturnResponse_WhenEntityExists()
    {
        var query = new GetPartyPersonByIdQuery(Guid.NewGuid());
        var decryptedGuid = query.Id;
        var existingEntity = new Entity { Id = decryptedGuid };
        var expectedResponse = existingEntity.ToResponse(_ids);

        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns(existingEntity);

        var result = await _handler.Handle(query, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(expectedResponse);
    }

    [Fact]
    public async Task Handle_ShouldReturnInvalidId_WhenIdIsInvalid()
    {
        var query = new GetPartyPersonByIdQuery(Guid.Empty);

        var result = await _handler.Handle(query, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenEntityDoesNotExist()
    {
        var query = new GetPartyPersonByIdQuery(Guid.NewGuid());
        var decryptedGuid = query.Id;

        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns((Entity?)null);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var result = await _handler.Handle(query, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
    }
}
