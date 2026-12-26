using AstraFlow.Assertions;
using Compliance.Application.Abstractions;
using Compliance.Application.Commands.Dsr;
using Compliance.Domain.Entities;
using Compliance.Domain.Enums;
using Compliance.Domain.Interfaces;
using Compliance.Infrastructure.BackgroundJobs;
using Compliance.Infrastructure.Persistence;
using Compliance.Infrastructure.Providers;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Compliance;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using CoreSubjectType = Core.Application.Abstractions.Compliance.SubjectType;
using SubjectType = Compliance.Domain.Enums.SubjectType;

namespace Compliance.Application.Tests;

/// <summary>
/// Verifies Compliance DSR tenant isolation, cross-tenant submission/execution refusal,
/// protected-administrator erasure/restriction blocks, and Compliance provider scoping.
/// </summary>
public sealed class ComplianceDsrTenantIsolationTests
{
    private readonly IDataSubjectRequestRepository _dsrRepo =
        Substitute.For<IDataSubjectRequestRepository>();
    private readonly IRegulationProfileRepository _regulationRepo =
        Substitute.For<IRegulationProfileRepository>();
    private readonly IComplianceUnitOfWork _uow = Substitute.For<IComplianceUnitOfWork>();
    private readonly IIdEncryptionService _enc = Substitute.For<IIdEncryptionService>();
    private readonly IFeatureChecker _featureChecker = Substitute.For<IFeatureChecker>();
    private readonly IDsrSubjectOwnershipVerifier _ownershipVerifier =
        Substitute.For<IDsrSubjectOwnershipVerifier>();

    private SubmitDsrCommandHandler CreateSubmitHandler()
    {
        _featureChecker
            .GetLimitAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(-1);
        _regulationRepo
            .GetByCodeAsync("GDPR", Arg.Any<CancellationToken>())
            .Returns(
                new RegulationProfile
                {
                    Id = Guid.NewGuid(),
                    Code = "GDPR",
                    DsrDeadlineDays = 30,
                }
            );
        _enc.Encrypt(Arg.Any<Guid>()).Returns("enc-dsr-id");
        return new SubmitDsrCommandHandler(
            _dsrRepo,
            _regulationRepo,
            _uow,
            _enc,
            _featureChecker,
            _ownershipVerifier
        );
    }

    [Fact]
    public async Task SubmitDsr_ShouldRejectCrossTenantSubject_WithNotFound()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var victimUserId = Guid.NewGuid();
        _ownershipVerifier
            .VerifySubjectAsync(
                victimUserId,
                CoreSubjectType.CustomerAccount,
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new DsrSubjectOwnershipResult(
                    Exists: true,
                    HomeTenantId: tenantB,
                    IsProtectedAdmin: false
                )
            );

        var result = await CreateSubmitHandler()
            .Handle(
                new SubmitDsrCommand(
                    tenantA,
                    SubjectType.CustomerAccount,
                    victimUserId,
                    "victim@b.test",
                    DsrRequestType.Erasure,
                    "GDPR",
                    null
                ),
                CancellationToken.None
            );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Contain("NotFound");
        await _dsrRepo
            .DidNotReceive()
            .AddAsync(Arg.Any<DataSubjectRequest>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SubmitDsr_ShouldRejectPlatformAdminSubject_WhenRequestedByTenantCaller()
    {
        var tenantA = Guid.NewGuid();
        var platformAdminId = Guid.NewGuid();
        _ownershipVerifier
            .VerifySubjectAsync(platformAdminId, CoreSubjectType.User, Arg.Any<CancellationToken>())
            .Returns(
                new DsrSubjectOwnershipResult(
                    Exists: true,
                    HomeTenantId: null,
                    IsProtectedAdmin: true
                )
            );

        var result = await CreateSubmitHandler()
            .Handle(
                new SubmitDsrCommand(
                    tenantA,
                    SubjectType.User,
                    platformAdminId,
                    "root@scripe.org",
                    DsrRequestType.Export,
                    "GDPR",
                    null
                ),
                CancellationToken.None
            );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Contain("NotFound");
    }

    [Theory]
    [InlineData(DsrRequestType.Erasure)]
    [InlineData(DsrRequestType.Restriction)]
    public async Task SubmitDsr_ShouldForbidProtectedAdminErasureOrRestriction_EvenForPlatformCaller(
        DsrRequestType requestType
    )
    {
        var protectedAdminId = Guid.NewGuid();
        _ownershipVerifier
            .VerifySubjectAsync(
                protectedAdminId,
                CoreSubjectType.User,
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new DsrSubjectOwnershipResult(
                    Exists: true,
                    HomeTenantId: null,
                    IsProtectedAdmin: true
                )
            );

        var result = await CreateSubmitHandler()
            .Handle(
                new SubmitDsrCommand(
                    null,
                    SubjectType.User,
                    protectedAdminId,
                    "root@scripe.org",
                    requestType,
                    "GDPR",
                    null
                ),
                CancellationToken.None
            );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
        await _dsrRepo
            .DidNotReceive()
            .AddAsync(Arg.Any<DataSubjectRequest>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ReviewDsr_ShouldRejectNonPlatformTenantlessCaller_OnGlobalDsr()
    {
        var dsrId = Guid.NewGuid();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns((Guid?)null);
        currentUser.EffectiveTenantId.Returns((Guid?)null);
        currentUser.ClaimTenantId.Returns((Guid?)null);
        currentUser.IsSuperAdmin.Returns(false);
        currentUser.IsSystemProtectedAdmin.Returns(false);

        _dsrRepo
            .GetWithHistoryForUpdateAsync(dsrId, Arg.Any<CancellationToken>())
            .Returns(
                new DataSubjectRequest
                {
                    Id = dsrId,
                    TenantId = null,
                    Status = DsrStatus.Pending,
                    RequestType = DsrRequestType.Export,
                    SubjectId = Guid.NewGuid(),
                    SubjectEmail = "global@scripe.org",
                    Deadline = DateTime.UtcNow.AddDays(30),
                }
            );

        var handler = new ReviewDsrCommandHandler(_dsrRepo, _uow, currentUser);
        var result = await handler.Handle(
            new ReviewDsrCommand(dsrId, true, Guid.NewGuid(), "approve"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Contain("NotFound");
    }

    [Fact]
    public async Task DsrExecutionJob_ShouldBlockAndRejectCrossTenantDsr_WithoutCallingProviders()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var victimId = Guid.NewGuid();
        var dsr = new DataSubjectRequest
        {
            Id = Guid.NewGuid(),
            TenantId = tenantA,
            SubjectId = victimId,
            SubjectType = SubjectType.CustomerAccount,
            SubjectEmail = "victim@b.test",
            RequestType = DsrRequestType.Export,
            Status = DsrStatus.Approved,
            Deadline = DateTime.UtcNow.AddDays(10),
        };

        _dsrRepo.GetApprovedForExecutionAsync(50, Arg.Any<CancellationToken>()).Returns([dsr]);
        _ownershipVerifier
            .VerifySubjectAsync(
                victimId,
                CoreSubjectType.CustomerAccount,
                Arg.Any<CancellationToken>()
            )
            .Returns(new DsrSubjectOwnershipResult(true, tenantB, false));

        var provider = Substitute.For<IUserDataProvider>();
        provider.ModuleName.Returns("MockModule");
        var moduleExecRepo = Substitute.For<IDsrModuleExecutionRepository>();

        var job = new DsrExecutionJob(
            _dsrRepo,
            moduleExecRepo,
            [provider],
            [],
            [],
            _ownershipVerifier,
            _uow,
            NullLogger<DsrExecutionJob>.Instance
        );

        await job.ExecuteAsync(CancellationToken.None);

        dsr.Status.Should().Be(DsrStatus.Rejected);
        await provider
            .DidNotReceiveWithAnyArgs()
            .ExportUserDataAsync(default, default, default, default);
    }

    [Fact]
    public async Task ComplianceUserDataProvider_ShouldIsolateExportStrictlyToRequestedTenant()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var sharedSubjectId = Guid.NewGuid();

        var options = new DbContextOptionsBuilder<SqlServerComplianceDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        var bgUser = Substitute.For<ICurrentUser>();
        bgUser.TenantId.Returns((Guid?)null);

        using var db = new SqlServerComplianceDbContext(options, new DatabaseOptions(), bgUser);
        db.DataSubjectRequests.AddRange(
            new DataSubjectRequest
            {
                Id = Guid.NewGuid(),
                TenantId = tenantA,
                SubjectId = sharedSubjectId,
                SubjectType = SubjectType.CustomerAccount,
                SubjectEmail = "tenant-a@example.test",
                RequestType = DsrRequestType.Export,
                Status = DsrStatus.Pending,
                Deadline = DateTime.UtcNow.AddDays(30),
            },
            new DataSubjectRequest
            {
                Id = Guid.NewGuid(),
                TenantId = tenantB,
                SubjectId = sharedSubjectId,
                SubjectType = SubjectType.CustomerAccount,
                SubjectEmail = "secret-tenant-b@example.test",
                RequestType = DsrRequestType.Export,
                Status = DsrStatus.Pending,
                Deadline = DateTime.UtcNow.AddDays(30),
            }
        );
        await db.SaveChangesAsync();

        var provider = new ComplianceUserDataProvider(
            db,
            NullLogger<ComplianceUserDataProvider>.Instance
        );
        var section = await provider.ExportUserDataAsync(
            sharedSubjectId,
            CoreSubjectType.CustomerAccount,
            tenantA,
            CancellationToken.None
        );
        var json = System.Text.Json.JsonSerializer.Serialize(section.Data);

        json.Should().Contain("tenant-a@example.test");
        json.Should().NotContain("secret-tenant-b@example.test");
    }
}
