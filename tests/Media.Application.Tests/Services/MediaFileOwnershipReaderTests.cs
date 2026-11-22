using System;
using System.Threading;
using System.Threading.Tasks;
using Core.Application.Abstractions;
using Core.Domain.Abstractions;
using Media.Domain.Entities;
using Media.Infrastructure.Services;

namespace Media.Application.Tests.Services;

/// <summary>
/// MediaFileOwnershipReader is the Media module's adapter for the cross-module
/// IMediaFileOwnershipReader port (Core.Application.Abstractions): it is how a consumer outside
/// Media asks "who owns this file, and what is it?" before allowing a record to reference it,
/// without depending on Media.Domain or Media.Application directly. Same placement rationale as
/// MediaFileRegistrarTests — the adapter lives in Media.Infrastructure, which this test project
/// already references for exactly that reason.
///
/// These tests pin the two properties the port's contract is built on, because both are security
/// decisions rather than conveniences: that the owner pair is reported VERBATIM (so a consumer's
/// owner-pair fence sees what is actually stored, including a null pair it must refuse), and that
/// the read goes through the repository's filtered GetByIdAsync path — never a filter-ignoring
/// query — so the soft-delete predicate and the ambient tenant filter both still apply.
/// </summary>
public sealed class MediaFileOwnershipReaderTests
{
    private readonly IRepository<MediaFile, Guid> _mediaFiles = Substitute.For<
        IRepository<MediaFile, Guid>
    >();
    private readonly MediaFileOwnershipReader _reader;

    public MediaFileOwnershipReaderTests()
    {
        _reader = new MediaFileOwnershipReader(_mediaFiles);
    }

    [Fact]
    public async Task GetAsync_ReportsTheOwnerPairVerbatim_ForAFileAttachedToARecord()
    {
        // Arrange — a file uploaded against a specific record, which is the only
        // shape a consumer's owner-pair check can ever accept.
        var fileId = Guid.NewGuid();
        var ownerId = Guid.NewGuid();
        _mediaFiles
            .GetByIdAsync(fileId, Arg.Any<CancellationToken>())
            .Returns(
                new MediaFile
                {
                    Id = fileId,
                    OwnerEntityTypeKey = "hrms.staff-member",
                    OwnerEntityId = ownerId,
                    ContentType = "image/png",
                }
            );

        // Act
        var descriptor = await _reader.GetAsync(fileId, CancellationToken.None);

        // Assert
        descriptor.Should().NotBeNull();
        descriptor!.OwnerEntityTypeKey.Should().Be("hrms.staff-member");
        descriptor.OwnerEntityId.Should().Be(ownerId);
        descriptor.ContentType.Should().Be("image/png");
    }

    [Fact]
    public async Task GetAsync_ReportsANullOwnerPair_ForLibraryStyleMedia()
    {
        // A tenant-branding logo or folder asset has no owning record — and, because
        // MediaFile.TenantId is nullable, is visible to every tenant through the ambient
        // filter's "TenantId == null" disjunct. Surfacing the null pair honestly is what lets
        // the consumer refuse it: a null owner can never equal the record being edited.
        var fileId = Guid.NewGuid();
        _mediaFiles
            .GetByIdAsync(fileId, Arg.Any<CancellationToken>())
            .Returns(
                new MediaFile
                {
                    Id = fileId,
                    OwnerEntityTypeKey = null,
                    OwnerEntityId = null,
                    ContentType = "image/png",
                    TenantId = null,
                }
            );

        var descriptor = await _reader.GetAsync(fileId, CancellationToken.None);

        descriptor
            .Should()
            .NotBeNull(
                "a visible file must still be described — it is the consumer's owner-pair check that refuses it, not this reader"
            );
        descriptor!.OwnerEntityTypeKey.Should().BeNull();
        descriptor.OwnerEntityId.Should().BeNull();
    }

    [Fact]
    public async Task GetAsync_ReturnsNull_WhenTheRepositoryFindsNothing()
    {
        // The repository returns null both for a file that does not exist and for one the
        // ambient tenant filter / soft-delete predicate hides. The port's contract is that
        // those two are indistinguishable to the caller, so this method must not try to tell
        // them apart or report which it was.
        _mediaFiles
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns((MediaFile?)null);

        var descriptor = await _reader.GetAsync(Guid.NewGuid(), CancellationToken.None);

        descriptor
            .Should()
            .BeNull("the consumer must fail closed, and gets nothing to distinguish on");
    }

    [Fact]
    public async Task GetAsync_ReadsThroughTheFilteredRepositoryPath_NeverAFilterIgnoringQuery()
    {
        // The whole tenant/soft-delete enforcement for this port is inherited from
        // GetByIdAsync (which applies "!e.IsDeleted") plus MediaDbContext's ambient tenant
        // filter. Reaching for AsQueryableIgnoreFilters/AsNoTrackingIgnoreFilters would keep
        // every assertion above green while quietly widening what a caller can see, so the
        // absence of those calls is asserted rather than assumed.
        var fileId = Guid.NewGuid();
        _mediaFiles
            .GetByIdAsync(fileId, Arg.Any<CancellationToken>())
            .Returns(new MediaFile { Id = fileId, ContentType = "application/pdf" });

        await _reader.GetAsync(fileId, CancellationToken.None);

        await _mediaFiles.Received(1).GetByIdAsync(fileId, Arg.Any<CancellationToken>());
        _mediaFiles.DidNotReceive().AsQueryableIgnoreFilters();
        _mediaFiles.DidNotReceive().AsNoTrackingIgnoreFilters();
    }
}
