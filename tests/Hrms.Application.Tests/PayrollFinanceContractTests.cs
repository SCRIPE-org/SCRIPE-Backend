using Core.Application.Abstractions;
using Hrms.Application.Abstractions;
using Hrms.Application.Commands.BankFiles;
using Hrms.Application.Commands.Payroll;
using Hrms.Application.Commands.ProjectCosts;
using Hrms.Application.DTOs;
using Hrms.Application.Services;
using Hrms.Domain.Entities;
using Hrms.Domain.Enums;
using Hrms.Domain.Interfaces;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Hrms.Application.Tests;

/// <summary>
/// HRMS-owned contract tests verifying the finalized payroll invariants consumed by
/// Finance accounting, project labour cost allocation, and bank payment file exports.
/// </summary>
public sealed class PayrollFinanceContractTests
{
    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly IIdEncryptionService _enc = Substitute.For<IIdEncryptionService>();
    private readonly ICurrentUser _user = Substitute.For<ICurrentUser>();
    private readonly IHrmsUnitOfWork _uow = Substitute.For<IHrmsUnitOfWork>();
    private readonly Dictionary<string, Guid> _idMap = new();

    public PayrollFinanceContractTests()
    {
        _user.TenantId.Returns(_tenantId);
        _user.EffectiveTenantId.Returns(_tenantId);
        _user.Username.Returns("payroll_finance_tester");
        _user.HasPermission(Arg.Any<string>()).Returns(true);
        _enc.Encrypt(Arg.Any<Guid>())
            .Returns(ci =>
            {
                var g = ci.Arg<Guid>();
                var k = $"enc_{g:N}";
                _idMap[k] = g;
                return k;
            });
        _enc.TryDecrypt(Arg.Any<string>())
            .Returns(ci =>
            {
                var s = ci.Arg<string>();
                return _idMap.TryGetValue(s, out var g) ? g : Guid.TryParse(s, out var p) ? p : null;
            });
        _uow.SaveChangesAsync(Arg.Any<CancellationToken>()).Returns(1);
    }

    [Fact]
    public async Task FinalizedPayrollRun_ShouldRejectRecalculationToPreserveFinanceTotals()
    {
        var runId = Guid.NewGuid();
        var run = new PayrollRun
        {
            Id = runId,
            TenantId = _tenantId,
            PayrollPeriodId = Guid.NewGuid(),
            RunNumber = "PR-2026-12-01",
            Status = PayrollRunStatus.Finalized,
            TotalGrossEarnings = 100_000m,
            TotalNetPayable = 80_000m,
        };

        var runRepo = Substitute.For<IPayrollRunRepository>();
        runRepo.GetByIdAsync(runId, Arg.Any<CancellationToken>()).Returns(run);
        var scopeResolver = Substitute.For<IOperationalScopeAccessResolver>();
        scopeResolver.HasTenantWideScopeAsync(_tenantId, Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(true);

        var handler = new RecalculateDraftPayrollRunCommandHandler(
            Substitute.For<IPayrollPeriodRepository>(),
            runRepo,
            Substitute.For<IStaffMemberRepository>(),
            Substitute.For<ICompensationRecordRepository>(),
            Substitute.For<ICompensationComponentRepository>(),
            Substitute.For<IAttendanceRecordRepository>(),
            Substitute.For<IGrossEarningsCalculator>(),
            Substitute.For<IEgyptianStatutoryCalculator>(),
            Substitute.For<IStaffPersonalRecordRepository>(),
            _enc,
            _uow,
            NullLogger<RecalculateDraftPayrollRunCommandHandler>.Instance,
            _user,
            scopeResolver
        );

        var result = await handler.Handle(
            new RecalculateDraftPayrollRunCommand(_enc.Encrypt(runId), new RecalculateDraftPayrollRunRequest("Attempted recalc")),
            CancellationToken.None
        );

        Assert.True(result.IsFailure);
        Assert.Equal("RunFinalized", result.Error.Code);
        Assert.Equal(100_000m, run.TotalGrossEarnings);
        Assert.Equal(80_000m, run.TotalNetPayable);
        await _uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ProjectLabourCostAllocation_ShouldReconcileZeroVarianceAcrossProjectsAndUnallocated()
    {
        var runId = Guid.NewGuid();
        var periodId = Guid.NewGuid();
        var projectA = new HrmsProject { Id = Guid.NewGuid(), Code = "PRJ-FIN-A", Name = "Tower A", TenantId = _tenantId };
        var projectB = new HrmsProject { Id = Guid.NewGuid(), Code = "PRJ-FIN-B", Name = "Depot B", TenantId = _tenantId };
        var staffSplit = new StaffMember { Id = Guid.NewGuid(), EmployeeCode = "EMP-F1", FirstName = "Ali", LastName = "Salem", TenantId = _tenantId };
        var staffUnalloc = new StaffMember { Id = Guid.NewGuid(), EmployeeCode = "EMP-F2", FirstName = "Nader", LastName = "Amin", TenantId = _tenantId };

        var period = new PayrollPeriod
        {
            Id = periodId,
            TenantId = _tenantId,
            Name = "Dec 2026",
            Year = 2026,
            Month = 12,
            StartDate = new DateOnly(2026, 12, 1),
            EndDate = new DateOnly(2026, 12, 31),
        };
        var run = new PayrollRun
        {
            Id = runId,
            TenantId = _tenantId,
            PayrollPeriodId = periodId,
            PayrollPeriod = period,
            RunNumber = "PR-2026-12-FIN",
            Status = PayrollRunStatus.Finalized,
        };

        var results = new List<PayrollEmployeeResult>
        {
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = _tenantId,
                PayrollRunId = runId,
                StaffMemberId = staffSplit.Id,
                StaffMember = staffSplit,
                GrossEarnings = 15_000m,
                EmployerStatutoryContributions = 2_812.50m,
            },
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = _tenantId,
                PayrollRunId = runId,
                StaffMemberId = staffUnalloc.Id,
                StaffMember = staffUnalloc,
                GrossEarnings = 8_000m,
                EmployerStatutoryContributions = 1_500m,
            },
        };

        var runRepo = Substitute.For<IPayrollRunRepository>();
        var costRepo = Substitute.For<IProjectLabourCostRepository>();
        var assignRepo = Substitute.For<IProjectStaffAssignmentRepository>();
        var dailyRepo = Substitute.For<IDailyWageAttendanceEntryRepository>();
        var attRepo = Substitute.For<IAttendanceRecordRepository>();

        runRepo.GetByIdAsync(runId, Arg.Any<CancellationToken>()).Returns(run);
        runRepo.GetEmployeeResultsByRunIdAsync(runId, Arg.Any<CancellationToken>()).Returns(results);
        costRepo.GetBatchByPayrollRunIdAsync(runId, Arg.Any<CancellationToken>()).Returns((ProjectLabourCostBatch?)null);
        dailyRepo.GetByPayrollRunIdAsync(runId, Arg.Any<CancellationToken>()).Returns([]);
        attRepo.GetByDateRangeAsync(period.StartDate, period.EndDate, null, null, Arg.Any<CancellationToken>()).Returns([]);
        assignRepo
            .GetActiveInPeriodAsync(Arg.Any<IReadOnlyCollection<Guid>>(), period.StartDate, period.EndDate, Arg.Any<CancellationToken>())
            .Returns([
                new ProjectStaffAssignment { StaffMemberId = staffSplit.Id, ProjectId = projectA.Id, Project = projectA, AllocationPercentage = 40m },
                new ProjectStaffAssignment { StaffMemberId = staffSplit.Id, ProjectId = projectB.Id, Project = projectB, AllocationPercentage = 60m },
            ]);

        var handler = new GenerateProjectLabourCostAllocationCommandHandler(
            costRepo,
            runRepo,
            dailyRepo,
            attRepo,
            assignRepo,
            _uow,
            _enc,
            _user
        );

        var res = await handler.Handle(
            new GenerateProjectLabourCostAllocationCommand(new GenerateProjectLabourCostRequest(_enc.Encrypt(runId))),
            CancellationToken.None
        );

        Assert.True(res.IsSuccess);
        Assert.Equal(27_312.50m, res.Value.Batch.TotalPayrollCost);
        Assert.Equal(17_812.50m, res.Value.Batch.TotalAllocatedCost);
        Assert.Equal(9_500.00m, res.Value.Batch.TotalUnallocatedCost);
        Assert.Equal(0.00m, res.Value.Batch.ReconciliationVariance);
        Assert.Equal(res.Value.Batch.TotalPayrollCost, res.Value.Lines.Sum(l => l.TotalAllocatedAmount ?? 0m));
    }

    [Fact]
    public async Task BankPaymentBatch_ShouldExcludeInvalidItems_BlockDuplicate_AndAllowRegenerationAfterVoid()
    {
        var runId = Guid.NewGuid();
        var sValid = Guid.NewGuid();
        var sMissingBank = Guid.NewGuid();
        var sZeroNet = Guid.NewGuid();
        var run = new PayrollRun
        {
            Id = runId,
            TenantId = _tenantId,
            PayrollPeriodId = Guid.NewGuid(),
            RunNumber = "PR-2026-12-BANK",
            Status = PayrollRunStatus.Finalized,
        };

        var bankRepo = Substitute.For<IPayrollBankPaymentRepository>();
        var runRepo = Substitute.For<IPayrollRunRepository>();
        var personalRepo = Substitute.For<IStaffPersonalRecordRepository>();

        runRepo.GetByIdAsync(runId, Arg.Any<CancellationToken>()).Returns(run);
        runRepo.GetEmployeeResultsByRunIdAsync(runId, Arg.Any<CancellationToken>()).Returns([
            new PayrollEmployeeResult { StaffMemberId = sValid, StaffMember = new StaffMember { Id = sValid, EmployeeCode = "E-OK", FirstName = "M", LastName = "A" }, NetPayable = 15_000m },
            new PayrollEmployeeResult { StaffMemberId = sMissingBank, StaffMember = new StaffMember { Id = sMissingBank, EmployeeCode = "E-NOBK", FirstName = "S", LastName = "B" }, NetPayable = 7_500m },
            new PayrollEmployeeResult { StaffMemberId = sZeroNet, StaffMember = new StaffMember { Id = sZeroNet, EmployeeCode = "E-ZERO", FirstName = "Z", LastName = "C" }, NetPayable = 0m },
        ]);
        personalRepo.GetByStaffMemberIdAsync(sValid, Arg.Any<CancellationToken>())
            .Returns(new StaffPersonalRecord { BankName = "CIB", Iban = "EG380019000500000000263180002" });
        personalRepo.GetByStaffMemberIdAsync(sMissingBank, Arg.Any<CancellationToken>())
            .Returns((StaffPersonalRecord?)null);
        personalRepo.GetByStaffMemberIdAsync(sZeroNet, Arg.Any<CancellationToken>())
            .Returns(new StaffPersonalRecord { BankName = "NBE", Iban = "EG380003000500000000263180003" });

        PayrollBankPaymentBatch? activeBatch = null;
        bankRepo.GetActiveBatchByPayrollRunIdAsync(runId, Arg.Any<CancellationToken>())
            .Returns(_ => activeBatch);
        bankRepo.AddBatchAsync(Arg.Do<PayrollBankPaymentBatch>(b => activeBatch = b), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);
        bankRepo.GetBatchByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(ci => activeBatch is not null && activeBatch.Id == ci.Arg<Guid>() ? activeBatch : null);
        bankRepo.UpdateBatchAsync(Arg.Do<PayrollBankPaymentBatch>(b =>
        {
            if (b.Status == BankPaymentBatchStatus.Voided) activeBatch = null;
        }), Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);

        var genHandler = new GeneratePayrollBankPaymentBatchCommandHandler(bankRepo, runRepo, personalRepo, _uow, _enc, _user);
        var first = await genHandler.Handle(
            new GeneratePayrollBankPaymentBatchCommand(new(_enc.Encrypt(runId), BankPaymentFileFormat.GenericXlsx)),
            CancellationToken.None
        );
        Assert.True(first.IsSuccess);
        Assert.Equal(1, first.Value.Batch.EligibleCount);
        Assert.Equal(2, first.Value.Batch.ExcludedCount);
        Assert.Equal(15_000m, first.Value.Batch.TotalNetAmount);

        var dup = await genHandler.Handle(
            new GeneratePayrollBankPaymentBatchCommand(new(_enc.Encrypt(runId), BankPaymentFileFormat.GenericCsv)),
            CancellationToken.None
        );
        Assert.True(dup.IsFailure);
        Assert.Equal("ActiveBankBatchExists", dup.Error.Code);

        var voidHandler = new VoidPayrollBankPaymentBatchCommandHandler(bankRepo, _uow, _enc, _user);
        var voided = await voidHandler.Handle(
            new VoidPayrollBankPaymentBatchCommand(first.Value.Batch.Id, new("Replaced after bank detail update")),
            CancellationToken.None
        );
        Assert.True(voided.IsSuccess);
        Assert.Equal(BankPaymentBatchStatus.Voided, voided.Value.Status);

        var regen = await genHandler.Handle(
            new GeneratePayrollBankPaymentBatchCommand(new(_enc.Encrypt(runId), BankPaymentFileFormat.GenericCsv)),
            CancellationToken.None
        );
        Assert.True(regen.IsSuccess);
        Assert.Equal(BankPaymentFileFormat.GenericCsv, regen.Value.Batch.Format);
    }
}
