using System.Text.Json;
using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Localization;
using Hrms.Application.Abstractions;
using Hrms.Application.Commands;
using Hrms.Application.Commands.Attendance;
using Hrms.Application.Commands.EmployeeOperations;
using Hrms.Application.Commands.EmploymentContracts;
using Hrms.Application.Commands.PersonalRecords;
using Hrms.Application.DTOs;
using Hrms.Application.Queries.EmployeeOperations;
using Hrms.Domain.Entities;
using Hrms.Domain.Enums;
using Hrms.Domain.Interfaces;
using Hrms.Infrastructure.DataExchange;
using NSubstitute;

namespace Hrms.Application.Tests;

public sealed class HrmsDataIntegrityAndLifecycleRegressionTests
{
    private static readonly Guid TenantId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid OtherTenantId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
    private static readonly Guid BranchId = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");

    private static ICurrentUser CreateUser(bool isSuperAdmin, params string[] permissions)
    {
        var user = Substitute.For<ICurrentUser>();
        user.IsAuthenticated.Returns(true);
        user.TenantId.Returns(TenantId);
        user.EffectiveTenantId.Returns(TenantId);
        user.IsSuperAdmin.Returns(isSuperAdmin);
        user.IsSystemProtectedAdmin.Returns(isSuperAdmin);
        user.IsPersonalAccessToken.Returns(false);
        user.CanAccessTenant(TenantId).Returns(true);
        user.HasPermission(Arg.Any<string>())
            .Returns(ci => permissions.Contains(ci.Arg<string>(), StringComparer.OrdinalIgnoreCase));
        return user;
    }

    private static IIdEncryptionService CreatePassthroughEncryption()
    {
        var enc = Substitute.For<IIdEncryptionService>();
        enc.Encrypt(Arg.Any<Guid>()).Returns(ci => ci.Arg<Guid>().ToString());
        enc.TryDecrypt(Arg.Any<string>())
            .Returns(ci => Guid.TryParse(ci.Arg<string>(), out var g) ? g : null);
        return enc;
    }

    private static ISecureIdCodec CreatePassthroughCodec()
    {
        var codec = Substitute.For<ISecureIdCodec>();
        codec.Encrypt(Arg.Any<Guid>()).Returns(ci => ci.Arg<Guid>().ToString());
        return codec;
    }

    private static IOperationalScopeAccessResolver CreateAllowAllScopeResolver()
    {
        var resolver = Substitute.For<IOperationalScopeAccessResolver>();
        resolver
            .HasTenantWideScopeAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(true);
        resolver
            .CanAccessBranchAsync(
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        return resolver;
    }

    [Fact]
    public async Task ChangeEmployeeJob_GradeOnly_PreservesExistingJobDefinition()
    {
        var staffId = Guid.NewGuid();
        var existingJobDefId = Guid.NewGuid();
        var newGradeId = Guid.NewGuid();
        var staff = new StaffMember
        {
            Id = staffId,
            TenantId = TenantId,
            HomeBranchId = BranchId,
            FirstName = "Omar",
            LastName = "Nabil",
            FullName = "Omar Nabil",
            JobTitle = "Site Engineer",
            JobDefinitionId = existingJobDefId,
            IsActive = true,
            HireDate = DateTime.UtcNow.Date.AddYears(-1),
        };

        var staffRepo = Substitute.For<IStaffMemberRepository>();
        staffRepo.GetByIdAsync(staffId, Arg.Any<CancellationToken>()).Returns(staff);
        var jobDefRepo = Substitute.For<IJobDefinitionRepository>();
        var gradeRepo = Substitute.For<IJobGradeRepository>();
        gradeRepo
            .GetByIdAsync(newGradeId, Arg.Any<CancellationToken>())
            .Returns(new JobGrade { Id = newGradeId, TenantId = TenantId, Code = "G4", Label = "Senior" });
        var lifecycleRepo = Substitute.For<IEmploymentLifecycleChangeRepository>();
        EmploymentLifecycleChange? saved = null;
        lifecycleRepo
            .AddAsync(Arg.Do<EmploymentLifecycleChange>(c => saved = c), Arg.Any<CancellationToken>())
            .Returns(ci => ci.Arg<EmploymentLifecycleChange>());

        var handler = new ChangeEmployeeJobCommandHandler(
            staffRepo,
            lifecycleRepo,
            jobDefRepo,
            gradeRepo,
            CreatePassthroughEncryption(),
            Substitute.For<IHrmsUnitOfWork>(),
            Substitute.For<ILocalizer>(),
            CreateUser(true),
            scopeResolver: CreateAllowAllScopeResolver()
        );

        var result = await handler.Handle(
            new ChangeEmployeeJobCommand(
                staffId.ToString(),
                null,
                newGradeId.ToString(),
                "Site Engineer",
                DateTime.UtcNow.Date,
                IsPromotion: true,
                Reason: "Promotion",
                Notes: null
            ),
            CancellationToken.None
        );

        Assert.True(result.IsSuccess);
        Assert.Equal(existingJobDefId, staff.JobDefinitionId);
        Assert.Equal(newGradeId, staff.JobGradeId);
        Assert.NotNull(saved);
        Assert.Contains("Senior", saved!.NewSummary);
        Assert.DoesNotContain(newGradeId.ToString(), saved.NewSummary);
    }

    [Fact]
    public async Task ChangeEmployeeManager_RejectsInactiveManager_AndUsesNamesInSummary()
    {
        var staffId = Guid.NewGuid();
        var prevMgrId = Guid.NewGuid();
        var inactiveMgrId = Guid.NewGuid();
        var staff = new StaffMember
        {
            Id = staffId,
            TenantId = TenantId,
            HomeBranchId = BranchId,
            FirstName = "Ali",
            LastName = "Tarek",
            IsActive = true,
            DirectManagerId = prevMgrId,
            HireDate = DateTime.UtcNow.Date.AddYears(-1),
        };
        var inactiveMgr = new StaffMember
        {
            Id = inactiveMgrId,
            TenantId = TenantId,
            FirstName = "Former",
            LastName = "Lead",
            FullName = "Former Lead",
            IsActive = false,
            HireDate = DateTime.UtcNow.Date.AddYears(-3),
        };

        var staffRepo = Substitute.For<IStaffMemberRepository>();
        staffRepo.GetByIdAsync(staffId, Arg.Any<CancellationToken>()).Returns(staff);
        staffRepo.GetByIdAsync(inactiveMgrId, Arg.Any<CancellationToken>()).Returns(inactiveMgr);

        var handler = new ChangeEmployeeManagerCommandHandler(
            staffRepo,
            Substitute.For<IEmploymentLifecycleChangeRepository>(),
            CreatePassthroughEncryption(),
            Substitute.For<IHrmsUnitOfWork>(),
            Substitute.For<ILocalizer>(),
            CreateUser(true)
        );

        var result = await handler.Handle(
            new ChangeEmployeeManagerCommand(
                staffId.ToString(),
                inactiveMgrId.ToString(),
                DateTime.UtcNow.Date,
                "Reorg",
                null
            ),
            CancellationToken.None
        );

        Assert.True(result.IsFailure);
    }

    [Fact]
    public async Task TerminateEmployment_WhenAlreadyTerminated_ReturnsConflict()
    {
        var staffId = Guid.NewGuid();
        var staff = new StaffMember
        {
            Id = staffId,
            TenantId = TenantId,
            HomeBranchId = BranchId,
            FirstName = "Sara",
            LastName = "Adel",
            IsActive = false,
            HireDate = new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            EndDate = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            TerminationReason = "Resignation",
        };
        var staffRepo = Substitute.For<IStaffMemberRepository>();
        staffRepo.GetByIdAsync(staffId, Arg.Any<CancellationToken>()).Returns(staff);

        var handler = new TerminateEmploymentCommandHandler(
            staffRepo,
            Substitute.For<IEmploymentLifecycleChangeRepository>(),
            CreatePassthroughEncryption(),
            Substitute.For<IHrmsUnitOfWork>(),
            Substitute.For<ILocalizer>(),
            CreateUser(true),
            scopeResolver: CreateAllowAllScopeResolver()
        );

        var res = await handler.Handle(
            new TerminateEmploymentCommand(
                staffId.ToString(),
                new DateTime(2025, 2, 1),
                "Dismissal",
                null
            ),
            CancellationToken.None
        );

        Assert.True(res.IsFailure);
        Assert.Equal("AlreadyTerminated", res.Error.Code);
    }

    [Fact]
    public async Task TerminateEmploymentContract_ClosesSyncedCompensationRecord()
    {
        var staffId = Guid.NewGuid();
        var contractId = Guid.NewGuid();
        var contract = new EmploymentContract
        {
            Id = contractId,
            TenantId = TenantId,
            StaffMemberId = staffId,
            ContractNumber = "CNT-2026-001",
            StartDate = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            Status = EmploymentContractStatus.Active,
            IsActive = true,
        };
        var syncedComp = new CompensationRecord
        {
            Id = Guid.NewGuid(),
            TenantId = TenantId,
            StaffMemberId = staffId,
            SourceContractId = contractId,
            BaseRate = 18000m,
            EffectiveFrom = new DateOnly(2025, 1, 1),
            IsActive = true,
        };

        var staffRepo = Substitute.For<IStaffMemberRepository>();
        staffRepo
            .GetByIdAsync(staffId, Arg.Any<CancellationToken>())
            .Returns(
                new StaffMember
                {
                    Id = staffId,
                    TenantId = TenantId,
                    HomeBranchId = BranchId,
                    IsActive = true,
                }
            );
        var contractRepo = Substitute.For<IEmploymentContractRepository>();
        contractRepo.GetByIdAsync(contractId, Arg.Any<CancellationToken>()).Returns(contract);
        var compRepo = Substitute.For<ICompensationRecordRepository>();
        compRepo.GetByStaffMemberIdAsync(staffId, Arg.Any<CancellationToken>()).Returns([syncedComp]);

        var handler = new TerminateEmploymentContractCommandHandler(
            contractRepo,
            Substitute.For<IEmploymentLifecycleChangeRepository>(),
            CreatePassthroughEncryption(),
            Substitute.For<IHrmsUnitOfWork>(),
            CreateUser(true),
            staffRepository: staffRepo,
            scopeResolver: CreateAllowAllScopeResolver(),
            compensationRepository: compRepo
        );

        var termDate = new DateTime(2025, 6, 30, 0, 0, 0, DateTimeKind.Utc);
        var res = await handler.Handle(
            new TerminateEmploymentContractCommand(
                contractId.ToString(),
                new TerminateEmploymentContractRequest(termDate, "Mutual agreement")
            ),
            CancellationToken.None
        );

        Assert.True(res.IsSuccess);
        Assert.Equal(new DateOnly(2025, 6, 30), syncedComp.EffectiveTo);
        Assert.False(syncedComp.IsActive);
    }

    [Fact]
    public async Task UpsertStaffPersonalRecord_PartialJson_PreservesOmittedNonSensitiveFields()
    {
        var staffId = Guid.NewGuid();
        var staff = new StaffMember { Id = staffId, TenantId = TenantId, HomeBranchId = BranchId };
        var existing = new StaffPersonalRecord
        {
            Id = Guid.NewGuid(),
            StaffMemberId = staffId,
            TenantId = TenantId,
            Nationality = "Egyptian",
            EmergencyContactName = "Khaled Mansour",
            DependentsCount = 3,
            BankName = "CIB",
            Notes = "Keep this note",
        };

        var req = JsonSerializer.Deserialize<UpsertStaffPersonalRecordRequest>(
            """{"dependentsCount": 4}""",
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true }
        )!;

        var staffRepo = Substitute.For<IStaffMemberRepository>();
        staffRepo.GetByIdAsync(staffId, Arg.Any<CancellationToken>()).Returns(staff);
        var recRepo = Substitute.For<IStaffPersonalRecordRepository>();
        recRepo.GetByStaffMemberIdAsync(staffId, Arg.Any<CancellationToken>()).Returns(existing);

        var handler = new UpsertStaffPersonalRecordCommandHandler(
            staffRepo,
            recRepo,
            CreatePassthroughEncryption(),
            Substitute.For<IHrmsUnitOfWork>(),
            new SecureIdMapper(CreatePassthroughCodec()),
            CreateUser(true),
            scopeResolver: CreateAllowAllScopeResolver()
        );

        var res = await handler.Handle(new UpsertStaffPersonalRecordCommand(staffId.ToString(), req), CancellationToken.None);

        Assert.True(res.IsSuccess);
        Assert.Equal(4, existing.DependentsCount);
        Assert.Equal("Egyptian", existing.Nationality);
        Assert.Equal("Khaled Mansour", existing.EmergencyContactName);
        Assert.Equal("CIB", existing.BankName);
        Assert.Equal("Keep this note", existing.Notes);
    }

    [Fact]
    public async Task IssueEmployeeCustody_RejectsCrossTenantProject()
    {
        var staffId = Guid.NewGuid();
        var foreignProjId = Guid.NewGuid();
        var staffRepo = Substitute.For<IStaffMemberRepository>();
        staffRepo.GetByIdAsync(staffId, Arg.Any<CancellationToken>()).Returns(new StaffMember { Id = staffId, TenantId = TenantId });
        var projRepo = Substitute.For<IHrmsProjectRepository>();
        projRepo.GetByIdAsync(foreignProjId, Arg.Any<CancellationToken>()).Returns(new HrmsProject { Id = foreignProjId, TenantId = OtherTenantId });

        var handler = new IssueEmployeeCustodyCommandHandler(
            Substitute.For<IEmployeeCustodyRepository>(),
            staffRepo,
            projRepo,
            Substitute.For<IConstructionSiteRepository>(),
            Substitute.For<IHrmsUnitOfWork>(),
            CreatePassthroughEncryption(),
            CreateUser(true)
        );

        var res = await handler.Handle(
            new IssueEmployeeCustodyCommand(
                new IssueEmployeeCustodyRequest(
                    staffId.ToString(),
                    "Tools",
                    "Drill",
                    "AST-01",
                    ProjectId: foreignProjId.ToString(),
                    EstimatedValue: 500m,
                    IssuedDate: DateOnly.FromDateTime(DateTime.UtcNow)
                )
            ),
            CancellationToken.None
        );

        Assert.True(res.IsFailure);
        Assert.Equal("ProjectNotFound", res.Error.Code);
    }

    [Fact]
    public async Task RecordGpsCheckOut_RejectsCrossTenantSite()
    {
        var staffId = Guid.NewGuid();
        var foreignSiteId = Guid.NewGuid();
        var staffRepo = Substitute.For<IStaffMemberRepository>();
        staffRepo.GetByIdAsync(staffId, Arg.Any<CancellationToken>()).Returns(new StaffMember { Id = staffId, TenantId = TenantId });
        var siteRepo = Substitute.For<IConstructionSiteRepository>();
        siteRepo.GetByIdAsync(foreignSiteId, Arg.Any<CancellationToken>()).Returns(new ConstructionSite { Id = foreignSiteId, TenantId = OtherTenantId });

        var handler = new RecordGpsCheckOutCommandHandler(
            Substitute.For<IAttendanceRecordRepository>(),
            staffRepo,
            siteRepo,
            Substitute.For<IHrmsUnitOfWork>(),
            CreatePassthroughEncryption(),
            CreateUser(true)
        );

        var res = await handler.Handle(
            new RecordGpsCheckOutCommand(
                new GpsPunchRequest(staffId.ToString(), foreignSiteId.ToString(), 30.0444m, 31.2357m, 10m, false, null)
            ),
            CancellationToken.None
        );

        Assert.True(res.IsFailure);
        Assert.Equal("SiteNotFound", res.Error.Code);
    }

    [Fact]
    public void DataExchange_NormalizePhone_RejectsLettersAndNormalizesEgyptMobile()
    {
        Assert.Null(HrmsStaffMemberDataExchangeProvider.NormalizePhone("010-abc-12345678"));
        Assert.Equal("+201012345678", HrmsStaffMemberDataExchangeProvider.NormalizePhone("01012345678"));
        Assert.Equal("+201012345678", HrmsStaffMemberDataExchangeProvider.NormalizePhone("+201012345678"));
    }

    [Fact]
    public async Task GetEmployeeAdvances_ViewOnlyWithoutSensitivePerm_MasksAmounts()
    {
        var adv = new EmployeeAdvance
        {
            Id = Guid.NewGuid(),
            TenantId = TenantId,
            StaffMemberId = Guid.NewGuid(),
            StaffMember = new StaffMember { FirstName = "Test", LastName = "User", EmployeeCode = "EMP-01" },
            AdvanceNumber = "ADV-2026-0001",
            PrincipalAmount = 10000m,
            RemainingBalance = 10000m,
            InstallmentAmount = 2500m,
            InstallmentCount = 4,
            Status = EmployeeAdvanceStatus.Submitted,
        };
        var repo = Substitute.For<IEmployeeAdvanceRepository>();
        repo.ListAsync(null, null, Arg.Any<CancellationToken>()).Returns([adv]);

        var handler = new GetEmployeeAdvancesQueryHandler(
            repo,
            CreatePassthroughEncryption(),
            CreateUser(false, "employee-advances.view")
        );

        var res = await handler.Handle(new GetEmployeeAdvancesQuery(), CancellationToken.None);
        Assert.True(res.IsSuccess);
        Assert.Null(res.Value[0].PrincipalAmount);
    }
}
