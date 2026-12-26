using AstraFlow.Assertions;
using Compliance.Application.Abstractions;
using Compliance.Application.Common;
using Compliance.Application.Queries.Dashboard;
using Compliance.Application.Queries.Dsr;
using Compliance.Application.Queries.Reports;
using Compliance.Domain.Entities;
using Compliance.Domain.Enums;
using Compliance.Domain.Interfaces;
using Compliance.Infrastructure.BackgroundJobs;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Compliance;
using Core.Application.Documents;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using CoreSubjectType = Core.Application.Abstractions.Compliance.SubjectType;
using SubjectType = Compliance.Domain.Enums.SubjectType;

namespace Compliance.Application.Tests;

/// <summary>
/// Regression tests verifying Compliance feature-gating contracts (<see cref="IRequireFeature"/>),
/// encrypted DSR export URL generation without raw <see cref="Guid"/> leaks, encrypted artifact
/// storage offloading, and encrypted DSR export download filenames.
/// </summary>
public sealed class ComplianceSecurityAndDsrUrlTests
{
    [Fact]
    public async Task DsrExecutionJob_ExecuteExport_EncryptsDsrIdInExportFileUrl_WithoutRawGuidLeak()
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
            SubjectEmail = "athlete@club.test",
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

        var provider = Substitute.For<IUserDataProvider>();
        provider.ModuleName.Returns("Identity");
        provider
            .ExportUserDataAsync(
                subjectId,
                CoreSubjectType.CustomerAccount,
                tenantId,
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new UserDataExportSection(
                    "Identity",
                    new Dictionary<string, object?> { ["email"] = "athlete@club.test" }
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

        var idEnc = Substitute.For<IIdEncryptionService>();
        idEnc.Encrypt(dsrId).Returns("enc-dsr-token-99");
        idEnc.EncryptString(Arg.Any<string>()).Returns("ciphertext-dsr-bundle");

        var artifactStorage = Substitute.For<IArtifactStorageService>();
        artifactStorage
            .UploadAsync(
                DsrExportArtifactHelper.ContainerName,
                Arg.Any<string>(),
                Arg.Any<Stream>(),
                "application/octet-stream",
                ArtifactStorageCategory.Dsr,
                Arg.Any<CancellationToken>()
            )
            .Returns("local://compliance-dsr/blob");

        var job = new DsrExecutionJob(
            dsrRepo,
            moduleExecRepo,
            [provider],
            [],
            [],
            ownershipVerifier,
            Substitute.For<IComplianceUnitOfWork>(),
            NullLogger<DsrExecutionJob>.Instance,
            idEnc,
            artifactStorage
        );

        await job.ExecuteAsync(CancellationToken.None);

        dsr.Status.Should().Be(DsrStatus.Completed);
        dsr.ExportDataJson.Should().BeNull();
        dsr.ExportFileUrl.Should().Be("/api/v1/compliance/dsr/enc-dsr-token-99/download");
        dsr.ExportFileUrl.Should().NotContain(dsrId.ToString());
        await artifactStorage
            .Received(1)
            .UploadAsync(
                DsrExportArtifactHelper.ContainerName,
                DsrExportArtifactHelper.BuildBlobKey(tenantId, dsrId),
                Arg.Any<Stream>(),
                "application/octet-stream",
                ArtifactStorageCategory.Dsr,
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task GetDsrExportDownloadQueryHandler_DoesNotLeakRawDsrGuidInDownloadFileName()
    {
        var tenantId = Guid.NewGuid();
        var dsrId = Guid.NewGuid();
        var dsr = new DataSubjectRequest
        {
            Id = dsrId,
            TenantId = tenantId,
            SubjectId = Guid.NewGuid(),
            SubjectType = SubjectType.CustomerAccount,
            SubjectEmail = "athlete@club.test",
            RequestType = DsrRequestType.Export,
            Status = DsrStatus.Completed,
            Deadline = DateTime.UtcNow.AddDays(10),
            ExportDataJson = "{\"Identity\":{\"email\":\"athlete@club.test\"}}",
            ExportGeneratedAt = new DateTime(2026, 12, 11, 0, 0, 0, DateTimeKind.Utc),
        };

        var dsrRepo = Substitute.For<IDataSubjectRequestRepository>();
        dsrRepo.GetByIdAsync(dsrId, Arg.Any<CancellationToken>()).Returns(dsr);

        var user = Substitute.For<ICurrentUser>();
        user.IsAuthenticated.Returns(true);
        user.EffectiveTenantId.Returns(tenantId);
        user.ClaimTenantId.Returns(tenantId);
        user.TenantId.Returns(tenantId);
        user.HasPermission("compliance_dsr.view").Returns(true);

        var idEnc = Substitute.For<IIdEncryptionService>();
        idEnc.Encrypt(dsrId).Returns("enc-dsr-token-99");

        var handler = new GetDsrExportDownloadQueryHandler(dsrRepo, user, idEncryption: idEnc);
        var result = await handler.Handle(
            new GetDsrExportDownloadQuery(dsrId, tenantId),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.FileName.Should().Contain("enc-dsr-token-99");
        result.Value.FileName.Should().NotContain(dsrId.ToString());
    }

    [Fact]
    public void ComplianceQueries_ImplementIRequireFeatureComplianceEnabled()
    {
        var downloadReport = new DownloadComplianceReportQuery(Guid.NewGuid(), "enc-t", "csv");
        var downloadDsr = new GetDsrExportDownloadQuery(Guid.NewGuid(), Guid.NewGuid());
        var dashboard = new GetComplianceDashboardQuery(Guid.NewGuid());
        var dashboardExport = new ExportComplianceDashboardQuery(Guid.NewGuid(), "pdf");

        downloadReport.Should().BeAssignableTo<IRequireFeature>();
        ((IRequireFeature)downloadReport).RequiredFeatureName.Should().Be("Compliance.Enabled");

        downloadDsr.Should().BeAssignableTo<IRequireFeature>();
        ((IRequireFeature)downloadDsr).RequiredFeatureName.Should().Be("Compliance.Enabled");

        dashboard.Should().BeAssignableTo<IRequireFeature>();
        ((IRequireFeature)dashboard).RequiredFeatureName.Should().Be("Compliance.Enabled");

        dashboardExport.Should().BeAssignableTo<IRequireFeature>();
        ((IRequireFeature)dashboardExport).RequiredFeatureName.Should().Be("Compliance.Enabled");
    }
}
