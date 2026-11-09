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

using Entity = PartyKernel.Domain.Entities.ContactPoint;

public sealed class GetContactPointByIdQueryHandlerTests
{
    private readonly IContactPointRepository _repository =
        Substitute.For<IContactPointRepository>();
    private readonly IMapper _mapper = Substitute.For<IMapper>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver =
        Substitute.For<IRestrictedFieldsResolver>();
    private readonly GetContactPointByIdQueryHandler _handler;

    public GetContactPointByIdQueryHandlerTests()
    {
        _currentUser.TenantId.Returns(Guid.NewGuid());
        _restrictedFieldsResolver
            .GetRestrictedFieldsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult(new HashSet<string>(StringComparer.OrdinalIgnoreCase)));
        _handler = new GetContactPointByIdQueryHandler(
            _repository,
            _mapper,
            _l,
            _currentUser,
            _restrictedFieldsResolver
        );
    }

    [Fact]
    public async Task Handle_ShouldMaskValue_WhenValueIsRestricted()
    {
        var id = Guid.NewGuid();
        var entity = new Entity
        {
            Id = id,
            PartyId = Guid.NewGuid(),
            Type = ContactPointType.Email,
            Value = "private@example.test",
        };
        _repository.GetByIdReadOnlyAsync(id, Arg.Any<CancellationToken>()).Returns(entity);
        var expected = new ContactPointResponse(
            "opaque-contact-id",
            "opaque-party-id",
            "Email",
            entity.Value,
            false,
            DateTime.UtcNow,
            null
        );
        _mapper.Map<ContactPointResponse>(entity).Returns(expected);
        _restrictedFieldsResolver
            .GetRestrictedFieldsAsync("contact-points", Arg.Any<CancellationToken>())
            .Returns(
                Task.FromResult(new HashSet<string>(["Value"], StringComparer.OrdinalIgnoreCase))
            );

        var result = await _handler.Handle(new(id), default);

        result.IsSuccess.Should().BeTrue();
        result.Value.Value.Should().BeNull();
    }

    [Fact]
    public async Task Handle_ShouldRequireTenantBeforeReading()
    {
        _currentUser.TenantId.Returns((Guid?)null);

        var result = await _handler.Handle(new(Guid.NewGuid()), default);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotAuthenticated);
        await _repository
            .DidNotReceive()
            .GetByIdReadOnlyAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnResponse_WhenEntityExists()
    {
        var decryptedGuid = Guid.NewGuid();
        var query = new GetContactPointByIdQuery(decryptedGuid);
        var partyId = Guid.NewGuid();
        var existingEntity = new Entity
        {
            Id = decryptedGuid,
            PartyId = partyId,
            Type = ContactPointType.Email,
            Value = "layla.haddad@sahara-sports.eg",
            IsPrimary = true,
        };
        var expectedResponse = new ContactPointResponse(
            "encrypted-contact-point-id",
            $"encrypted-{partyId}",
            "Email",
            "layla.haddad@sahara-sports.eg",
            true,
            DateTime.UtcNow,
            null
        );

        _repository
            .GetByIdReadOnlyAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns(existingEntity);
        _mapper.Map<ContactPointResponse>(existingEntity).Returns(expectedResponse);

        var result = await _handler.Handle(query, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(expectedResponse);
        await _repository
            .Received(1)
            .GetByIdReadOnlyAsync(decryptedGuid, Arg.Any<CancellationToken>());
        await _repository
            .DidNotReceive()
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenEntityDoesNotExist()
    {
        var decryptedGuid = Guid.NewGuid();
        var query = new GetContactPointByIdQuery(decryptedGuid);

        _repository
            .GetByIdReadOnlyAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns((Entity?)null);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var result = await _handler.Handle(query, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
    }
}
