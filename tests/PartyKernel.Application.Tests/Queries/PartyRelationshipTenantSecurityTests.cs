using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using NSubstitute;
using PartyKernel.Application.Abstractions;
using PartyKernel.Application.Commands;
using PartyKernel.Application.Queries;
using PartyKernel.Domain.Entities;
using PartyKernel.Domain.Interfaces;

namespace PartyKernel.Application.Tests.Queries;

using Relationship = PartyKernel.Domain.Entities.PartyRelationship;

public sealed class PartyRelationshipTenantSecurityTests
{
    [Fact]
    public async Task List_RequiresTenantAndPassesTenantToRepository()
    {
        var repository = Substitute.For<IPartyRelationshipRepository>();
        var mapper = Substitute.For<IMapper>();
        var currentUser = Substitute.For<ICurrentUser>();
        var tenantId = Guid.NewGuid();
        currentUser.TenantId.Returns(tenantId);
        repository
            .GetPagedAsync(tenantId, 1, 20, null, Arg.Any<CancellationToken>())
            .Returns(((IReadOnlyList<Relationship>)Array.Empty<Relationship>(), 0));
        mapper
            .Map<List<PartyKernel.Application.DTOs.PartyRelationshipListResponse>>(
                Arg.Any<IReadOnlyList<Relationship>>()
            )
            .Returns([]);

        var handler = new GetPartyRelationshipsQueryHandler(repository, mapper, currentUser);
        var result = await handler.Handle(
            new GetPartyRelationshipsQuery(1, 20, null),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        await repository
            .Received(1)
            .GetPagedAsync(tenantId, 1, 20, null, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task List_WithoutTenantFailsBeforeRepositoryQuery()
    {
        var repository = Substitute.For<IPartyRelationshipRepository>();
        var currentUser = Substitute.For<ICurrentUser>();
        var handler = new GetPartyRelationshipsQueryHandler(
            repository,
            Substitute.For<IMapper>(),
            currentUser
        );

        var result = await handler.Handle(
            new GetPartyRelationshipsQuery(1, 20, null),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotAuthenticated);
        await repository
            .DidNotReceive()
            .GetPagedAsync(
                Arg.Any<Guid>(),
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Read_HidesCrossTenantRelationshipAsNotFound()
    {
        var repository = Substitute.For<IPartyRelationshipRepository>();
        var currentUser = UserWithTenant(Guid.NewGuid());
        var tokenId = Guid.NewGuid();
        repository
            .GetByIdAsync(tokenId, Arg.Any<CancellationToken>())
            .Returns(new Relationship { Id = tokenId, TenantId = Guid.NewGuid() });
        var localizer = Substitute.For<ILocalizer>();
        localizer.NotFound(Arg.Any<string>()).Returns("Not found");
        var handler = new GetPartyRelationshipByIdQueryHandler(
            repository,
            currentUser,
            Substitute.For<IMapper>(),
            localizer
        );

        var result = await handler.Handle(
            new GetPartyRelationshipByIdQuery(tokenId),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
    }

    [Fact]
    public async Task Update_HidesCrossTenantRelationshipAndDoesNotSave()
    {
        var repository = Substitute.For<IPartyRelationshipRepository>();
        var userTenant = Guid.NewGuid();
        var id = Guid.NewGuid();
        repository
            .GetByIdAsync(id, Arg.Any<CancellationToken>())
            .Returns(new Relationship { Id = id, TenantId = Guid.NewGuid() });
        var unitOfWork = Substitute.For<IPartyKernelUnitOfWork>();
        var localizer = Substitute.For<ILocalizer>();
        localizer.NotFound(Arg.Any<string>()).Returns("Not found");
        var handler = new UpdatePartyRelationshipCommandHandler(
            repository,
            Substitute.For<IPartyRepository>(),
            unitOfWork,
            localizer,
            UserWithTenant(userTenant)
        );
        var request = new UpdatePartyRelationshipCommand(
            id,
            Guid.NewGuid(),
            Guid.NewGuid(),
            PartyKernel.Domain.Enums.PartyRelationshipType.Guardian,
            DateTime.UtcNow,
            null
        );

        var result = await handler.Handle(request, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Delete_HidesCrossTenantRelationshipAndDoesNotMutate()
    {
        var repository = Substitute.For<IPartyRelationshipRepository>();
        var id = Guid.NewGuid();
        repository
            .GetByIdAsync(id, Arg.Any<CancellationToken>())
            .Returns(new Relationship { Id = id, TenantId = Guid.NewGuid() });
        var unitOfWork = Substitute.For<IPartyKernelUnitOfWork>();
        var localizer = Substitute.For<ILocalizer>();
        localizer.NotFound(Arg.Any<string>()).Returns("Not found");
        var handler = new DeletePartyRelationshipCommandHandler(
            repository,
            unitOfWork,
            localizer,
            UserWithTenant(Guid.NewGuid())
        );

        var result = await handler.Handle(
            new DeletePartyRelationshipCommand(id),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        repository.DidNotReceive().Delete(Arg.Any<Relationship>());
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    private static ICurrentUser UserWithTenant(Guid tenantId)
    {
        var user = Substitute.For<ICurrentUser>();
        user.TenantId.Returns(tenantId);
        return user;
    }
}
