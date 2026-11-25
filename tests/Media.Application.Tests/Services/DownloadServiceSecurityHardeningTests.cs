using System.Security;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Infrastructure.Services;
using Core.Infrastructure.Settings;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Media.Application.Tests.Services;

/// <summary>
/// Verifies DownloadService strict dual-root confinement (blocking ContentRootPath files such as
/// appsettings.json) and deterministic Redis deduplication of anonymous public download sessions.
/// </summary>
public sealed class DownloadServiceSecurityHardeningTests : IDisposable
{
    private readonly string _contentRoot;

    public DownloadServiceSecurityHardeningTests()
    {
        _contentRoot = Path.Combine(
            Path.GetTempPath(),
            "scripe-dl-sec-" + Guid.NewGuid().ToString("N")
        );
        Directory.CreateDirectory(_contentRoot);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_contentRoot))
                Directory.Delete(_contentRoot, recursive: true);
        }
        catch { }
    }

    private DownloadService CreateService(ICacheService cache)
    {
        var env = Substitute.For<IWebHostEnvironment>();
        env.ContentRootPath.Returns(_contentRoot);
        env.WebRootPath.Returns(Path.Combine(_contentRoot, "wwwroot"));

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["TenantLogoSettings:StoragePath"] = "FileHost/tenant-logos",
                    ["TenantLogoSettings:RequestPath"] = "/api/files/tenant-logos",
                }
            )
            .Build();

        var fileService = new FileService(
            env,
            Substitute.For<IOptionsMonitor<FileSettings>>(),
            NullLogger<FileService>.Instance,
            config,
            Substitute.For<IBlobStorage>(),
            Options.Create(new BlobStorageSettings())
        );

        return new DownloadService(
            fileService,
            env,
            cache,
            NullLogger<DownloadService>.Instance
        );
    }

    [Theory]
    [InlineData("appsettings.json")]
    [InlineData("/appsettings.Production.json")]
    [InlineData("wwwroot/index.html")]
    [InlineData("/api/files/tenant-logos/../../appsettings.json")]
    public async Task GetDownloadInfoAsync_ShouldRejectFilesOutsideFileHostAndUploadsRoots(
        string path
    )
    {
        File.WriteAllText(Path.Combine(_contentRoot, "appsettings.json"), """{"secret":"x"}""");
        Directory.CreateDirectory(Path.Combine(_contentRoot, "wwwroot"));
        File.WriteAllText(Path.Combine(_contentRoot, "wwwroot", "index.html"), "<html></html>");

        var service = CreateService(Substitute.For<ICacheService>());

        var act = async () => await service.GetDownloadInfoAsync(path);
        await act.Should().ThrowAsync<SecurityException>();
    }

    [Fact]
    public async Task DownloadSessionUrlResolver_ShouldReuseSingleCachedPublicSessionAcrossRepeatedCalls()
    {
        var store = new Dictionary<string, object>();
        var cache = Substitute.For<ICacheService>();
        cache
            .SetAsync(
                Arg.Any<string>(),
                Arg.Any<DownloadSession>(),
                Arg.Any<TimeSpan?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci =>
            {
                store[ci.ArgAt<string>(0)] = ci.ArgAt<DownloadSession>(1);
                return Task.CompletedTask;
            });
        cache
            .SetAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<TimeSpan?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci =>
            {
                store[ci.ArgAt<string>(0)] = ci.ArgAt<string>(1);
                return Task.CompletedTask;
            });
        cache
            .GetAsync<string>(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
                Task.FromResult(
                    store.TryGetValue(ci.ArgAt<string>(0), out var v) ? v as string : null
                )
            );
        cache
            .GetAsync<DownloadSession>(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
                Task.FromResult(
                    store.TryGetValue(ci.ArgAt<string>(0), out var v) ? v as DownloadSession : null
                )
            );

        var service = CreateService(cache);
        const string logoPath = "/api/files/tenant-logos/acme_logo.png";

        var url1 = await DownloadSessionUrlResolver.ToSessionUrlAsync(
            service,
            logoPath,
            TimeSpan.FromHours(24),
            NullLogger.Instance,
            CancellationToken.None
        );
        var url2 = await DownloadSessionUrlResolver.ToSessionUrlAsync(
            service,
            logoPath,
            TimeSpan.FromHours(24),
            NullLogger.Instance,
            CancellationToken.None
        );
        var url3 = await DownloadSessionUrlResolver.ToSessionUrlAsync(
            service,
            logoPath,
            TimeSpan.FromHours(24),
            NullLogger.Instance,
            CancellationToken.None
        );

        url1.Should().NotBeNullOrWhiteSpace();
        url2.Should().Be(url1);
        url3.Should().Be(url1);
        store.Keys.Count(k => k.StartsWith("download:session:", StringComparison.Ordinal)).Should().Be(1);
    }
}
