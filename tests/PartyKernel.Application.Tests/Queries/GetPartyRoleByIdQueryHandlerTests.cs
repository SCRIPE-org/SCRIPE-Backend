using AstraFlow.Mapper;
using AwesomeAssertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using NSubstitute;
using PartyKernel.Application.DTOs;
using PartyKernel.Application.Queries;
using PartyKernel.Domain.Entities;
using PartyKernel.Domain.Enums;
using PartyKernel.Domain.Interfaces;

namespace PartyKernel.Application.Tests.Queries;

using Entity = PartyKernel.Domain.Entities.PartyRole;

public sealed class GetPartyRoleByIdQueryHandlerTests
{
    private readonly IPartyRoleRepository _repository = Substitute.For<IPartyRoleRepository>();
    private readonly IMapper _mapper = Substitute.For<IMapper>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly GetPartyRoleByIdQueryHandler _handler;

    public GetPartyRoleByIdQueryHandlerTests()
    {
        _handler = new GetPartyRoleByIdQueryHandler(_repository, _mapper, _l);
    }

    [Fact]
    public async Task Handle_ShouldReturnResponse_WhenEntityExists()
    {
        var decryptedGuid = Guid.NewGuid();
        var query = new GetPartyRoleByIdQuery(decryptedGuid);
        var existingEntity = new Entity { Id = decryptedGuid };
        var expectedResponse = new PartyRoleResponse(
            "encrypted-id",
            "encrypted-party-id",
            "Payer",
            DateTime.UtcNow,
            null,
            DateTime.UtcNow,
            null
        );

        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns(existingEntity);
        _mapper.Map<PartyRoleResponse>(existingEntity).Returns(expectedResponse);

        var result = await _handler.Handle(query, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(expectedResponse);
    }

    [Fact]
    public async Task Handle_ShouldReturnInvalidId_WhenIdIsInvalid()
    {
        var query = new GetPartyRoleByIdQuery(Guid.Empty);

        var result = await _handler.Handle(query, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenEntityDoesNotExist()
    {
        var decryptedGuid = Guid.NewGuid();
        var query = new GetPartyRoleByIdQuery(decryptedGuid);

        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns((Entity?)null);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var result = await _handler.Handle(query, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
    }
}
