using AstraFlow.Mapper;
using AwesomeAssertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using NSubstitute;
using PartyKernel.Application.DTOs;
using PartyKernel.Application.Queries;
using PartyKernel.Domain.Entities;
using PartyKernel.Domain.Interfaces;

namespace PartyKernel.Application.Tests.Queries;

using Entity = PartyKernel.Domain.Entities.PartyRelationship;

public sealed class GetPartyRelationshipByIdQueryHandlerTests
{
    private readonly IPartyRelationshipRepository _repository =
        Substitute.For<IPartyRelationshipRepository>();
    private readonly IMapper _mapper = Substitute.For<IMapper>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly GetPartyRelationshipByIdQueryHandler _handler;
    private readonly Guid _tenantId = Guid.NewGuid();

    public GetPartyRelationshipByIdQueryHandlerTests()
    {
        _currentUser.TenantId.Returns(_tenantId);
        _handler = new GetPartyRelationshipByIdQueryHandler(_repository, _currentUser, _mapper, _l);
    }

    [Fact]
    public async Task Handle_ShouldReturnResponse_WhenEntityExists()
    {
        // Arrange
        var decryptedGuid = Guid.NewGuid();
        var query = new GetPartyRelationshipByIdQuery(decryptedGuid);
        var existingEntity = new Entity { Id = decryptedGuid, TenantId = _tenantId };
        var expectedResponse = new PartyRelationshipResponse(
            "encrypted-id",
            "encrypted-source-party-id",
            "encrypted-target-party-id",
            "Guardian",
            DateTime.UtcNow,
            null,
            DateTime.UtcNow,
            null
        );

        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns(existingEntity);
        _mapper.Map<PartyRelationshipResponse>(existingEntity).Returns(expectedResponse);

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
        var query = new GetPartyRelationshipByIdQuery(Guid.Empty);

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
        var decryptedGuid = Guid.NewGuid();
        var query = new GetPartyRelationshipByIdQuery(decryptedGuid);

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
