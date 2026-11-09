using System;
using System.Threading;
using System.Threading.Tasks;
using AwesomeAssertions;
using Core.Application.Abstractions;
using Core.Domain.Abstractions;
using Media.Application.Abstractions;
using Media.Domain.Entities;
using Media.Infrastructure.Services;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Xunit;

namespace Media.Application.Tests.Services;

/// <summary>
/// MediaFileRegistrar is the Media module's adapter for the cross-module
/// IMediaFileRegistrar port (Core.Application.Abstractions): it is how
/// call sites outside Media (avatar upload, tenant logo upload, email
/// image/attachment upload, the generic /uploads/image|video endpoint) make a
/// file saved via IFileService/IImageService discoverable by
/// CanAccessFileQuery/DownloadsController, without depending on Media.Domain
/// or Media.Application directly.
///
/// These tests prove the row it writes is exactly what CanAccessFileQuery's
/// own predicate (DownloadQueries.cs — `f.StoragePath == needle || f.PublicUrl
/// == needle`, needle = the requested path with backslashes normalized and a
/// leading slash trimmed) will match — i.e. that a file registered here really
/// does become findable, not just that some row gets inserted.
/// </summary>
public sealed class MediaFileRegistrarTests
{
    private readonly IRepository<MediaFile, Guid> _repository = Substitute.For<
        IRepository<MediaFile, Guid>
    >();
    private readonly IMediaUnitOfWork _unitOfWork = Substitute.For<IMediaUnitOfWork>();
    private readonly ILogger<MediaFileRegistrar> _logger = Substitute.For<
        ILogger<MediaFileRegistrar>
    >();
    private readonly MediaFileRegistrar _registrar;

    public MediaFileRegistrarTests()
    {
        _registrar = new MediaFileRegistrar(_repository, _unitOfWork, _logger);
    }

    /// <summary>
    /// Reproduces CanAccessFileQuery's own matching predicate (DownloadQueries.cs)
    /// against a captured row, so the test fails the moment either side drifts.
    /// </summary>
    private static bool MatchesCanAccessFileQuery(MediaFile file, string requestedFilePath)
    {
        var needle = requestedFilePath.Replace('\\', '/').TrimStart('/');
        return file.StoragePath == needle || file.PublicUrl == needle;
    }

    [Fact]
    public async Task RegisterAsync_WritesARowCanAccessFileQueryWouldMatch_ForATenantOwnedUpload()
    {
        // Arrange — mirrors a tenant-logo/avatar/email-upload registration.
        var tenantId = Guid.NewGuid();
        var publicUrl = "/api/files/tenant-logos/acme_logo.png";
        MediaFile? captured = null;
        await _repository.AddAsync(
            Arg.Do<MediaFile>(f => captured = f),
            Arg.Any<CancellationToken>()
        );

        var registration = new MediaFileRegistration(
            Name: "acme_logo",
            FileName: "acme_logo.png",
            ContentType: "image/png",
            Size: 2048,
            StoragePath: publicUrl,
            PublicUrl: publicUrl,
            TenantId: tenantId
        );

        // Act
        await _registrar.RegisterAsync(registration, CancellationToken.None);

        // Assert
        captured.Should().NotBeNull("RegisterAsync must persist a MediaFile row");
        captured!.TenantId.Should().Be(tenantId);
        MatchesCanAccessFileQuery(captured, publicUrl)
            .Should()
            .BeTrue(
                "a caller passing back the exact URL that SaveFileAsync returned must be found by CanAccessFileQuery"
            );
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RegisterAsync_WritesANullTenantRow_ForAGenuinelyGlobalAsset()
    {
        // Arrange — mirrors UploadTenantLogoCommandHandler: a tenant's own login-page
        // logo is registered with TenantId: null on purpose, because
        // BaseDbContext's tenant filter (`TenantId == null || TenantId ==
        // CurrentTenantId`) only admits null-TenantId rows for an anonymous
        // caller (CurrentTenantId is null pre-login) — this is what makes Gap 2's
        // anonymous branding-resolve session mint actually resolve to "true"
        // when Download() re-runs CanAccessFileQuery at redemption time.
        var publicUrl = "/api/files/tenant-logos/acme_logo.png";
        MediaFile? captured = null;
        await _repository.AddAsync(
            Arg.Do<MediaFile>(f => captured = f),
            Arg.Any<CancellationToken>()
        );

        var registration = new MediaFileRegistration(
            Name: "acme_logo",
            FileName: "acme_logo.png",
            ContentType: "image/png",
            Size: 2048,
            StoragePath: publicUrl,
            PublicUrl: publicUrl,
            TenantId: null
        );

        // Act
        await _registrar.RegisterAsync(registration, CancellationToken.None);

        // Assert
        captured.Should().NotBeNull();
        captured!.TenantId.Should().BeNull();
        MatchesCanAccessFileQuery(captured, publicUrl).Should().BeTrue();
    }

    /// <summary>
    /// P-2's owner pair, the whole reason File/Image custom fields can exist. Both columns
    /// must land on the row from the single MediaFileRegistration.Owner value: the fence in
    /// CustomFields' MediaReferenceOwnership requires the pair to BE the record being edited,
    /// and CanAccessFileQuery's P-2 branch reads the same two columns to authorize a download.
    ///
    /// Turns red on: dropping either `OwnerEntityTypeKey = registration.Owner?.EntityTypeKey`
    /// or `OwnerEntityId = registration.Owner?.EntityId` from the MediaFile initializer in
    /// MediaFileRegistrar.RegisterAsync — which is exactly the state this task found the code
    /// in (neither line present, every row's pair null, every File/Image write refused).
    /// </summary>
    [Fact]
    public async Task RegisterAsync_PersistsBothOwnerColumns_WhenTheRegistrationCarriesAnOwner()
    {
        var tenantId = Guid.NewGuid();
        var ownerId = Guid.NewGuid();
        var publicUrl = "/api/files/image/waiver.png";
        MediaFile? captured = null;
        await _repository.AddAsync(
            Arg.Do<MediaFile>(f => captured = f),
            Arg.Any<CancellationToken>()
        );

        var registration = new MediaFileRegistration(
            Name: "waiver",
            FileName: "waiver.png",
            ContentType: "image/png",
            Size: 4096,
            StoragePath: publicUrl,
            PublicUrl: publicUrl,
            TenantId: tenantId,
            Owner: new MediaFileOwner("hrms.staff-member", ownerId)
        );

        await _registrar.RegisterAsync(registration, CancellationToken.None);

        captured.Should().NotBeNull();
        captured!.OwnerEntityTypeKey.Should().Be("hrms.staff-member");
        captured.OwnerEntityId.Should().Be(ownerId);

        // The rest of the row is unaffected by carrying an owner.
        captured.TenantId.Should().Be(tenantId);
        MatchesCanAccessFileQuery(captured, publicUrl).Should().BeTrue();
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// The library-style registration every pre-P-2 caller makes — tenant branding, folder
    /// assets, the plain /uploads/image call with no owner fields. Both columns must stay
    /// NULL, because CanAccessFileQuery reads a fully-null pair as "no owning record, the
    /// tenant filter alone decides" and reads a HALF-null pair as a denial. A registrar that
    /// invented a key (say, an empty string) for an ownerless file would silently move every
    /// such file into the denied bucket.
    ///
    /// Turns red on: replacing `registration.Owner?.EntityTypeKey` with anything non-null for
    /// a null Owner — e.g. `registration.Owner?.EntityTypeKey ?? string.Empty`.
    /// </summary>
    [Fact]
    public async Task RegisterAsync_PersistsNullOwnerColumns_WhenTheRegistrationCarriesNone()
    {
        var publicUrl = "/api/files/tenant-logos/acme_logo.png";
        MediaFile? captured = null;
        await _repository.AddAsync(
            Arg.Do<MediaFile>(f => captured = f),
            Arg.Any<CancellationToken>()
        );

        var registration = new MediaFileRegistration(
            Name: "acme_logo",
            FileName: "acme_logo.png",
            ContentType: "image/png",
            Size: 2048,
            StoragePath: publicUrl,
            PublicUrl: publicUrl,
            TenantId: null
        );

        await _registrar.RegisterAsync(registration, CancellationToken.None);

        captured.Should().NotBeNull();
        captured!.OwnerEntityTypeKey.Should().BeNull();
        captured.OwnerEntityId.Should().BeNull();

        // Unchanged in every other respect — this is the shape that shipped before the pair
        // existed and it has to keep resolving through CanAccessFileQuery exactly as it did.
        captured.Name.Should().Be("acme_logo");
        captured.FileName.Should().Be("acme_logo.png");
        captured.ContentType.Should().Be("image/png");
        captured.Size.Should().Be(2048);
        captured.TenantId.Should().BeNull();
        captured.FolderId.Should().BeNull();
        MatchesCanAccessFileQuery(captured, publicUrl).Should().BeTrue();
    }

    [Fact]
    public async Task RegisterAsync_DoesNotThrow_WhenPersistingFails()
    {
        // The file save this registers already succeeded and already returned
        // its URL to the original caller — a failure writing the auxiliary ACL
        // row must never bubble up and fail that already-completed operation.
        _unitOfWork
            .SaveChangesAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromException<int>(new InvalidOperationException("db unavailable")));

        var registration = new MediaFileRegistration(
            Name: "x",
            FileName: "x.png",
            ContentType: "image/png",
            Size: 1,
            StoragePath: "/api/files/images/x.png",
            PublicUrl: "/api/files/images/x.png",
            TenantId: Guid.NewGuid()
        );

        var act = async () => await _registrar.RegisterAsync(registration, CancellationToken.None);

        await act.Should().NotThrowAsync();
    }
}
