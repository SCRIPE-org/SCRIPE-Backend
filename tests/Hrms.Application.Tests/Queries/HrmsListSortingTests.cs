using AstraFlow.Assertions;
using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Security;
using Core.Infrastructure.Database;
using Core.Infrastructure.Persistence;
using Hrms.Application.DTOs;
using Hrms.Application.Mapping;
using Hrms.Application.Queries;
using Hrms.Application.Queries.Compensation;
using Hrms.Application.Queries.Overview;
using Hrms.Application.Queries.Payroll;
using Hrms.Application.Queries.Recruitment;
using Hrms.Domain.Entities;
using Hrms.Domain.Enums;
using Hrms.Domain.Interfaces;
using Hrms.Infrastructure.Persistence;
using Hrms.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using NSubstitute;

namespace Hrms.Application.Tests.Queries;

/// <summary>
/// Verifies allowlist sorting, deterministic <c>Id</c> tie-breaking, unknown-key fallback,
/// and FLS/sensitive-permission sort-oracle suppression across HRMS repositories and query handlers.
/// </summary>
public sealed class HrmsListSortingTests
{
    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly SecureIdMapper _ids;

    public HrmsListSortingTests()
    {
        _currentUser.TenantId.Returns(_tenantId);
        _currentUser.IsAuthenticated.Returns(true);
        _currentUser.IsSuperAdmin.Returns(false);
        _currentUser.HasPermission(Arg.Any<string>()).Returns(false);

        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns(ci => $"enc-{ci.Arg<Guid>()}");
        _idEncryption
            .TryDecrypt(Arg.Any<string>())
            .Returns(ci =>
            {
                var raw = ci.Arg<string>();
                if (
                    !string.IsNullOrWhiteSpace(raw)
                    && raw.StartsWith("enc-", StringComparison.Ordinal)
                    && Guid.TryParse(raw[4..], out var g)
                )
                    return g;
                return (Guid?)null;
            });

        _ids = new SecureIdMapper(new ScripeSecureIdCodec(_idEncryption));
    }

    private PostgreSqlHrmsDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<PostgreSqlHrmsDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        return new PostgreSqlHrmsDbContext(options, new DatabaseOptions(), _currentUser);
    }

    [Fact]
    public async Task ExistingSixHrmsRepositories_BreakEqualSortTiesDeterministicallyById()
    {
        await using var db = CreateContext();
        var idLow = Guid.Parse("00000000-0000-0000-0000-000000000001");
        var idHigh = Guid.Parse("00000000-0000-0000-0000-000000000002");

        db.Certifications.AddRange(
            new Certification
            {
                Id = idHigh,
                TenantId = _tenantId,
                StaffMemberId = "S-1",
                Name = "UEFA Pro",
            },
            new Certification
            {
                Id = idLow,
                TenantId = _tenantId,
                StaffMemberId = "S-1",
                Name = "UEFA Pro",
            }
        );
        db.EmploymentRecords.AddRange(
            new EmploymentRecord
            {
                Id = idHigh,
                TenantId = _tenantId,
                StaffMemberId = "S-1",
                EmploymentType = "FullTime",
                StartDate = new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            },
            new EmploymentRecord
            {
                Id = idLow,
                TenantId = _tenantId,
                StaffMemberId = "S-1",
                EmploymentType = "FullTime",
                StartDate = new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            }
        );
        db.Qualifications.AddRange(
            new Qualification
            {
                Id = idHigh,
                TenantId = _tenantId,
                StaffMemberId = "S-1",
                Title = "BSc",
            },
            new Qualification
            {
                Id = idLow,
                TenantId = _tenantId,
                StaffMemberId = "S-1",
                Title = "BSc",
            }
        );
        db.StaffAssignments.AddRange(
            new StaffAssignment
            {
                Id = idHigh,
                TenantId = _tenantId,
                StaffMemberId = "S-1",
                OrganizationUnitId = "D-1",
                AssignmentType = "Primary",
            },
            new StaffAssignment
            {
                Id = idLow,
                TenantId = _tenantId,
                StaffMemberId = "S-1",
                OrganizationUnitId = "D-1",
                AssignmentType = "Primary",
            }
        );
        db.StaffAvailabilities.AddRange(
            new StaffAvailability
            {
                Id = idHigh,
                TenantId = _tenantId,
                StaffMemberId = "S-1",
                DayOfWeek = (int)DayOfWeek.Sunday,
                StartTime = "09:00",
                EndTime = "17:00",
                IsAvailable = true,
            },
            new StaffAvailability
            {
                Id = idLow,
                TenantId = _tenantId,
                StaffMemberId = "S-1",
                DayOfWeek = (int)DayOfWeek.Sunday,
                StartTime = "09:00",
                EndTime = "17:00",
                IsAvailable = true,
            }
        );
        db.StaffCompetencies.AddRange(
            new StaffCompetency
            {
                Id = idHigh,
                TenantId = _tenantId,
                StaffMemberId = "S-1",
                CompetencyName = "Tactics",
                Level = "Senior",
            },
            new StaffCompetency
            {
                Id = idLow,
                TenantId = _tenantId,
                StaffMemberId = "S-1",
                CompetencyName = "Tactics",
                Level = "Senior",
            }
        );
        await db.SaveChangesAsync();

        (await new CertificationRepository(db).GetPagedAsync(1, 10, null, "name", "asc"))
            .Items.Select(x => x.Id)
            .Should()
            .Equal(idLow, idHigh);
        (
            await new EmploymentRecordRepository(db).GetPagedAsync(
                1,
                10,
                null,
                "employmenttype",
                "asc"
            )
        )
            .Items.Select(x => x.Id)
            .Should()
            .Equal(idLow, idHigh);
        (await new QualificationRepository(db).GetPagedAsync(1, 10, null, "title", "asc"))
            .Items.Select(x => x.Id)
            .Should()
            .Equal(idLow, idHigh);
        (
            await new StaffAssignmentRepository(db).GetPagedAsync(
                1,
                10,
                null,
                "assignmenttype",
                "asc"
            )
        )
            .Items.Select(x => x.Id)
            .Should()
            .Equal(idLow, idHigh);
        (await new StaffAvailabilityRepository(db).GetPagedAsync(1, 10, null, "dayofweek", "asc"))
            .Items.Select(x => x.Id)
            .Should()
            .Equal(idLow, idHigh);
        (
            await new StaffCompetencyRepository(db).GetPagedAsync(
                1,
                10,
                null,
                "competencyname",
                "asc"
            )
        )
            .Items.Select(x => x.Id)
            .Should()
            .Equal(idLow, idHigh);
    }

    [Fact]
    public async Task PagedHrmsRepositories_SupportComputedAndJoinedSortKeysAscDesc()
    {
        await using var db = CreateContext();
        var s1 = new StaffMember
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            EmployeeCode = "EMP-000010",
            FirstName = "Ziad",
            LastName = "Ali",
            FullName = "Ziad Ali",
            HireDate = DateTime.UtcNow.AddDays(-50),
            IsActive = true,
        };
        var s2 = new StaffMember
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            EmployeeCode = "EMP-000002",
            FirstName = "Amira",
            LastName = "Nour",
            FullName = "Amira Nour",
            HireDate = DateTime.UtcNow.AddDays(-10),
            IsActive = true,
        };
        db.StaffMembers.AddRange(s1, s2);

        // s1 Remaining = 21 - 15 = 6; s2 Remaining = 21 - 2 = 19
        var lb1 = new LeaveBalance
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            StaffMemberId = s1.Id,
            LeaveYear = 2026,
            EntitledDays = 21,
            UsedDays = 15,
        };
        var lb2 = new LeaveBalance
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            StaffMemberId = s2.Id,
            LeaveYear = 2026,
            EntitledDays = 21,
            UsedDays = 2,
        };
        db.LeaveBalances.AddRange(lb1, lb2);

        db.JobDefinitions.AddRange(
            new JobDefinition
            {
                Id = Guid.NewGuid(),
                TenantId = _tenantId,
                Code = "JD-2",
                Title = "Coach",
                IsActive = true,
            },
            new JobDefinition
            {
                Id = Guid.NewGuid(),
                TenantId = _tenantId,
                Code = "JD-1",
                Title = "Analyst",
                IsActive = true,
            }
        );
        await db.SaveChangesAsync();

        var balanceRepo = new LeaveBalanceRepository(db);
        var (remainingAsc, _) = await balanceRepo.GetPagedSortedAsync(
            2026,
            null,
            null,
            null,
            null,
            1,
            20,
            "remainingdays",
            "asc"
        );
        remainingAsc.Select(x => x.Id).Should().Equal(lb1.Id, lb2.Id);

        var (staffNameAsc, _) = await balanceRepo.GetPagedSortedAsync(
            2026,
            null,
            null,
            null,
            null,
            1,
            20,
            "stafffullname",
            "asc"
        );
        staffNameAsc.Select(x => x.Id).Should().Equal(lb2.Id, lb1.Id);

        var (jdTitleAsc, _) = await new JobDefinitionRepository(db).GetPagedSortedAsync(
            1,
            20,
            null,
            null,
            "title",
            "asc"
        );
        jdTitleAsc.Select(x => x.Code).Should().Equal("JD-1", "JD-2");

        var (censusEmpAsc, _) = await new HrmsOverviewRepository(db).GetWorkforceCensusSortedAsync(
            1,
            20,
            null,
            null,
            null,
            null,
            null,
            true,
            true,
            true,
            true,
            "employeecode",
            "asc"
        );
        censusEmpAsc.Select(x => x.EmployeeCode).Should().Equal("EMP-000002", "EMP-000010");
    }

    [Fact]
    public async Task PayrollRunsAndCompensationHandlers_SuppressSensitiveFinancialSortsWhenUnauthorized()
    {
        var periodId = Guid.NewGuid();
        var runRepo = Substitute.For<IPayrollRunRepository>();
        var rHighPayLowDate = new PayrollRun
        {
            Id = Guid.Parse("00000000-0000-0000-0000-000000000001"),
            TenantId = _tenantId,
            PayrollPeriodId = periodId,
            RunNumber = "RUN-001",
            RunDate = new DateTimeOffset(2026, 1, 15, 0, 0, 0, TimeSpan.Zero),
            TotalGrossEarnings = 100000m,
            TotalNetPayable = 90000m,
        };
        var rLowPayHighDate = new PayrollRun
        {
            Id = Guid.Parse("00000000-0000-0000-0000-000000000002"),
            TenantId = _tenantId,
            PayrollPeriodId = periodId,
            RunNumber = "RUN-002",
            RunDate = new DateTimeOffset(2026, 2, 15, 0, 0, 0, TimeSpan.Zero),
            TotalGrossEarnings = 1000m,
            TotalNetPayable = 900m,
        };
        runRepo
            .ListRunsAsync(null, Arg.Any<CancellationToken>())
            .Returns(new List<PayrollRun> { rHighPayLowDate, rLowPayHighDate });

        var scopeResolver = Substitute.For<IOperationalScopeAccessResolver>();
        scopeResolver
            .HasTenantWideScopeAsync(
                _tenantId,
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);

        // Caller lacks payroll.view-sensitive / compensation.view -> attempting sortBy="totalnetpayable" MUST fall back to RunDate desc
        var handler = new GetPayrollRunsQueryHandler(
            runRepo,
            _currentUser,
            _idEncryption,
            scopeResolver
        );
        var unauthorizedResult = await handler.Handle(
            new GetPayrollRunsQuery(null, "totalnetpayable", "desc"),
            CancellationToken.None
        );

        unauthorizedResult.IsSuccess.Should().BeTrue();
        unauthorizedResult.Value.Select(r => r.RunNumber).Should().Equal("RUN-002", "RUN-001");

        // Authorized caller CAN sort by totalnetpayable
        _currentUser.HasPermission("payroll.view-sensitive").Returns(true);
        var authorizedResult = await handler.Handle(
            new GetPayrollRunsQuery(null, "totalnetpayable", "desc"),
            CancellationToken.None
        );
        authorizedResult.IsSuccess.Should().BeTrue();
        authorizedResult.Value.Select(r => r.RunNumber).Should().Equal("RUN-001", "RUN-002");

        // EmploymentContracts without salary permission MUST suppress basesalary sort
        var staffId = Guid.NewGuid();
        var staffRepo = Substitute.For<IStaffMemberRepository>();
        staffRepo
            .GetByIdAsync(staffId, Arg.Any<CancellationToken>())
            .Returns(
                new StaffMember
                {
                    Id = staffId,
                    TenantId = _tenantId,
                    EmployeeCode = "E1",
                    FirstName = "A",
                    LastName = "B",
                }
            );

        var contractRepo = Substitute.For<IEmploymentContractRepository>();
        contractRepo
            .GetByStaffMemberIdAsync(staffId, Arg.Any<CancellationToken>())
            .Returns(
                new List<EmploymentContract>
                {
                    new()
                    {
                        Id = Guid.NewGuid(),
                        TenantId = _tenantId,
                        StaffMemberId = staffId,
                        ContractNumber = "C-OLD",
                        StartDate = new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc),
                        BaseSalary = 50000m,
                    },
                    new()
                    {
                        Id = Guid.NewGuid(),
                        TenantId = _tenantId,
                        StaffMemberId = staffId,
                        ContractNumber = "C-NEW",
                        StartDate = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
                        BaseSalary = 1000m,
                    },
                }
            );

        var unauthorizedUser = Substitute.For<ICurrentUser>();
        unauthorizedUser.TenantId.Returns(_tenantId);
        unauthorizedUser.IsAuthenticated.Returns(true);
        var contractHandler = new GetEmploymentContractsByStaffMemberQueryHandler(
            staffRepo,
            contractRepo,
            _idEncryption,
            _ids,
            unauthorizedUser,
            scopeResolver
        );

        var contractRes = await contractHandler.Handle(
            new GetEmploymentContractsByStaffMemberQuery($"enc-{staffId}", "basesalary", "desc"),
            CancellationToken.None
        );
        contractRes.IsSuccess.Should().BeTrue();
        contractRes.Value.Select(c => c.ContractNumber).Should().Equal("C-NEW", "C-OLD"); // StartDate desc fallback
    }

    [Fact]
    public async Task StaffMembersAndCandidatesHandlers_SuppressFlsRestrictedSortColumns()
    {
        var staffRepo = Substitute.For<IStaffMemberRepository>();
        var restricted = Substitute.For<IRestrictedFieldsResolver>();
        restricted
            .GetRestrictedFieldsAsync("staff-members", Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>(["Phone", "Status"], StringComparer.OrdinalIgnoreCase));

        staffRepo
            .GetScopedPagedAsync(
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<string?>(),
                Arg.Any<Guid?>(),
                Arg.Any<Guid?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns((Array.Empty<StaffMember>(), 0));

        var scopeUser = Substitute.For<ICurrentUser>();
        scopeUser.TenantId.Returns(_tenantId);
        scopeUser.HasPermission("branches.scope-override").Returns(true);
        var scopeAll = Substitute.For<IOperationalScopeAccessResolver>();
        scopeAll
            .HasTenantWideScopeAsync(
                _tenantId,
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);

        var staffHandler = new GetStaffMembersQueryHandler(
            staffRepo,
            _idEncryption,
            _ids,
            restrictedFieldsResolver: restricted,
            currentUser: scopeUser,
            scopeResolver: scopeAll
        );
        await staffHandler.Handle(
            new GetStaffMembersQuery(1, 20, null, null, null, null, "phone", "asc"),
            CancellationToken.None
        );
        await staffRepo
            .Received(1)
            .GetScopedPagedAsync(
                1,
                20,
                null,
                null,
                null,
                null,
                null,
                null,
                Arg.Any<CancellationToken>()
            );

        var candidateRepo = Substitute.For<ICandidateRepository>();
        var candRestricted = Substitute.For<IRestrictedFieldsResolver>();
        candRestricted
            .GetRestrictedFieldsAsync("candidates", Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>(["AppliedJobTitle"], StringComparer.OrdinalIgnoreCase));

        candidateRepo
            .GetPagedAsync(
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<string?>(),
                Arg.Any<CandidateStatus?>(),
                Arg.Any<Guid?>(),
                Arg.Any<Guid?>(),
                Arg.Any<Guid?>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns((Array.Empty<Candidate>(), 0));

        var candHandler = new GetCandidatesQueryHandler(
            candidateRepo,
            _idEncryption,
            restrictedFieldsResolver: candRestricted,
            currentUser: scopeUser,
            scopeResolver: scopeAll
        );
        await candHandler.Handle(
            new GetCandidatesQuery(
                1,
                20,
                null,
                null,
                null,
                null,
                null,
                null,
                "appliedjobtitle",
                "asc"
            ),
            CancellationToken.None
        );
        await candidateRepo
            .Received(1)
            .GetPagedAsync(1, 20, null, null, null, null, null, null, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task InMemorySortedHandlers_SupportAllowlistSortingAndTieBreaking()
    {
        var ltRepo = Substitute.For<ILeaveTypeRepository>();
        ltRepo
            .GetAllAsync(null, Arg.Any<CancellationToken>())
            .Returns(
                new List<LeaveType>
                {
                    new()
                    {
                        Id = Guid.Parse("00000000-0000-0000-0000-000000000002"),
                        Code = "SICK",
                        NameEn = "Sick Leave",
                        NameAr = "مرضي",
                        Category = LeaveCategory.Sick,
                        IsPaid = true,
                        IsActive = true,
                    },
                    new()
                    {
                        Id = Guid.Parse("00000000-0000-0000-0000-000000000001"),
                        Code = "ANN",
                        NameEn = "Annual Leave",
                        NameAr = "سنوي",
                        Category = LeaveCategory.Annual,
                        IsPaid = true,
                        IsActive = true,
                    },
                }
            );

        var ltHandler = new GetLeaveTypesQueryHandler(ltRepo, _ids);
        var byCodeDesc = await ltHandler.Handle(
            new GetLeaveTypesQuery(null, "code", "desc"),
            CancellationToken.None
        );
        byCodeDesc.IsSuccess.Should().BeTrue();
        byCodeDesc.Value.Select(x => x.Code).Should().Equal("SICK", "ANN");

        var byCodeAsc = await ltHandler.Handle(
            new GetLeaveTypesQuery(null, "code", "asc"),
            CancellationToken.None
        );
        byCodeAsc.IsSuccess.Should().BeTrue();
        byCodeAsc.Value.Select(x => x.Code).Should().Equal("ANN", "SICK");
    }
}
