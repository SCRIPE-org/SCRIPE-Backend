using System.Text.Json;
using Core.Application.Abstractions;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Media.Application.Abstractions;
using Media.Application.Commands;
using Media.Domain.Entities;

namespace Media.Application.Tests;

public sealed class UploadSecurityAndQuotaTests
{
    private const long Megabyte = 1024L * 1024L;

    [Fact]
    public async Task StartSession_UsesTrustedTenantContext_AndRejectsStorageOverflow()
    {
        var trustedTenantId = Guid.NewGuid();
        var payloadTenantId = Guid.NewGuid();
        var featureChecker = Substitute.For<IFeatureChecker>();
        var storageUsage = Substitute.For<IMediaStorageUsageReader>();
        var currentUser = Substitute.For<ICurrentUser>();

        currentUser.EffectiveTenantId.Returns(trustedTenantId);
        featureChecker
            .GetLimitAsync(trustedTenantId, "Media.MaxFileSizeMB", Arg.Any<CancellationToken>())
            .Returns(-1);
        featureChecker
            .GetLimitAsync(trustedTenantId, "Media.MaxStorageMB", Arg.Any<CancellationToken>())
            .Returns(10);
        storageUsage
            .GetUsedStorageBytesAsync(trustedTenantId, Arg.Any<CancellationToken>())
            .Returns(9 * Megabyte);

        var handler = new StartUploadSessionCommandHandler(
            featureChecker,
            storageUsage,
            Substitute.For<IRepository<MediaFolder, Guid>>(),
            currentUser,
            Substitute.For<IEntityTypeRegistry>(),
            Substitute.For<IEntityExistenceRegistry>(),
            Substitute.For<IIdEncryptionService>(),
            Substitute.For<ILocalizer>()
        );

        var result = await handler.Handle(
            new StartUploadSessionCommand(
                payloadTenantId,
                "evidence.pdf",
                "application/pdf",
                2 * Megabyte,
                1,
                null
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.QuotaExceeded);
        await storageUsage
            .Received(1)
            .GetUsedStorageBytesAsync(trustedTenantId, Arg.Any<CancellationToken>());
        await storageUsage
            .DidNotReceive()
            .GetUsedStorageBytesAsync(payloadTenantId, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UploadChunk_ForForeignTenant_ReturnsNotFoundWithoutWritingBytes()
    {
        var sessionId = Guid.NewGuid();
        var ownerTenantId = Guid.NewGuid();
        var attackerTenantId = Guid.NewGuid();
        var sessionDirectory = GetSessionDirectory(sessionId);
        Directory.CreateDirectory(sessionDirectory);

        try
        {
            var metadata = new UploadSessionMetadata(
                ownerTenantId,
                "private.pdf",
                "application/pdf",
                4,
                1,
                null
            );
            await File.WriteAllTextAsync(
                Path.Combine(sessionDirectory, "metadata.json"),
                JsonSerializer.Serialize(metadata)
            );

            var currentUser = Substitute.For<ICurrentUser>();
            currentUser.EffectiveTenantId.Returns(attackerTenantId);
            var handler = CreateChunkHandler(currentUser);

            var result = await handler.Handle(
                new UploadChunkCommand(sessionId, 0, [1, 2, 3, 4]),
                CancellationToken.None
            );

            result.IsSuccess.Should().BeFalse();
            result.Error.Code.Should().Be(ErrorCodes.NotFound);
            File.Exists(Path.Combine(sessionDirectory, "chunk_0")).Should().BeFalse();
        }
        finally
        {
            DeleteDirectory(sessionDirectory);
        }
    }

    [Fact]
    public async Task UploadChunk_WhenBytesExceedDeclaredSize_RejectsBeforeWriting()
    {
        var sessionId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var sessionDirectory = GetSessionDirectory(sessionId);
        Directory.CreateDirectory(sessionDirectory);

        try
        {
            var metadata = new UploadSessionMetadata(
                tenantId,
                "evidence.pdf",
                "application/pdf",
                3,
                1,
                null
            );
            await File.WriteAllTextAsync(
                Path.Combine(sessionDirectory, "metadata.json"),
                JsonSerializer.Serialize(metadata)
            );

            var currentUser = Substitute.For<ICurrentUser>();
            currentUser.EffectiveTenantId.Returns(tenantId);
            var handler = CreateChunkHandler(currentUser);

            var result = await handler.Handle(
                new UploadChunkCommand(sessionId, 0, [1, 2, 3, 4]),
                CancellationToken.None
            );

            result.IsSuccess.Should().BeFalse();
            result.Error.Code.Should().Be(ErrorCodes.FileTooLarge);
            File.Exists(Path.Combine(sessionDirectory, "chunk_0")).Should().BeFalse();
        }
        finally
        {
            DeleteDirectory(sessionDirectory);
        }
    }

    private static UploadChunkCommandHandler CreateChunkHandler(ICurrentUser currentUser)
    {
        return new UploadChunkCommandHandler(
            Substitute.For<IRepository<MediaFile, Guid>>(),
            Substitute.For<IMediaUnitOfWork>(),
            Substitute.For<IFeatureChecker>(),
            Substitute.For<IMediaStorageUsageReader>(),
            currentUser
        );
    }

    private static string GetSessionDirectory(Guid sessionId)
    {
        return Path.Combine(
            Directory.GetCurrentDirectory(),
            "wwwroot",
            "temp",
            sessionId.ToString()
        );
    }

    private static void DeleteDirectory(string path)
    {
        if (Directory.Exists(path))
        {
            Directory.Delete(path, recursive: true);
        }
    }
}
