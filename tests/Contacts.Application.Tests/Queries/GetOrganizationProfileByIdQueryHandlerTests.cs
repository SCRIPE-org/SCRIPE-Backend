using AstraFlow.Assertions;
using AstraFlow.Mapper;
using Contacts.Application.DTOs;
using Contacts.Application.Mapping;
using Contacts.Application.Queries;
using Contacts.Domain.Entities;
using Contacts.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using NSubstitute;

namespace Contacts.Application.Tests.Queries;

using Entity = Contacts.Domain.Entities.OrganizationProfile;

public sealed class GetOrganizationProfileByIdQueryHandlerTests
{
    private readonly IOrganizationProfileRepository _repository =
        Substitute.For<IOrganizationProfileRepository>();
    private readonly SecureIdMapper _ids = new(new TestSecureIdCodec());
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly GetOrganizationProfileByIdQueryHandler _handler;

    public GetOrganizationProfileByIdQueryHandlerTests()
    {
        _handler = new GetOrganizationProfileByIdQueryHandler(_repository, _ids, _l);
    }

    [Fact]
    public async Task Handle_ShouldReturnResponse_WhenEntityExists()
    {
        var query = new GetOrganizationProfileByIdQuery(Guid.NewGuid());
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
    public async Task Handle_ShouldReturnNotFound_WhenIdIsInvalid()
    {
        var query = new GetOrganizationProfileByIdQuery(Guid.Empty);

        var result = await _handler.Handle(query, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenEntityDoesNotExist()
    {
        var query = new GetOrganizationProfileByIdQuery(Guid.NewGuid());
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
