using Core.Application.Abstractions;
using Hrms.Application.Abstractions;
using Hrms.Application.Commands.BankFiles;
using Hrms.Application.Commands.EmployeeOperations;
using Hrms.Application.Queries.Statutory;
using Hrms.Domain.Entities;
using Hrms.Domain.Enums;
using Hrms.Domain.Interfaces;
using Hrms.Infrastructure.DataExchange;
using NSubstitute;

namespace Hrms.Application.Tests;

public sealed class ContractingOperationsSlice2Tests
{
    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly IIdEncryptionService _enc = Substitute.For<IIdEncryptionService>();
    private readonly ICurrentUser _user = Substitute.For<ICurrentUser>();
    private readonly IHrmsUnitOfWork _uow = Substitute.For<IHrmsUnitOfWork>();
    private readonly Dictionary<string, Guid> _idMap = new();

    public ContractingOperationsSlice2Tests()
    {
        _user.TenantId.Returns(_tenantId);
        _user.EffectiveTenantId.Returns(_tenantId);
        _user.Username.Returns("hr_admin");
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

    [Theory]
    [InlineData("01012345678", "+201012345678")]
    [InlineData("+201112345678", "+201112345678")]
    [InlineData("+2001212345678", "+201212345678")]
    [InlineData("01598765432", "+201598765432")]
    [InlineData("01912345678", null)]
    [InlineData("01012345", null)]
    public void ExcelImportPhoneNormalizer_ShouldEnforceEgyptRules(string input, string? expected)
    {
        Assert.Equal(expected, HrmsStaffMemberDataExchangeProvider.NormalizePhone(input));
    }

    [Fact]
    public async Task DisburseAdvance_ShouldGeneratePennyExactInstallmentSchedule()
    {
        var advId = Guid.NewGuid();
        var adv = new EmployeeAdvance
        {
            Id = advId,
            TenantId = _tenantId,
            AdvanceNumber = "ADV-2026-0001",
            StaffMemberId = Guid.NewGuid(),
            PrincipalAmount = 1000m,
            InstallmentCount = 3,
            FirstDeductionYear = 2027,
            FirstDeductionMonth = 1,
            Status = EmployeeAdvanceStatus.Approved,
        };
        var repo = Substitute.For<IEmployeeAdvanceRepository>();
        repo.GetByIdAsync(advId, Arg.Any<CancellationToken>()).Returns(adv);

        var handler = new DisburseEmployeeAdvanceCommandHandler(repo, _uow, _enc, _user);
        var res = await handler.Handle(
            new DisburseEmployeeAdvanceCommand(
                _enc.Encrypt(advId),
                new("TX-991", "BankTransfer")
            ),
            CancellationToken.None
        );

        Assert.True(res.IsSuccess);
        Assert.Equal(EmployeeAdvanceStatus.Disbursed, res.Value.Status);
        Assert.Equal(3, res.Value.Repayments.Count);
        Assert.Equal(1000m, res.Value.Repayments.Sum(r => r.ScheduledAmount ?? 0m));
        Assert.Equal((2027, 1), (res.Value.Repayments[0].DueYear, res.Value.Repayments[0].DueMonth));
        Assert.Equal((2027, 3), (res.Value.Repayments[2].DueYear, res.Value.Repayments[2].DueMonth));
    }

    [Fact]
    public async Task ReturnCustody_ShouldRejectReturnBeforeIssueDate()
    {
        var custodyId = Guid.NewGuid();
        var custody = new EmployeeCustody
        {
            Id = custodyId,
            TenantId = _tenantId,
            IssuedDate = new DateOnly(2026, 12, 10),
            Status = EmployeeCustodyStatus.Issued,
            StaffMember = new StaffMember { FirstName = "A", LastName = "B" },
        };
        var repo = Substitute.For<IEmployeeCustodyRepository>();
        repo.GetByIdAsync(custodyId, Arg.Any<CancellationToken>()).Returns(custody);

        var handler = new ReturnEmployeeCustodyCommandHandler(repo, _uow, _enc, _user);
        var res = await handler.Handle(
            new ReturnEmployeeCustodyCommand(
                _enc.Encrypt(custodyId),
                new(new DateOnly(2026, 12, 1), EmployeeCustodyStatus.Returned, "Good")
            ),
            CancellationToken.None
        );

        Assert.True(res.IsFailure);
        Assert.Equal("InvalidReturnDate", res.Error.Code);
    }

    [Fact]
    public async Task StatutorySocialInsuranceReport_ShouldReconcileAndFlagMissingIds()
    {
        var runId = Guid.NewGuid();
        var staffId = Guid.NewGuid();
        var run = new PayrollRun
        {
            Id = runId,
            TenantId = _tenantId,
            RunNumber = "PR-2026-12-01",
            Status = PayrollRunStatus.Finalized,
            PayrollPeriod = new PayrollPeriod { Name = "Dec 2026", Year = 2026, Month = 12 },
        };
        var emp = new PayrollEmployeeResult
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            PayrollRunId = runId,
            StaffMemberId = staffId,
            StaffMember = new StaffMember { Id = staffId, EmployeeCode = "EMP-01", FirstName = "K", LastName = "M", IsSubjectToSocialInsurance = true },
            InsurableWage = 10_000m,
            EmployeeSocialInsuranceAmount = 1_100m,
            EmployerSocialInsuranceAmount = 1_875m,
            EmployerStatutoryContributions = 1_875m,
        };

        var runRepo = Substitute.For<IPayrollRunRepository>();
        var prRepo = Substitute.For<IStaffPersonalRecordRepository>();
        runRepo.GetByIdAsync(runId, Arg.Any<CancellationToken>()).Returns(run);
        runRepo.GetEmployeeResultsByRunIdAsync(runId, Arg.Any<CancellationToken>()).Returns([emp]);
        prRepo.GetByStaffMemberIdAsync(staffId, Arg.Any<CancellationToken>()).Returns((StaffPersonalRecord?)null);

        var handler = new GetSocialInsuranceReportQueryHandler(runRepo, prRepo, _enc, _user);
        var res = await handler.Handle(new GetSocialInsuranceReportQuery(_enc.Encrypt(runId)), CancellationToken.None);

        Assert.True(res.IsSuccess);
        Assert.Equal(0m, res.Value.ReconciliationVariance);
        Assert.Equal(2_975m, res.Value.TotalContribution);
        Assert.Equal(1, res.Value.MissingComplianceCount);
    }

    [Fact]
    public async Task GenerateBankPaymentBatch_ShouldBlockDuplicateAndExcludeMissingBankInfo()
    {
        var runId = Guid.NewGuid();
        var s1 = Guid.NewGuid();
        var s2 = Guid.NewGuid();
        var run = new PayrollRun
        {
            Id = runId,
            TenantId = _tenantId,
            PayrollPeriodId = Guid.NewGuid(),
            RunNumber = "PR-2026-12-01",
            Status = PayrollRunStatus.Finalized,
        };
        var bankRepo = Substitute.For<IPayrollBankPaymentRepository>();
        var runRepo = Substitute.For<IPayrollRunRepository>();
        var prRepo = Substitute.For<IStaffPersonalRecordRepository>();

        runRepo.GetByIdAsync(runId, Arg.Any<CancellationToken>()).Returns(run);
        runRepo.GetEmployeeResultsByRunIdAsync(runId, Arg.Any<CancellationToken>()).Returns([
            new PayrollEmployeeResult { StaffMemberId = s1, StaffMember = new StaffMember { Id = s1, EmployeeCode = "E1", FirstName = "A", LastName = "A" }, NetPayable = 12_000m },
            new PayrollEmployeeResult { StaffMemberId = s2, StaffMember = new StaffMember { Id = s2, EmployeeCode = "E2", FirstName = "B", LastName = "B" }, NetPayable = 8_000m },
        ]);
        prRepo.GetByStaffMemberIdAsync(s1, Arg.Any<CancellationToken>()).Returns(new StaffPersonalRecord { BankName = "CIB", Iban = "EG380019000500000000263180002" });
        prRepo.GetByStaffMemberIdAsync(s2, Arg.Any<CancellationToken>()).Returns((StaffPersonalRecord?)null);
        bankRepo.GetActiveBatchByPayrollRunIdAsync(runId, Arg.Any<CancellationToken>()).Returns((PayrollBankPaymentBatch?)null);

        var handler = new GeneratePayrollBankPaymentBatchCommandHandler(bankRepo, runRepo, prRepo, _uow, _enc, _user);
        var res = await handler.Handle(
            new GeneratePayrollBankPaymentBatchCommand(new(_enc.Encrypt(runId), BankPaymentFileFormat.GenericCsv)),
            CancellationToken.None
        );

        Assert.True(res.IsSuccess);
        Assert.Equal(1, res.Value.Batch.EligibleCount);
        Assert.Equal(1, res.Value.Batch.ExcludedCount);
        Assert.Equal(12_000m, res.Value.Batch.TotalNetAmount);
        Assert.Contains("Generic", res.Value.Batch.FormatDisclaimer);

        // Duplicate attempt must conflict
        bankRepo.GetActiveBatchByPayrollRunIdAsync(runId, Arg.Any<CancellationToken>()).Returns(new PayrollBankPaymentBatch());
        var dup = await handler.Handle(
            new GeneratePayrollBankPaymentBatchCommand(new(_enc.Encrypt(runId), BankPaymentFileFormat.GenericCsv)),
            CancellationToken.None
        );
        Assert.True(dup.IsFailure);
        Assert.Equal("ActiveBankBatchExists", dup.Error.Code);
    }
}
