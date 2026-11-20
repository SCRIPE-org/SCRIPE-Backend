using System;
using System.IO;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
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

    private async Task CreateSessionMetadataOnDisk(
        Guid tenantId,
        string? ownerEntityTypeKey = null,
        Guid? ownerEntityId = null
    )
    {
        Directory.CreateDirectory(_tempDir);
        var metadata = new UploadSessionMetadata(
            tenantId,
            "test-file.png",
            "image/png",
            1024,
            3,
            null,
            ownerEntityTypeKey,
            ownerEntityId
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

    /// <summary>
    /// The owner pair (P-2) is resolved once at session start (see
    /// <c>StartUploadSessionCommandOwnerPairTests</c>) and must survive to the row this handler
    /// creates when the session completes — otherwise a chunk-uploaded file behaves exactly like
    /// the pre-fix state this whole task was about: an owner pair that exists in the session
    /// request but never reaches the persisted <c>MediaFile</c>.
    ///
    /// Turns red on: dropping either `OwnerEntityTypeKey = metadata.OwnerEntityTypeKey` or
    /// `OwnerEntityId = metadata.OwnerEntityId` from the <c>MediaFile</c> initializer in
    /// <c>UploadChunkCommandHandler.Handle</c>.
    /// </summary>
    [Fact]
    public async Task Handle_CopiesTheOwnerPairFromSessionMetadata_OntoTheFinalRow_WhenTheSessionCompletes()
    {
        var ownerTypeKey = "hrms.staff-member";
        var ownerId = Guid.NewGuid();
        var chunk = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 9, 8, 7, 6 };
        var uploadDir = Path.Combine(
            Directory.GetCurrentDirectory(),
            "wwwroot",
            "uploads",
            _tenantA.ToString()
        );

        try
        {
            _currentUser.EffectiveTenantId.Returns(_tenantA);
            // Unlimited, so completion's quota re-check (CheckCompletionQuotasAsync) does not
            // trip on the unconfigured substitute's default Task<int> of 0 — unrelated to what
            // this test is about.
            _featureChecker
                .GetLimitAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
                .Returns(-1);
            Directory.CreateDirectory(_tempDir);
            var metadata = new UploadSessionMetadata(
                _tenantA,
                "owned.png",
                "image/png",
                chunk.Length,
                1,
                null,
                ownerTypeKey,
                ownerId
            );
            await File.WriteAllTextAsync(
                Path.Combine(_tempDir, "metadata.json"),
                JsonSerializer.Serialize(metadata)
            );

            MediaFile? captured = null;
            await _repository.AddAsync(
                Arg.Do<MediaFile>(f => captured = f),
                Arg.Any<CancellationToken>()
            );

            var result = await _handler.Handle(
                new UploadChunkCommand(_sessionId, 0, chunk),
                CancellationToken.None
            );

            result.IsSuccess.Should().BeTrue();
            result.Value.IsComplete.Should().BeTrue();
            captured.Should().NotBeNull();
            captured!.OwnerEntityTypeKey.Should().Be(ownerTypeKey);
            captured.OwnerEntityId.Should().Be(ownerId);
        }
        finally
        {
            if (Directory.Exists(uploadDir))
            {
                Directory.Delete(uploadDir, recursive: true);
            }
        }
    }

    /// <summary>
    /// The library-style session every pre-P-2 caller starts. Both columns must stay null on the
    /// completed row, matching <c>MediaFileRegistrar</c>'s equivalent guarantee for the
    /// non-chunked upload path.
    /// </summary>
    [Fact]
    public async Task Handle_PersistsNullOwnerColumns_WhenTheSessionCarriedNoOwner()
    {
        var chunk = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3, 4 };
        var uploadDir = Path.Combine(
            Directory.GetCurrentDirectory(),
            "wwwroot",
            "uploads",
            _tenantA.ToString()
        );

        try
        {
            _currentUser.EffectiveTenantId.Returns(_tenantA);
            // Unlimited — see the sibling owner-pair test above for why this is needed.
            _featureChecker
                .GetLimitAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
                .Returns(-1);
            Directory.CreateDirectory(_tempDir);
            var metadata = new UploadSessionMetadata(
                _tenantA,
                "library.png",
                "image/png",
                chunk.Length,
                1,
                null
            );
            await File.WriteAllTextAsync(
                Path.Combine(_tempDir, "metadata.json"),
                JsonSerializer.Serialize(metadata)
            );

            MediaFile? captured = null;
            await _repository.AddAsync(
                Arg.Do<MediaFile>(f => captured = f),
                Arg.Any<CancellationToken>()
            );

            var result = await _handler.Handle(
                new UploadChunkCommand(_sessionId, 0, chunk),
                CancellationToken.None
            );

            result.IsSuccess.Should().BeTrue();
            captured.Should().NotBeNull();
            captured!.OwnerEntityTypeKey.Should().BeNull();
            captured.OwnerEntityId.Should().BeNull();
        }
        finally
        {
            if (Directory.Exists(uploadDir))
            {
                Directory.Delete(uploadDir, recursive: true);
            }
        }
    }
}
