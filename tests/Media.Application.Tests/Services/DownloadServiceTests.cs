using System.Security;
using Core.Application.Abstractions;
using Core.Infrastructure.Services;
using Core.Infrastructure.Settings;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Media.Application.Tests.Services;

/// <summary>
/// DownloadService.GetFullPath (private, exercised through the public
/// GetDownloadInfoAsync/GetFileStreamAsync surface) resolves a stored/requested
/// file reference to its real path on disk. Before this fix it only ever tried a
/// single, always-broken base directory: it was built from
/// <c>IOptions&lt;FileSettings&gt;</c> bound against the top-level "FileSettings"
/// appsettings.json section, whose JSON key is "BasePath" -- <see cref="FileSettings"/>
/// has no such property, only <c>StoragePath</c>, so that value was always null and
/// every lookup silently fell back to a literal "uploads" folder resolved against the
/// process's current directory, not the real per-scheme FileHost/... locations
/// IFileService actually writes to (tenant logos, avatars, email images/attachments,
/// generic uploads), and not Media's own chunked-upload wwwroot/uploads/{tenantId}/...
/// convention either. Every one of those was therefore an unconditional 404 (or, for
/// any caller whose stored value carries a leading slash -- e.g.
/// CustomizationController's anonymous branding-session mint, which round-trips
/// <c>TenantSettings.LogoUrl</c> verbatim through the cache instead of through
/// ASP.NET Core's leading-slash-stripping route binding -- an unhandled
/// <see cref="SecurityException"/>, since <c>Path.IsPathRooted</c> treats a single
/// leading '/' as "rooted" on every platform, confirmed empirically, not assumed).
///
/// These tests wire a REAL <see cref="FileService"/> (not a mock) alongside
/// <see cref="DownloadService"/> — exactly as
/// <c>Core.Infrastructure.DependencyInjection.AddCoreInfrastructure</c> wires them
/// together in production, against an isolated temp directory standing in for
/// <see cref="IWebHostEnvironment.ContentRootPath"/>. That proves the actual
/// end-to-end resolution mechanism -- not just that some method got called.
/// </summary>
public sealed class DownloadServiceTests : IDisposable
{
    private readonly string _contentRoot;

    public DownloadServiceTests()
    {
        _contentRoot = Path.Combine(
            Path.GetTempPath(),
            "scripe-download-tests-" + Guid.NewGuid().ToString("N")
        );
        Directory.CreateDirectory(_contentRoot);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_contentRoot))
            {
                Directory.Delete(_contentRoot, recursive: true);
            }
        }
        catch
        {
            // Best-effort cleanup of a throwaway temp directory; never fail a test over it.
        }
    }

    private void WriteRealFile(string contentRootRelativePath, string contents)
    {
        var fullPath = Path.Combine(
            _contentRoot,
            contentRootRelativePath.Replace('/', Path.DirectorySeparatorChar)
        );
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        File.WriteAllText(fullPath, contents);
    }

    /// <summary>
    /// Builds a DownloadService wired to a REAL FileService rooted at this test's
    /// isolated temp directory, with TenantLogoSettings configured identically to
    /// the real appsettings.json shape (leading slash on RequestPath, "FileHost/..."
    /// StoragePath) so the tenant-logo scenario is a faithful reproduction of
    /// production, not a simplified stand-in.
    /// </summary>
    private DownloadService BuildDownloadService()
    {
        var environment = Substitute.For<IWebHostEnvironment>();
        environment.ContentRootPath.Returns(_contentRoot);
        environment.WebRootPath.Returns(Path.Combine(_contentRoot, "wwwroot"));

        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["TenantLogoSettings:StoragePath"] = "FileHost/tenant-logos",
                    ["TenantLogoSettings:RequestPath"] = "/api/files/tenant-logos",
                }
            )
            .Build();

        var fileService = new FileService(
            environment,
            Substitute.For<IOptionsMonitor<FileSettings>>(),
            Substitute.For<ILogger<FileService>>(),
            configuration,
            Substitute.For<IBlobStorage>(),
            Options.Create(new BlobStorageSettings())
        );

        return new DownloadService(
            fileService,
            environment,
            Substitute.For<ICacheService>(),
            Substitute.For<ILogger<DownloadService>>()
        );
    }

    [Fact]
    public async Task GetDownloadInfoAsync_ResolvesATenantLogoStyleRequestPath_ToItsRealFileHostLocation()
    {
        // Arrange — mirrors exactly what SaveFileAsync(..., "tenant-logo", ...)
        // returns and what UploadTenantLogoCommandHandler stores as both
        // MediaFile.StoragePath and MediaFile.PublicUrl.
        WriteRealFile("FileHost/tenant-logos/acme_logo.png", "logo-bytes");
        var service = BuildDownloadService();

        // Act
        var info = await service.GetDownloadInfoAsync("/api/files/tenant-logos/acme_logo.png");

        // Assert
        info.Should()
            .NotBeNull(
                "the tenant-logo scheme's real on-disk file exists under FileHost/tenant-logos and must be found"
            );
        info!.FileName.Should().Be("acme_logo.png");
    }

    [Fact]
    public async Task GetDownloadInfoAsync_ResolvesATenantLogoStyleRequestPath_WithoutALeadingSlashToo()
    {
        // The direct GET /api/v1/downloads/{*filePath} route strips the leading
        // slash via ASP.NET Core's own catch-all route binding before
        // DownloadService ever sees it — both shapes must resolve identically,
        // since the session-based DownloadBySession path does NOT strip it (it
        // round-trips whatever was originally stored, verbatim, through the cache).
        WriteRealFile("FileHost/tenant-logos/acme_logo.png", "logo-bytes");
        var service = BuildDownloadService();

        var info = await service.GetDownloadInfoAsync("api/files/tenant-logos/acme_logo.png");

        info.Should().NotBeNull();
        info!.FileName.Should().Be("acme_logo.png");
    }

    [Fact]
    public async Task GetDownloadInfoAsync_ResolvesAChunkedMediaUploadPublicUrl_ToItsRealWebRootLocation()
    {
        // Arrange — mirrors UploadChunkCommand: it writes the assembled file to
        // {ContentRoot}/wwwroot/uploads/{tenantId}/{file} (via
        // Directory.GetCurrentDirectory(), which ASP.NET Core's own host startup
        // keeps equal to IWebHostEnvironment.ContentRootPath — this repo never
        // overrides that) and stores PublicUrl "/uploads/{tenantId}/{file}", a
        // completely different convention from IFileService's RequestPath schemes.
        var tenantId = Guid.NewGuid();
        WriteRealFile($"wwwroot/uploads/{tenantId}/report.pdf", "pdf-bytes");
        var service = BuildDownloadService();

        // Act
        var info = await service.GetDownloadInfoAsync($"/uploads/{tenantId}/report.pdf");

        // Assert
        info.Should()
            .NotBeNull(
                "UploadChunkCommand's own web-root-relative convention must still resolve after the fix"
            );
        info!.FileName.Should().Be("report.pdf");
    }

    [Fact]
    public async Task GetDownloadInfoAsync_ResolvesAChunkedMediaUploadPublicUrl_WithoutALeadingSlashToo()
    {
        // Same as above, reached via the direct GET /api/v1/downloads/{*filePath}
        // route instead of the session flow — its catch-all route binding strips
        // the leading slash before DownloadService ever sees it.
        var tenantId = Guid.NewGuid();
        WriteRealFile($"wwwroot/uploads/{tenantId}/report.pdf", "pdf-bytes");
        var service = BuildDownloadService();

        var info = await service.GetDownloadInfoAsync($"uploads/{tenantId}/report.pdf");

        info.Should().NotBeNull();
        info!.FileName.Should().Be("report.pdf");
    }

    [Fact]
    public async Task GetFileStreamAsync_StreamsTheChunkedMediaUploadsRealBytes()
    {
        var tenantId = Guid.NewGuid();
        WriteRealFile($"wwwroot/uploads/{tenantId}/report.pdf", "pdf-bytes");
        var service = BuildDownloadService();

        // Act
        var stream = await service.GetFileStreamAsync($"/uploads/{tenantId}/report.pdf");

        // Assert
        stream.Should().NotBeNull();
        using (stream)
        using (var reader = new StreamReader(stream!))
        {
            (await reader.ReadToEndAsync()).Should().Be("pdf-bytes");
        }
    }

    [Fact]
    public async Task GetDownloadInfoAsync_ReturnsNull_WhenNeitherConventionHasTheFileOnDisk()
    {
        // A well-formed, recognized-scheme path that simply was never uploaded must
        // report as "not found", not throw — this is what the controller turns into
        // a plain 404.
        var service = BuildDownloadService();

        var info = await service.GetDownloadInfoAsync("/api/files/tenant-logos/never-uploaded.png");

        info.Should().BeNull();
    }

    [Theory]
    [InlineData("../../../../etc/passwd")]
    [InlineData("FileHost/tenant-logos/../../../../../windows/win.ini")]
    public async Task GetDownloadInfoAsync_RejectsTraversalAttemptsThatEscapeTheContentRoot(
        string maliciousPath
    )
    {
        var service = BuildDownloadService();

        var act = async () => await service.GetDownloadInfoAsync(maliciousPath);

        await act.Should()
            .ThrowAsync<SecurityException>(
                "a traversal sequence that resolves outside the content root must never be served"
            );
    }

    [Theory]
    [InlineData("C:\\Windows\\win.ini")]
    [InlineData("\\\\attacker-host\\share\\payload.png")]
    [InlineData("//attacker-host/share/payload.png")]
    public async Task GetDownloadInfoAsync_RejectsDriveQualifiedAndUncPaths(string maliciousPath)
    {
        var service = BuildDownloadService();

        var act = async () => await service.GetDownloadInfoAsync(maliciousPath);

        await act.Should()
            .ThrowAsync<SecurityException>(
                "a drive-qualified or UNC path must be rejected outright, exactly as before this fix"
            );
    }
}
