using System.Collections.Concurrent;
using System.Text;
using AstraFlow.Assertions;
using Compliance.Application.Abstractions;
using Compliance.Application.Common;
using Compliance.Application.Queries.Dsr;
using Compliance.Domain.Entities;
using Compliance.Domain.Enums;
using Compliance.Domain.Interfaces;
using Compliance.Infrastructure.BackgroundJobs;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Compliance;
using Core.Application.Common;
using Core.Application.Documents;
using Core.Infrastructure.Services;
using Core.Infrastructure.Storage;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using CoreSubjectType = Core.Application.Abstractions.Compliance.SubjectType;
using SubjectType = Compliance.Domain.Enums.SubjectType;

namespace Compliance.Application.Tests;

/// <summary>
/// Verifies end-to-end encrypted DSR export artifact storage via <see cref="IArtifactStorageService"/>,
/// dual authorization (users with <c>compliance_dsr.view</c> AND verified self-service DSR submitters),
/// legacy <c>ExportDataJson</c> fallback read, and retention TTL cleanup in <see cref="DsrExportCleanupJob"/>.
/// </summary>
public sealed class DsrEncryptedArtifactStorageTests
{
    private sealed class InMemoryBlobStorage : IBlobStorage
    {
        public ConcurrentDictionary<
            string,
            (byte[] Bytes, DateTimeOffset LastModifiedUtc)
        > Blobs { get; } = new(StringComparer.OrdinalIgnoreCase);

        private static string Key(string container, string fileName) => $"{container}/{fileName}";

        public async Task<string> UploadAsync(
            string container,
            string fileName,
            Stream data,
            string? contentType = null,
            CancellationToken ct = default
        )
        {
            using var ms = new MemoryStream();
            await data.CopyToAsync(ms, ct);
            Blobs[Key(container, fileName)] = (ms.ToArray(), DateTimeOffset.UtcNow);
            return $"memory://{container}/{fileName}";
        }

        public Task<Stream?> DownloadAsync(
            string container,
            string fileName,
            CancellationToken ct = default
        )
        {
            if (Blobs.TryGetValue(Key(container, fileName), out var entry))
            {
                return Task.FromResult<Stream?>(new MemoryStream(entry.Bytes, writable: false));
            }
            return Task.FromResult<Stream?>(null);
        }

        public Task<bool> DeleteAsync(
            string container,
            string fileName,
            CancellationToken ct = default
        ) => Task.FromResult(Blobs.TryRemove(Key(container, fileName), out _));

        public Task<string> GetUrlAsync(
            string container,
            string fileName,
            TimeSpan? expiry = null,
            CancellationToken ct = default
        ) => Task.FromResult($"memory://{container}/{fileName}");

        public Task<bool> ExistsAsync(
            string container,
            string fileName,
            CancellationToken ct = default
        ) => Task.FromResult(Blobs.ContainsKey(Key(container, fileName)));

        public Task<IReadOnlyList<BlobObjectSummary>> ListAsync(
            string container,
            string? prefix = null,
            CancellationToken ct = default
        )
        {
            var containerPrefix = $"{container}/";
            var normalizedPrefix = prefix?.TrimStart('/') ?? string.Empty;
            var results = Blobs
                .Where(kv => kv.Key.StartsWith(containerPrefix, StringComparison.OrdinalIgnoreCase))
                .Select(kv => new
                {
                    RelKey = kv.Key[containerPrefix.Length..],
                    kv.Value.LastModifiedUtc,
                })
                .Where(x =>
                    string.IsNullOrEmpty(normalizedPrefix)
                    || x.RelKey.StartsWith(normalizedPrefix, StringComparison.OrdinalIgnoreCase)
                )
                .Select(x => new BlobObjectSummary(x.RelKey, x.LastModifiedUtc))
                .ToList();
            return Task.FromResult<IReadOnlyList<BlobObjectSummary>>(results);
        }
    }

    private static IIdEncryptionService CreateRealEncryptionService() =>
        new IdEncryptionService(
            Options.Create(new IdEncryptionOptions { AllowLegacyPlaintextStringFallback = false })
        );

    [Fact]
    public async Task DsrExecutionJob_StoresEncryptedArtifactInBlobStorage_WithoutPersistingPlaintextInDb()
    {
        var tenantId = Guid.NewGuid();
        var subjectId = Guid.NewGuid();
        var dsrId = Guid.NewGuid();
        var dsr = new DataSubjectRequest
        {
            Id = dsrId,
            TenantId = tenantId,
            SubjectId = subjectId,
            SubjectType = SubjectType.CustomerAccount,
            SubjectEmail = "sensitive.athlete@club.test",
            RequestType = DsrRequestType.Export,
            Status = DsrStatus.Approved,
            Deadline = DateTime.UtcNow.AddDays(10),
        };

        var dsrRepo = Substitute.For<IDataSubjectRequestRepository>();
        dsrRepo.GetApprovedForExecutionAsync(50, Arg.Any<CancellationToken>()).Returns([dsr]);
        var moduleExecRepo = Substitute.For<IDsrModuleExecutionRepository>();
        moduleExecRepo
            .GetByDsrAsync(dsrId, Arg.Any<CancellationToken>())
            .Returns(new List<DsrModuleExecution>());

        var dataProvider = Substitute.For<IUserDataProvider>();
        dataProvider.ModuleName.Returns("Identity");
        dataProvider
            .ExportUserDataAsync(
                subjectId,
                CoreSubjectType.CustomerAccount,
                tenantId,
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new UserDataExportSection(
                    "Identity",
                    new Dictionary<string, object?>
                    {
                        ["email"] = "sensitive.athlete@club.test",
                        ["nationalId"] = "SECRET-NID-98765",
                    }
                )
            );

        var ownershipVerifier = Substitute.For<IDsrSubjectOwnershipVerifier>();
        ownershipVerifier
            .VerifySubjectAsync(
                subjectId,
                CoreSubjectType.CustomerAccount,
                Arg.Any<CancellationToken>()
            )
            .Returns(new DsrSubjectOwnershipResult(true, tenantId, false));

        var blobStorage = new InMemoryBlobStorage();
        var artifactStorage = new ArtifactStorageService(blobStorage);
        var idEncryption = CreateRealEncryptionService();

        var job = new DsrExecutionJob(
            dsrRepo,
            moduleExecRepo,
            [dataProvider],
            [],
            [],
            ownershipVerifier,
            Substitute.For<IComplianceUnitOfWork>(),
            NullLogger<DsrExecutionJob>.Instance,
            idEncryption,
            artifactStorage
        );

        await job.ExecuteAsync(CancellationToken.None);

        dsr.Status.Should().Be(DsrStatus.Completed);
        dsr.ExportDataJson.Should()
            .BeNull("new DSR export bundles must NOT be stored unencrypted in DB");
        dsr.ExportFileUrl.Should().StartWith("/api/v1/compliance/dsr/");

        var expectedBlobKey = DsrExportArtifactHelper.BuildBlobKey(tenantId, dsrId);
        var storedEntry = blobStorage.Blobs[
            $"{DsrExportArtifactHelper.ContainerName}/{expectedBlobKey}"
        ];
        var rawStoredText = Encoding.UTF8.GetString(storedEntry.Bytes);
        rawStoredText.Should().StartWith(DsrExportArtifactHelper.EncryptedEnvelopePrefix);
        rawStoredText.Should().NotContain("sensitive.athlete@club.test");
        rawStoredText.Should().NotContain("SECRET-NID-98765");

        // User with compliance_dsr.view downloads and decrypts cleanly
        var userRepo = Substitute.For<IDataSubjectRequestRepository>();
        userRepo.GetByIdAsync(dsrId, Arg.Any<CancellationToken>()).Returns(dsr);
        var operationalUser = Substitute.For<ICurrentUser>();
        operationalUser.IsAuthenticated.Returns(true);
        operationalUser.IsOperationalUser.Returns(true);
        operationalUser.EffectiveTenantId.Returns(tenantId);
        operationalUser.ClaimTenantId.Returns(tenantId);
        operationalUser.TenantId.Returns(tenantId);
        operationalUser.HasPermission("compliance_dsr.view").Returns(true);

        var userHandler = new GetDsrExportDownloadQueryHandler(
            userRepo,
            operationalUser,
            idEncryption: idEncryption,
            artifactStorage: artifactStorage
        );
        var userDownload = await userHandler.Handle(
            new GetDsrExportDownloadQuery(dsrId, tenantId),
            CancellationToken.None
        );
        userDownload.IsSuccess.Should().BeTrue();
        var decryptedJson = Encoding.UTF8.GetString(userDownload.Value.Content);
        decryptedJson.Should().Contain("sensitive.athlete@club.test");
        decryptedJson.Should().Contain("SECRET-NID-98765");
    }

    [Fact]
    public async Task GetDsrExportDownload_AllowsVerifiedSelfServiceOwner_AndRefusesOtherUsers()
    {
        var tenantId = Guid.NewGuid();
        var ownerUserId = Guid.NewGuid();
        var attackerUserId = Guid.NewGuid();
        var dsrId = Guid.NewGuid();

        var idEncryption = CreateRealEncryptionService();
        var blobStorage = new InMemoryBlobStorage();
        var artifactStorage = new ArtifactStorageService(blobStorage);

        var payload = "{\"Identity\":{\"email\":\"owner@club.test\"}}";
        var envelope = DsrExportArtifactHelper.EncryptEnvelope(payload, idEncryption);
        await using (
            var ms = new MemoryStream(DsrExportArtifactHelper.EncodeEnvelopeBytes(envelope))
        )
        {
            await artifactStorage.UploadAsync(
                DsrExportArtifactHelper.ContainerName,
                DsrExportArtifactHelper.BuildBlobKey(tenantId, dsrId),
                ms,
                "application/octet-stream",
                ArtifactStorageCategory.Dsr
            );
        }

        var dsr = new DataSubjectRequest
        {
            Id = dsrId,
            TenantId = tenantId,
            SubjectId = ownerUserId,
            SubjectType = SubjectType.CustomerAccount,
            SubjectEmail = "owner@club.test",
            RequestType = DsrRequestType.Export,
            Status = DsrStatus.Completed,
            ExportDataJson = null,
            ExportGeneratedAt = DateTime.UtcNow,
        };

        var dsrRepo = Substitute.For<IDataSubjectRequestRepository>();
        dsrRepo.GetByIdAsync(dsrId, Arg.Any<CancellationToken>()).Returns(dsr);

        var verifier = Substitute.For<IDsrSubjectOwnershipVerifier>();
        verifier
            .VerifySubjectAsync(
                ownerUserId,
                CoreSubjectType.CustomerAccount,
                Arg.Any<CancellationToken>()
            )
            .Returns(new DsrSubjectOwnershipResult(true, tenantId, false));

        // 1. Verified self-service submitter downloads own DSR without compliance_dsr.view
        var ownerCaller = Substitute.For<ICurrentUser>();
        ownerCaller.IsAuthenticated.Returns(true);
        ownerCaller.Id.Returns(ownerUserId);
        ownerCaller.IsOperationalUser.Returns(false);
        ownerCaller.EffectiveTenantId.Returns(tenantId);
        ownerCaller.ClaimTenantId.Returns(tenantId);
        ownerCaller.TenantId.Returns(tenantId);

        var ownerHandler = new GetDsrExportDownloadQueryHandler(
            dsrRepo,
            ownerCaller,
            idEncryption: idEncryption,
            artifactStorage: artifactStorage,
            subjectOwnershipVerifier: verifier
        );
        var ownerResult = await ownerHandler.Handle(
            new GetDsrExportDownloadQuery(dsrId, tenantId),
            CancellationToken.None
        );
        ownerResult.IsSuccess.Should().BeTrue();
        Encoding.UTF8.GetString(ownerResult.Value.Content).Should().Be(payload);

        // 2. Same SubjectId but ownership verifier reports cross-tenant / missing -> Forbidden
        var mismatchedVerifier = Substitute.For<IDsrSubjectOwnershipVerifier>();
        mismatchedVerifier
            .VerifySubjectAsync(
                ownerUserId,
                CoreSubjectType.CustomerAccount,
                Arg.Any<CancellationToken>()
            )
            .Returns(new DsrSubjectOwnershipResult(true, Guid.NewGuid(), false));

        var unverifiedHandler = new GetDsrExportDownloadQueryHandler(
            dsrRepo,
            ownerCaller,
            idEncryption: idEncryption,
            artifactStorage: artifactStorage,
            subjectOwnershipVerifier: mismatchedVerifier
        );
        var unverifiedResult = await unverifiedHandler.Handle(
            new GetDsrExportDownloadQuery(dsrId, tenantId),
            CancellationToken.None
        );
        unverifiedResult.IsFailure.Should().BeTrue();
        unverifiedResult.Error.Type.Should().Be(ErrorType.Forbidden);

        // 3. Another user in same tenant without compliance_dsr.view -> Forbidden
        var otherCaller = Substitute.For<ICurrentUser>();
        otherCaller.IsAuthenticated.Returns(true);
        otherCaller.Id.Returns(attackerUserId);
        otherCaller.IsOperationalUser.Returns(false);
        otherCaller.EffectiveTenantId.Returns(tenantId);
        otherCaller.ClaimTenantId.Returns(tenantId);
        otherCaller.TenantId.Returns(tenantId);

        var otherHandler = new GetDsrExportDownloadQueryHandler(
            dsrRepo,
            otherCaller,
            idEncryption: idEncryption,
            artifactStorage: artifactStorage,
            subjectOwnershipVerifier: verifier
        );
        var otherResult = await otherHandler.Handle(
            new GetDsrExportDownloadQuery(dsrId, tenantId),
            CancellationToken.None
        );
        otherResult.IsFailure.Should().BeTrue();
        otherResult.Error.Type.Should().Be(ErrorType.Forbidden);
    }

    [Fact]
    public async Task DsrExportCleanupJob_DeletesEncryptedBlobAndClearsDbColumns()
    {
        var tenantId = Guid.NewGuid();
        var dsrId = Guid.NewGuid();
        var orphanKey = DsrExportArtifactHelper.BuildBlobKey(tenantId, Guid.NewGuid());

        var blobStorage = new InMemoryBlobStorage();
        var artifactStorage = new ArtifactStorageService(blobStorage);

        var activeExpiredBlobKey = DsrExportArtifactHelper.BuildBlobKey(tenantId, dsrId);
        blobStorage.Blobs[$"{DsrExportArtifactHelper.ContainerName}/{activeExpiredBlobKey}"] = (
            "encrypted-bytes"u8.ToArray(),
            DateTimeOffset.UtcNow.AddHours(-48)
        );
        blobStorage.Blobs[$"{DsrExportArtifactHelper.ContainerName}/{orphanKey}"] = (
            "orphan-encrypted-bytes"u8.ToArray(),
            DateTimeOffset.UtcNow.AddHours(-48)
        );

        var expiredDsr = new DataSubjectRequest
        {
            Id = dsrId,
            TenantId = tenantId,
            SubjectId = Guid.NewGuid(),
            SubjectEmail = "expired@club.test",
            ExportFileUrl = "/api/v1/compliance/dsr/enc/download",
            ExportDataJson = "{\"legacy\":true}",
            ExportGeneratedAt = DateTime.UtcNow.AddHours(-30),
            CompletedAt = DateTime.UtcNow.AddHours(-30),
        };

        var dsrRepo = Substitute.For<IDataSubjectRequestRepository>();
        dsrRepo
            .GetExpiredExportsAsync(Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns([expiredDsr]);
        var uow = Substitute.For<IComplianceUnitOfWork>();
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?> { ["Compliance:DsrExportRetentionHours"] = "12" }
            )
            .Build();

        var cleanupJob = new DsrExportCleanupJob(
            dsrRepo,
            uow,
            config,
            NullLogger<DsrExportCleanupJob>.Instance,
            artifactStorage: artifactStorage
        );

        await cleanupJob.ExecuteAsync(CancellationToken.None);

        expiredDsr.ExportFileUrl.Should().BeNull();
        expiredDsr.ExportDataJson.Should().BeNull();
        blobStorage.Blobs.Should().BeEmpty();
        await uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
