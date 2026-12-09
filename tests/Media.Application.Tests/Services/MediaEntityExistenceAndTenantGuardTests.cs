using System.Linq.Expressions;
using AstraFlow.Assertions;
using AstraFlow.Mapper;
using AstraFlow.Testing;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Media.Application.Queries;
using Media.Application.Services;
using Media.Domain.Entities;
using Media.Domain.Interfaces;
using NSubstitute;

namespace Media.Application.Tests.Services;

/// <summary>
/// ORG-NART-08 regression tests proving <see cref="MediaEntityExistenceChecker"/> and
/// <see cref="GetMediasQueryHandler"/> enforce strict tenant boundaries and lazy
/// <see cref="IEntityReadAuthorizer"/> owner authorization without creating a DI cycle.
/// </summary>
public sealed class MediaEntityExistenceAndTenantGuardTests
{
    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _allowedOwnerId = Guid.NewGuid();
    private readonly Guid _deniedOwnerId = Guid.NewGuid();

    private readonly IMediasRepository _medias = Substitute.For<IMediasRepository>();
    private readonly IRepository<MediaFile, Guid> _files = Substitute.For<
        IRepository<MediaFile, Guid>
    >();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IEntityReadAuthorizer _authorizer = Substitute.For<IEntityReadAuthorizer>();

    public MediaEntityExistenceAndTenantGuardTests()
    {
        _currentUser.IsAuthenticated.Returns(true);
        _currentUser.TenantId.Returns(_tenantId);
        _currentUser.EffectiveTenantId.Returns(_tenantId);
        _currentUser.CanAccessTenant(_tenantId).Returns(true);
        _authorizer
            .CanReadAsync("academy.athlete", _allowedOwnerId, Arg.Any<CancellationToken>())
            .Returns(true);
        _authorizer
            .CanReadAsync("academy.athlete", _deniedOwnerId, Arg.Any<CancellationToken>())
            .Returns(false);
    }

    [Fact]
    public async Task MediaChecker_ShouldRefuseForeignPartialOwnerSelfRefMissingAuthorizerAndDeniedOwner()
    {
        var sp = Substitute.For<IServiceProvider>();
        sp.GetService(typeof(IEntityReadAuthorizer)).Returns(_authorizer);

        var ownedAllowedFile = new MediaFile
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            StoragePath = "a.pdf",
            PublicUrl = "/a.pdf",
            OwnerEntityTypeKey = "academy.athlete",
            OwnerEntityId = _allowedOwnerId,
        };
        var ownedDeniedFile = new MediaFile
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            StoragePath = "b.pdf",
            PublicUrl = "/b.pdf",
            OwnerEntityTypeKey = "academy.athlete",
            OwnerEntityId = _deniedOwnerId,
        };
        var halfOwnerFile = new MediaFile
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            StoragePath = "c.pdf",
            PublicUrl = "/c.pdf",
            OwnerEntityTypeKey = "academy.athlete",
            OwnerEntityId = null,
        };
        var selfOwnerFile = new MediaFile
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            StoragePath = "d.pdf",
            PublicUrl = "/d.pdf",
            OwnerEntityTypeKey = "media.file",
            OwnerEntityId = _allowedOwnerId,
        };
        var foreignFile = new MediaFile
        {
            Id = Guid.NewGuid(),
            TenantId = Guid.NewGuid(),
            StoragePath = "e.pdf",
            PublicUrl = "/e.pdf",
        };

        _files
            .GetByIdAsync(ownedAllowedFile.Id, Arg.Any<CancellationToken>())
            .Returns(ownedAllowedFile);
        _files
            .GetByIdAsync(ownedDeniedFile.Id, Arg.Any<CancellationToken>())
            .Returns(ownedDeniedFile);
        _files.GetByIdAsync(halfOwnerFile.Id, Arg.Any<CancellationToken>()).Returns(halfOwnerFile);
        _files.GetByIdAsync(selfOwnerFile.Id, Arg.Any<CancellationToken>()).Returns(selfOwnerFile);
        _files.GetByIdAsync(foreignFile.Id, Arg.Any<CancellationToken>()).Returns(foreignFile);
        _files
            .FindAsync(Arg.Any<Expression<Func<MediaFile, bool>>>(), Arg.Any<CancellationToken>())
            .Returns([
                ownedAllowedFile,
                ownedDeniedFile,
                halfOwnerFile,
                selfOwnerFile,
                foreignFile,
            ]);

        var failClosedNullSp = new MediaEntityExistenceChecker(_medias, _files, _currentUser, null);
        (
            await failClosedNullSp.ExistsAsync(
                "media.file",
                ownedAllowedFile.Id,
                _tenantId,
                CancellationToken.None
            )
        )
            .Should()
            .BeFalse();

        var checker = new MediaEntityExistenceChecker(_medias, _files, _currentUser, sp);
        (
            await checker.ExistsAsync(
                "media.file",
                ownedAllowedFile.Id,
                _tenantId,
                CancellationToken.None
            )
        )
            .Should()
            .BeTrue();
        (
            await checker.ExistsAsync(
                "media.file",
                ownedDeniedFile.Id,
                _tenantId,
                CancellationToken.None
            )
        )
            .Should()
            .BeFalse();
        (
            await checker.ExistsAsync(
                "media.file",
                halfOwnerFile.Id,
                _tenantId,
                CancellationToken.None
            )
        )
            .Should()
            .BeFalse();
        (
            await checker.ExistsAsync(
                "media.file",
                selfOwnerFile.Id,
                _tenantId,
                CancellationToken.None
            )
        )
            .Should()
            .BeFalse();
        (await checker.ExistsAsync("media.file", foreignFile.Id, _tenantId, CancellationToken.None))
            .Should()
            .BeFalse();

        var batch = await checker.ExistsBatchAsync(
            "media.file",
            [ownedAllowedFile.Id, ownedDeniedFile.Id, halfOwnerFile.Id, foreignFile.Id],
            _tenantId,
            CancellationToken.None
        );
        batch.Should().BeEquivalentTo([ownedAllowedFile.Id]);
    }

    [Fact]
    public async Task GetMedias_ShouldFailClosedWhenTenantContextMissing_AndFilterForeignTenantRows()
    {
        var ids = new SecureIdMapper(new TestSecureIdCodec());
        var unauthHandler = new GetMediasQueryHandler(_medias, ids, currentUser: null);
        var unauthResult = await unauthHandler.Handle(
            new GetMediasQuery(1, 20),
            CancellationToken.None
        );
        unauthResult.IsSuccess.Should().BeFalse();
        unauthResult.Error.Code.Should().Be(ErrorCodes.NotAuthenticated);

        var ownMedia = new Medias
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            Name = "Club Logo",
        };
        var foreignMedia = new Medias
        {
            Id = Guid.NewGuid(),
            TenantId = Guid.NewGuid(),
            Name = "Other Logo",
        };
        _medias
            .GetPagedAsync(1, 20, null, Arg.Any<CancellationToken>())
            .Returns(((IReadOnlyList<Medias>)[ownMedia, foreignMedia], 2));

        var scopedHandler = new GetMediasQueryHandler(_medias, ids, _currentUser);
        var result = await scopedHandler.Handle(new GetMediasQuery(1, 20), CancellationToken.None);
        result.IsSuccess.Should().BeTrue();
        var item = Assert.Single(result.Value.Items);
        item.Name.Should().Be("Club Logo");
        result.Value.TotalCount.Should().Be(1);
    }
}
