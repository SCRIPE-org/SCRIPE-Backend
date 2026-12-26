using AstraFlow.Mapper;
using Contacts.Application.Abstractions;
using Contacts.Application.Commands;
using Contacts.Application.Queries;
using Contacts.Domain.Entities;
using Contacts.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using NSubstitute;

namespace Contacts.Application.Tests.Queries;

using Relationship = Contacts.Domain.Entities.ContactRelationship;

public sealed class ContactRelationshipTenantSecurityTests
{
    [Fact]
    public async Task List_RequiresTenantAndPassesTenantToRepository()
    {
        var repository = Substitute.For<IContactRelationshipRepository>();
        var ids = new SecureIdMapper(new TestSecureIdCodec());
        var currentUser = Substitute.For<ICurrentUser>();
        var tenantId = Guid.NewGuid();
        currentUser.TenantId.Returns(tenantId);
        repository
            .GetPagedAsync(tenantId, 1, 20, null, Arg.Any<CancellationToken>())
            .Returns(((IReadOnlyList<Relationship>)Array.Empty<Relationship>(), 0));

        var handler = new GetContactRelationshipsQueryHandler(repository, ids, currentUser);
        var result = await handler.Handle(
            new GetContactRelationshipsQuery(1, 20, null),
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
        var repository = Substitute.For<IContactRelationshipRepository>();
        var currentUser = Substitute.For<ICurrentUser>();
        var handler = new GetContactRelationshipsQueryHandler(
            repository,
            new SecureIdMapper(new TestSecureIdCodec()),
            currentUser
        );

        var result = await handler.Handle(
            new GetContactRelationshipsQuery(1, 20, null),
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
        var repository = Substitute.For<IContactRelationshipRepository>();
        var currentUser = UserWithTenant(Guid.NewGuid());
        var tokenId = Guid.NewGuid();
        repository
            .GetByIdAsync(tokenId, Arg.Any<CancellationToken>())
            .Returns(new Relationship { Id = tokenId, TenantId = Guid.NewGuid() });
        var localizer = Substitute.For<ILocalizer>();
        localizer.NotFound(Arg.Any<string>()).Returns("Not found");
        var handler = new GetContactRelationshipByIdQueryHandler(
            repository,
            currentUser,
            new SecureIdMapper(new TestSecureIdCodec()),
            localizer
        );

        var result = await handler.Handle(
            new GetContactRelationshipByIdQuery(tokenId),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
    }

    [Fact]
    public async Task Update_HidesCrossTenantRelationshipAndDoesNotSave()
    {
        var repository = Substitute.For<IContactRelationshipRepository>();
        var userTenant = Guid.NewGuid();
        var id = Guid.NewGuid();
        repository
            .GetByIdAsync(id, Arg.Any<CancellationToken>())
            .Returns(new Relationship { Id = id, TenantId = Guid.NewGuid() });
        var unitOfWork = Substitute.For<IContactsUnitOfWork>();
        var localizer = Substitute.For<ILocalizer>();
        localizer.NotFound(Arg.Any<string>()).Returns("Not found");
        var handler = new UpdateContactRelationshipCommandHandler(
            repository,
            Substitute.For<IContactRepository>(),
            unitOfWork,
            localizer,
            UserWithTenant(userTenant)
        );
        var request = new UpdateContactRelationshipCommand(
            id,
            Guid.NewGuid(),
            Guid.NewGuid(),
            Contacts.Domain.Enums.ContactRelationshipType.Guardian,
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
        var repository = Substitute.For<IContactRelationshipRepository>();
        var id = Guid.NewGuid();
        repository
            .GetByIdAsync(id, Arg.Any<CancellationToken>())
            .Returns(new Relationship { Id = id, TenantId = Guid.NewGuid() });
        var unitOfWork = Substitute.For<IContactsUnitOfWork>();
        var localizer = Substitute.For<ILocalizer>();
        localizer.NotFound(Arg.Any<string>()).Returns("Not found");
        var handler = new DeleteContactRelationshipCommandHandler(
            repository,
            unitOfWork,
            localizer,
            UserWithTenant(Guid.NewGuid())
        );

        var result = await handler.Handle(
            new DeleteContactRelationshipCommand(id),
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
