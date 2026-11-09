using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using AwesomeAssertions;
using Core.Application.Abstractions;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Tenant;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using NSubstitute;
using Xunit;

namespace Identity.Application.Tests;

/// <summary>
/// UploadTenantLogoCommandHandler saves the file via IFileService but — before
/// this handler was wired up — never told the Media module about it, so
/// CanAccessFileQuery had no MediaFile row to find and the session-based
/// download flow 404'd for every tenant logo (F-100/Gap 1). It now registers
/// the saved file through IMediaFileRegistrar.
/// </summary>
public sealed class UploadTenantLogoCommandHandlerTests
{
    private readonly ITenantRepository _tenantRepository = Substitute.For<ITenantRepository>();
    private readonly IFileService _fileService = Substitute.For<IFileService>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IIdentityUnitOfWork _unitOfWork = Substitute.For<IIdentityUnitOfWork>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly IMediaFileRegistrar _mediaFileRegistrar =
        Substitute.For<IMediaFileRegistrar>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IDataScopeService _dataScopeService = Substitute.For<IDataScopeService>();
    private readonly UploadTenantLogoCommandHandler _handler;

    public UploadTenantLogoCommandHandlerTests()
    {
        _handler = new UploadTenantLogoCommandHandler(
            _tenantRepository,
            _fileService,
            _idEncryption,
            _unitOfWork,
            _localizer,
            _mediaFileRegistrar,
            _currentUser,
            _dataScopeService
        );
    }

    [Fact]
    public async Task Handle_RegistersTheSavedLogoWithANullTenantId_SoAnonymousPreLoginVisitorsCanSeeIt()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        var tenant = new Tenant
        {
            Id = tenantId,
            Code = "../outside",
            Name = "Acme",
        };
        _idEncryption.TryDecrypt("encrypted-tenant-id").Returns(tenantId);
        _currentUser.HasPermission("tenants.update").Returns(true);
        _currentUser.CanAccessTenant(tenantId).Returns(true);
        _dataScopeService
            .GetAccessibleTenantIdsAsync("tenants.update", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Guid>?>(null));
        _tenantRepository
            .GetByIdWithSettingsAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(tenant);

        string logoUrl = $"/api/files/tenant-logos/{tenantId:N}_logo.png";
        _fileService
            .SaveFileAsync(
                Arg.Any<Stream>(),
                "logo.png",
                "tenant-logo",
                Arg.Is<string?>(name => name == $"{tenantId:N}_logo.png"),
                Arg.Any<CancellationToken>()
            )
            .Returns(logoUrl);
        _fileService.GetContentType(Arg.Any<string>()).Returns("image/png");

        MediaFileRegistration? captured = null;
        await _mediaFileRegistrar.RegisterAsync(
            Arg.Do<MediaFileRegistration>(r => captured = r),
            Arg.Any<CancellationToken>()
        );

        var command = new UploadTenantLogoCommand(
            "encrypted-tenant-id",
            new MemoryStream(new byte[] { 1, 2, 3 }),
            "logo.png",
            3
        );

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(logoUrl);
        tenant.Settings.Should().NotBeNull();
        tenant.Settings!.LogoUrl.Should().Be(logoUrl);

        captured
            .Should()
            .NotBeNull("the saved logo must be registered so CanAccessFileQuery can find it");
        captured!.PublicUrl.Should().Be(logoUrl);
        captured.FileName.Should().Be($"{tenantId:N}_logo.png");
        captured.FileName.Should().NotContain("..");
        captured
            .TenantId.Should()
            .BeNull(
                "a tenant logo is displayed on that tenant's public, unauthenticated login page by "
                    + "design — BaseDbContext's tenant filter only lets an anonymous caller (no TenantId) "
                    + "see a null-TenantId row, so this must stay null rather than tenant.Id"
            );
    }

    [Fact]
    public async Task Handle_RejectsTenantlessCallerBeforeReadingTenantOrSavingFile()
    {
        var tenantId = Guid.NewGuid();
        _idEncryption.TryDecrypt("encrypted-tenant-id").Returns(tenantId);
        _currentUser.HasPermission("tenants.update").Returns(true);
        _currentUser.CanAccessTenant(tenantId).Returns(false);

        var command = new UploadTenantLogoCommand(
            "encrypted-tenant-id",
            new MemoryStream(new byte[] { 1, 2, 3 }),
            "logo.png",
            3
        );

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        await _tenantRepository
            .DidNotReceive()
            .GetByIdWithSettingsAsync(tenantId, Arg.Any<CancellationToken>());
        await _fileService
            .DidNotReceive()
            .SaveFileAsync(
                Arg.Any<Stream>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            );
    }
}
