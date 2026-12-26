using AstraFlow.Assertions;
using Compliance.Application.Abstractions;
using Compliance.Application.Commands.Dsr;
using Compliance.Domain.Entities;
using Compliance.Domain.Enums;
using Compliance.Domain.Interfaces;
using Compliance.Infrastructure.BackgroundJobs;
using Compliance.Infrastructure.Persistence;
using Compliance.Infrastructure.Persistence.Repositories;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Compliance;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.Database;
using Core.Infrastructure.RowLevelSecurity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace Compliance.Application.Tests;

/// <summary>
/// Verifies Compliance background maintenance jobs and cross-tenant repositories
/// activate and restore audited <see cref="RlsElevationScope"/> frames while excluding
/// soft-deleted rows and keeping tenant-scoped DSR mutation queries fail-closed.
/// </summary>
public sealed class ComplianceBackgroundJobRlsElevationTests
{
    private static SqlServerComplianceDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<SqlServerComplianceDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns((Guid?)null);
        return new SqlServerComplianceDbContext(options, new DatabaseOptions(), currentUser);
    }

    [Fact]
    public async Task ConsentExpiryJob_ShouldElevateDuringSweepAndSave_ThenRestoreNone()
    {
        var regId = Guid.NewGuid();
        var purposeId = Guid.NewGuid();
        var snapshot = new ConsentSnapshot
        {
            Id = Guid.NewGuid(),
            TenantId = Guid.NewGuid(),
            SubjectId = Guid.NewGuid(),
            PurposeId = purposeId,
            CurrentAction = ConsentAction.Granted,
            ConsentVersion = "v1.0",
            RequiresReConsent = false,
        };

        var regRepo = Substitute.For<IRegulationProfileRepository>();
        var purposeRepo = Substitute.For<IConsentPurposeRepository>();
        var snapRepo = Substitute.For<IConsentSnapshotRepository>();
        var uow = Substitute.For<IComplianceUnitOfWork>();

        RlsElevationReason? repoReason = null;
        RlsElevationReason? saveReason = null;

        regRepo
            .GetAllActiveAsync(Arg.Any<CancellationToken>())
            .Returns([
                new RegulationProfile
                {
                    Id = regId,
                    Code = "GDPR",
                    CurrentConsentVersion = "v2.0",
                },
            ]);
        purposeRepo
            .GetByRegulationAsync(regId, Arg.Any<CancellationToken>())
            .Returns([
                new ConsentPurpose
                {
                    Id = purposeId,
                    RegulationProfileId = regId,
                    Key = "marketing",
                },
            ]);
        snapRepo
            .GetSnapshotsWithStaleVersionAsync(purposeId, "v2.0", Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                repoReason = RlsElevationScope.AmbientReason;
                return [snapshot];
            });
        uow.SaveChangesAsync(Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                saveReason = RlsElevationScope.AmbientReason;
                return 1;
            });

        var job = new ConsentExpiryJob(
            snapRepo,
            purposeRepo,
            regRepo,
            uow,
            NullLogger<ConsentExpiryJob>.Instance
        );

        RlsElevationScope.AmbientReason.Should().Be(RlsElevationReason.None);
        await job.ExecuteAsync(CancellationToken.None);

        repoReason.Should().Be(RlsElevationReason.BackgroundJob);
        saveReason.Should().Be(RlsElevationReason.BackgroundJob);
        snapshot.RequiresReConsent.Should().BeTrue();
        RlsElevationScope.AmbientReason.Should().Be(RlsElevationReason.None);
    }

    [Fact]
    public async Task ConsentSnapshotRepository_GetSnapshotsWithStaleVersion_ShouldReturnCrossTenantActiveOnly_AndRestoreNone()
    {
        using var db = CreateDbContext();
        var purposeId = Guid.NewGuid();
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();

        db.ConsentSnapshots.AddRange(
            new ConsentSnapshot
            {
                Id = Guid.NewGuid(),
                TenantId = tenantA,
                SubjectId = Guid.NewGuid(),
                PurposeId = purposeId,
                CurrentAction = ConsentAction.Granted,
                ConsentVersion = "v1.0",
                RequiresReConsent = false,
                IsDeleted = false,
            },
            new ConsentSnapshot
            {
                Id = Guid.NewGuid(),
                TenantId = tenantB,
                SubjectId = Guid.NewGuid(),
                PurposeId = purposeId,
                CurrentAction = ConsentAction.Granted,
                ConsentVersion = "v1.0",
                RequiresReConsent = false,
                IsDeleted = false,
            },
            new ConsentSnapshot
            {
                Id = Guid.NewGuid(),
                TenantId = tenantB,
                SubjectId = Guid.NewGuid(),
                PurposeId = purposeId,
                CurrentAction = ConsentAction.Granted,
                ConsentVersion = "v1.0",
                RequiresReConsent = false,
                IsDeleted = true,
            }
        );
        await db.SaveChangesAsync();

        var repo = new ConsentSnapshotRepository(db);
        var stale = await repo.GetSnapshotsWithStaleVersionAsync(purposeId, "v2.0");

        stale.Count.Should().Be(2);
        stale.Select(s => s.TenantId).Distinct().Count().Should().Be(2);
        stale.All(s => !s.IsDeleted).Should().BeTrue();
        RlsElevationScope.AmbientReason.Should().Be(RlsElevationReason.None);
    }

    [Fact]
    public async Task RetentionEnforcementJob_ShouldElevateDuringEvaluationAnonymizationAndSave_ThenRestoreNone()
    {
        var tenantId = Guid.NewGuid();
        var policy = new RetentionPolicy
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Category = RetentionCategory.ConsentRecords,
            RetentionDays = 30,
            ExpiryAction = "Anonymize",
            IsActive = true,
            NextEvaluationAt = DateTime.UtcNow.AddMinutes(-5),
        };

        var policyRepo = Substitute.For<IRetentionPolicyRepository>();
        var execRepo = Substitute.For<IRetentionExecutionRepository>();
        var anonymizer = Substitute.For<IUserDataAnonymizer>();
        var uow = Substitute.For<IComplianceUnitOfWork>();

        RlsElevationReason? fetchReason = null;
        RlsElevationReason? enforceReason = null;
        RlsElevationReason? saveReason = null;

        policyRepo
            .GetDueForEvaluationAsync(500, Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                fetchReason = RlsElevationScope.AmbientReason;
                return [policy];
            });
        anonymizer.ModuleName.Returns("Compliance");
        anonymizer
            .EnforceRetentionPolicyAsync(
                tenantId,
                RetentionCategory.ConsentRecords.ToString(),
                30,
                "Anonymize",
                Arg.Any<CancellationToken>()
            )
            .Returns(_ =>
            {
                enforceReason = RlsElevationScope.AmbientReason;
                return RetentionEnforcementOutcome.Processed(3);
            });
        uow.SaveChangesAsync(Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                saveReason = RlsElevationScope.AmbientReason;
                return 1;
            });

        var job = new RetentionEnforcementJob(
            policyRepo,
            execRepo,
            [anonymizer],
            uow,
            NullLogger<RetentionEnforcementJob>.Instance
        );

        await job.ExecuteAsync(CancellationToken.None);

        fetchReason.Should().Be(RlsElevationReason.BackgroundJob);
        enforceReason.Should().Be(RlsElevationReason.BackgroundJob);
        saveReason.Should().Be(RlsElevationReason.BackgroundJob);
        RlsElevationScope.AmbientReason.Should().Be(RlsElevationReason.None);
    }

    [Fact]
    public async Task RetentionPolicyRepository_GetDueForEvaluation_ShouldExcludeTemplatesAndDeleted_AndRestoreNone()
    {
        using var db = CreateDbContext();
        var dueAt = DateTime.UtcNow.AddHours(-1);

        db.RetentionPolicies.AddRange(
            new RetentionPolicy
            {
                Id = Guid.NewGuid(),
                TenantId = null,
                Category = RetentionCategory.ConsentRecords,
                IsActive = true,
                IsDeleted = false,
                NextEvaluationAt = dueAt,
            },
            new RetentionPolicy
            {
                Id = Guid.NewGuid(),
                TenantId = Guid.NewGuid(),
                Category = RetentionCategory.ConsentRecords,
                IsActive = true,
                IsDeleted = true,
                NextEvaluationAt = dueAt,
            },
            new RetentionPolicy
            {
                Id = Guid.NewGuid(),
                TenantId = Guid.NewGuid(),
                Category = RetentionCategory.ConsentRecords,
                IsActive = true,
                IsDeleted = false,
                NextEvaluationAt = dueAt,
            }
        );
        await db.SaveChangesAsync();

        var repo = new RetentionPolicyRepository(db);
        var due = await repo.GetDueForEvaluationAsync(10);

        due.Count.Should().Be(1);
        due[0].TenantId.Should().NotBeNull();
        due[0].IsDeleted.Should().BeFalse();
        RlsElevationScope.AmbientReason.Should().Be(RlsElevationReason.None);
    }

    [Fact]
    public async Task CancelDsrCommandHandler_ShouldNotElevateForTenantScopedCaller_AndShouldElevateForPlatformCaller()
    {
        var tenantA = Guid.NewGuid();
        var dsrId = Guid.NewGuid();
        var dsrRepo = Substitute.For<IDataSubjectRequestRepository>();
        var uow = Substitute.For<IComplianceUnitOfWork>();

        RlsElevationReason? observedReason = null;
        dsrRepo
            .GetWithHistoryForUpdateAsync(dsrId, Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                observedReason = RlsElevationScope.AmbientReason;
                return new DataSubjectRequest
                {
                    Id = dsrId,
                    TenantId = tenantA,
                    Status = DsrStatus.Pending,
                    RequestType = DsrRequestType.Export,
                    SubjectId = Guid.NewGuid(),
                    SubjectEmail = "a@example.test",
                    Deadline = DateTime.UtcNow.AddDays(10),
                };
            });

        var tenantUser = Substitute.For<ICurrentUser>();
        tenantUser.TenantId.Returns(tenantA);
        tenantUser.EffectiveTenantId.Returns(tenantA);
        tenantUser.ClaimTenantId.Returns(tenantA);
        tenantUser.IsSuperAdmin.Returns(false);
        tenantUser.IsSystemProtectedAdmin.Returns(false);

        var tenantHandler = new CancelDsrCommandHandler(
            dsrRepo,
            uow,
            tenantUser,
            new RlsElevationScope()
        );
        var tenantRes = await tenantHandler.Handle(
            new CancelDsrCommand(dsrId, Guid.NewGuid(), "test"),
            CancellationToken.None
        );
        tenantRes.IsSuccess.Should().BeTrue();
        observedReason.Should().Be(RlsElevationReason.None);

        var platformUser = Substitute.For<ICurrentUser>();
        platformUser.IsSuperAdmin.Returns(true);
        platformUser.TenantId.Returns((Guid?)null);

        var platformHandler = new CancelDsrCommandHandler(
            dsrRepo,
            uow,
            platformUser,
            new RlsElevationScope()
        );
        await platformHandler.Handle(
            new CancelDsrCommand(dsrId, Guid.NewGuid(), "platform"),
            CancellationToken.None
        );
        observedReason.Should().Be(RlsElevationReason.ComplianceDsr);
        RlsElevationScope.AmbientReason.Should().Be(RlsElevationReason.None);
    }

    [Fact]
    public async Task DataSubjectRequestRepository_GetWithHistoryForUpdate_ShouldLeaveAmbientElevationUnchanged()
    {
        using var db = CreateDbContext();
        var dsrId = Guid.NewGuid();
        db.DataSubjectRequests.Add(
            new DataSubjectRequest
            {
                Id = dsrId,
                TenantId = Guid.NewGuid(),
                Status = DsrStatus.Pending,
                RequestType = DsrRequestType.Export,
                SubjectId = Guid.NewGuid(),
                SubjectEmail = "s@example.test",
                Deadline = DateTime.UtcNow.AddDays(10),
                IsDeleted = false,
            }
        );
        await db.SaveChangesAsync();

        var repo = new DataSubjectRequestRepository(db);
        RlsElevationScope.AmbientReason.Should().Be(RlsElevationReason.None);
        var found = await repo.GetWithHistoryForUpdateAsync(dsrId);

        found.Should().NotBeNull();
        RlsElevationScope.AmbientReason.Should().Be(RlsElevationReason.None);
    }
}
