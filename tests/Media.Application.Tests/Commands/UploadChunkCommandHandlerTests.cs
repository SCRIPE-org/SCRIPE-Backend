using System;
using System.IO;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using FluentAssertions;
using Media.Application.Abstractions;
using Media.Application.Commands;
using Media.Domain.Entities;
using Media.Domain.Interfaces;
using NSubstitute;
using Xunit;

namespace Media.Application.Tests.Commands;

public sealed class UploadChunkCommandHandlerTests : IDisposable
{
    private readonly IRepository<MediaFile, Guid> _repository = Substitute.For<
        IRepository<MediaFile, Guid>
    >();
    private readonly IMediaUnitOfWork _unitOfWork = Substitute.For<IMediaUnitOfWork>();
    private readonly IFeatureChecker _featureChecker = Substitute.For<IFeatureChecker>();
    private readonly IMediaStorageUsageReader _storageUsage =
        Substitute.For<IMediaStorageUsageReader>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly UploadChunkCommandHandler _handler;
    private readonly Guid _tenantA = Guid.NewGuid();
    private readonly Guid _tenantB = Guid.NewGuid();
    private readonly Guid _sessionId = Guid.NewGuid();
    private readonly string _tempDir;

    public UploadChunkCommandHandlerTests()
    {
        _handler = new UploadChunkCommandHandler(
            _repository,
            _unitOfWork,
            _featureChecker,
            _storageUsage,
            _currentUser
        );
        _tempDir = Path.Combine(
            Directory.GetCurrentDirectory(),
            "wwwroot",
            "temp",
            _sessionId.ToString()
        );
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, true);
        }
    }

    private async Task CreateSessionMetadataOnDisk(Guid tenantId)
    {
        Directory.CreateDirectory(_tempDir);
        var metadata = new UploadSessionMetadata(
            tenantId,
            "test-file.png",
            "image/png",
            1024,
            3,
            null
        );
        var metadataPath = Path.Combine(_tempDir, "metadata.json");
        await File.WriteAllTextAsync(metadataPath, JsonSerializer.Serialize(metadata));
    }

    [Fact]
    public async Task Handle_ShouldSucceed_WhenTenantOwnsTheSession()
    {
        // Arrange
        _currentUser.EffectiveTenantId.Returns(_tenantA);
        await CreateSessionMetadataOnDisk(_tenantA);

        var command = new UploadChunkCommand(_sessionId, 0, new byte[] { 1, 2, 3 });

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().NotBeNull();
        result.Value.IsComplete.Should().BeFalse(); // only 1 chunk of 3 uploaded

        var chunkFile = Path.Combine(_tempDir, "chunk_0");
        File.Exists(chunkFile).Should().BeTrue();
        (await File.ReadAllBytesAsync(chunkFile)).Should().Equal(1, 2, 3);
    }

    [Fact]
    public async Task Handle_ShouldFailAndNotWriteBytes_WhenTenantIdMismatches()
    {
        // Arrange
        _currentUser.EffectiveTenantId.Returns(_tenantA); // current user is Tenant A
        await CreateSessionMetadataOnDisk(_tenantB); // session belongs to Tenant B

        var command = new UploadChunkCommand(_sessionId, 0, new byte[] { 1, 2, 3 });

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);

        // Verify that NO chunk file was written to disk
        var chunkFile = Path.Combine(_tempDir, "chunk_0");
        File.Exists(chunkFile).Should().BeFalse();
    }

    [Fact]
    public async Task Handle_ShouldFailAndNotWriteBytes_WhenTenantContextIsMissing()
    {
        // Arrange
        _currentUser.EffectiveTenantId.Returns((Guid?)null); // Missing tenant context
        await CreateSessionMetadataOnDisk(_tenantA);

        var command = new UploadChunkCommand(_sessionId, 0, new byte[] { 1, 2, 3 });

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotAuthenticated);

        // Verify that NO chunk file was written to disk
        var chunkFile = Path.Combine(_tempDir, "chunk_0");
        File.Exists(chunkFile).Should().BeFalse();
    }
}
