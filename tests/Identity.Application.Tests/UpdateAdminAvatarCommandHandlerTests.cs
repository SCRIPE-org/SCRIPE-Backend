using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using AwesomeAssertions;
using Core.Application.Abstractions;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Auth;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using NSubstitute;
using Xunit;

namespace Identity.Application.Tests;

/// <summary>
/// UpdateAdminAvatarCommandHandler processes and saves the avatar via
/// IImageService but — before this handler was wired up — never told the
/// Media module about it, so CanAccessFileQuery had no MediaFile row to find
/// and the session-based download flow 404'd for every admin avatar
/// (F-100/Gap 1). It now registers the saved file through IMediaFileRegistrar.
/// Unlike a tenant branding logo, an avatar is not meant to be anonymously or
/// cross-tenant visible, so it is registered scoped to the admin's own
/// TenantId (which may itself be null for a tenant-less global admin — that
/// mirrors the admin's own scoping, not a "make this public" decision).
/// </summary>
public sealed class UpdateAdminAvatarCommandHandlerTests
{
    private readonly IAdminRepository _adminRepository = Substitute.For<IAdminRepository>();
    private readonly IImageService _imageService = Substitute.For<IImageService>();
    private readonly IIdentityUnitOfWork _unitOfWork = Substitute.For<IIdentityUnitOfWork>();
    private readonly IAuditService _auditService = Substitute.For<IAuditService>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly IMediaFileRegistrar _mediaFileRegistrar =
        Substitute.For<IMediaFileRegistrar>();
    private readonly UpdateAdminAvatarCommandHandler _handler;

    public UpdateAdminAvatarCommandHandlerTests()
    {
        _handler = new UpdateAdminAvatarCommandHandler(
            _adminRepository,
            _imageService,
            _unitOfWork,
            _auditService,
            _localizer,
            _mediaFileRegistrar
        );
    }

    [Fact]
    public async Task Handle_RegistersTheSavedAvatar_ScopedToTheAdminsOwnTenant()
    {
        // Arrange
        var adminId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var admin = new Admin
        {
            Id = adminId,
            Username = "jdoe",
            TenantId = tenantId,
        };
        _adminRepository.GetByIdAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);

        const string imageUrl = "/api/files/profile-images/jdoe.webp?v=1735689600";
        _imageService
            .ProcessAndSaveAsync(
                Arg.Any<Stream>(),
                "avatar.png",
                "jdoe",
                "profile-image",
                256,
                2 * 1024 * 1024,
                Arg.Any<CancellationToken>()
            )
            .Returns(imageUrl);

        MediaFileRegistration? captured = null;
        await _mediaFileRegistrar.RegisterAsync(
            Arg.Do<MediaFileRegistration>(r => captured = r),
            Arg.Any<CancellationToken>()
        );

        var command = new UpdateAdminAvatarCommand(
            adminId,
            new MemoryStream(new byte[] { 1, 2, 3 }),
            "avatar.png"
        );

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        admin.ProfileImageUrl.Should().Be(imageUrl);

        captured
            .Should()
            .NotBeNull("the saved avatar must be registered so CanAccessFileQuery can find it");
        captured!
            .PublicUrl.Should()
            .Be(
                imageUrl,
                "including the '?v=' cache-buster — that is exactly "
                    + "what's stored on the admin record and what a caller will pass back as FilePath"
            );
        captured
            .TenantId.Should()
            .Be(
                tenantId,
                "an avatar is never anonymously/cross-tenant visible, "
                    + "unlike a tenant branding logo — it must stay scoped to the admin's own tenant"
            );
    }

    [Fact]
    public async Task Handle_RegistersWithNullTenantId_WhenTheAdminHasNoTenant()
    {
        // Arrange — a tenant-less global/system admin uploading their own avatar.
        var adminId = Guid.NewGuid();
        var admin = new Admin
        {
            Id = adminId,
            Username = "root",
            TenantId = null,
        };
        _adminRepository.GetByIdAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);

        const string imageUrl = "/api/files/profile-images/root.webp?v=1735689600";
        _imageService
            .ProcessAndSaveAsync(
                Arg.Any<Stream>(),
                "avatar.png",
                "root",
                "profile-image",
                256,
                2 * 1024 * 1024,
                Arg.Any<CancellationToken>()
            )
            .Returns(imageUrl);

        MediaFileRegistration? captured = null;
        await _mediaFileRegistrar.RegisterAsync(
            Arg.Do<MediaFileRegistration>(r => captured = r),
            Arg.Any<CancellationToken>()
        );

        var command = new UpdateAdminAvatarCommand(
            adminId,
            new MemoryStream(new byte[] { 1, 2, 3 }),
            "avatar.png"
        );

        // Act
        await _handler.Handle(command, CancellationToken.None);

        // Assert
        captured.Should().NotBeNull();
        captured!.TenantId.Should().BeNull();
    }
}
