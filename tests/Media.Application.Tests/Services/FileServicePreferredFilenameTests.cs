using Core.Application.Abstractions;
using Core.Infrastructure.Services;
using Core.Infrastructure.Settings;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Media.Application.Tests.Services;

public sealed class FileServicePreferredFilenameTests : IDisposable
{
    private readonly string _contentRoot = Path.Combine(
        Path.GetTempPath(),
        "scripe-file-service-tests-" + Guid.NewGuid().ToString("N")
    );

    public void Dispose()
    {
        if (Directory.Exists(_contentRoot))
        {
            Directory.Delete(_contentRoot, recursive: true);
        }
    }

    private FileService BuildFileService()
    {
        Directory.CreateDirectory(_contentRoot);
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

        return new FileService(
            environment,
            Substitute.For<IOptionsMonitor<FileSettings>>(),
            Substitute.For<ILogger<FileService>>(),
            configuration,
            Substitute.For<IBlobStorage>(),
            Options.Create(new BlobStorageSettings { Provider = "Local" })
        );
    }

    [Theory]
    [InlineData("../outside.png")]
    [InlineData("..\\outside.png")]
    [InlineData("C:\\outside.png")]
    public async Task SaveFileAsync_RejectsPathSyntaxInPreferredFileName(string preferredFileName)
    {
        var service = BuildFileService();
        using var stream = new MemoryStream(
            new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }
        );

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.SaveFileAsync(stream, "logo.png", "tenant-logo", preferredFileName)
        );

        error.Message.Should().Be("Preferred file name must be a single file name.");
        Directory.GetFiles(_contentRoot, "*", SearchOption.AllDirectories).Should().BeEmpty();
    }

    [Fact]
    public async Task SaveFileAsync_WritesASafePreferredFileNameInsideItsSchemeDirectory()
    {
        var service = BuildFileService();
        using var stream = new MemoryStream(
            new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }
        );

        var result = await service.SaveFileAsync(
            stream,
            "logo.png",
            "tenant-logo",
            "tenant-id_logo.png"
        );

        result.Should().Be("/api/files/tenant-logos/tenant-id_logo.png");
        File.Exists(Path.Combine(_contentRoot, "FileHost", "tenant-logos", "tenant-id_logo.png"))
            .Should()
            .BeTrue();
    }

    [Theory]
    [InlineData("../outside.png")]
    [InlineData("..\\outside.png")]
    public void GenerateUniqueFileName_RemovesPathSeparatorsFromUserControlledNames(
        string originalName
    )
    {
        var service = BuildFileService();

        var fileName = service.GenerateUniqueFileName(originalName);

        fileName.Should().NotContain("/");
        fileName.Should().NotContain("\\");
        fileName.Should().NotContain(":");
        Path.GetFileName(fileName).Should().Be(fileName);
    }
}
