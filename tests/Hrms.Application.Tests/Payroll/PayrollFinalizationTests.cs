using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using Hrms.Application.Abstractions;
using Hrms.Application.Commands.Payroll;
using Hrms.Application.DTOs;
using Hrms.Application.Queries.Payroll;
using Hrms.Domain.Entities;
using Hrms.Domain.Enums;
using Hrms.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Xunit;

namespace Hrms.Application.Tests.Payroll;

public class PayrollFinalizationTests
{
    private readonly IPayrollRunRepository _runRepository = Substitute.For<IPayrollRunRepository>();
    private readonly IHrmsUnitOfWork _unitOfWork = Substitute.For<IHrmsUnitOfWork>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IStaffReader _staffReader = Substitute.For<IStaffReader>();

    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly FinalizePayrollRunCommandHandler _finalizeHandler;
    private readonly RecordPayrollPaymentReferenceCommandHandler _paymentHandler;
    private readonly GetEmployeePayslipQueryHandler _payslipHandler;

    public PayrollFinalizationTests()
    {
        var scopeResolver = Substitute.For<IOperationalScopeAccessResolver>();
        scopeResolver
            .HasTenantWideScopeAsync(
                _tenantId,
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);

        _finalizeHandler = new FinalizePayrollRunCommandHandler(
            _runRepository,
            _unitOfWork,
            _currentUser,
            _idEncryption,
            scopeResolver
        );

        _paymentHandler = new RecordPayrollPaymentReferenceCommandHandler(
            _runRepository,
            _unitOfWork,
            _currentUser,
            _idEncryption,
            scopeResolver
        );

        _payslipHandler = new GetEmployeePayslipQueryHandler(
            _runRepository,
            _currentUser,
            _idEncryption,
            scopeResolver,
            staffReader: _staffReader
        );

        _currentUser.TenantId.Returns(_tenantId);
        _currentUser.Username.Returns("payroll.admin@scripe.internal");
        _currentUser.Id.Returns(Guid.NewGuid());
        _currentUser.HasPermission("payroll.approve").Returns(true);
        _currentUser.HasPermission("payroll.view").Returns(true);
        _currentUser.HasPermission("payroll.view-sensitive").Returns(true);
    }

    [Fact]
    public async Task Finalize_RunAlreadyFinalized_ReturnsConflict()
    {
        var runId = Guid.NewGuid();
        var encRunId = "enc-run-1";
        _idEncryption.TryDecrypt(encRunId).Returns(runId);

        var existingRun = new PayrollRun
        {
            Id = runId,
            TenantId = _tenantId,
            Status = PayrollRunStatus.Finalized,
            RunNumber = "PR-2026-10-01",
        };
        _runRepository.GetByIdAsync(runId, Arg.Any<CancellationToken>()).Returns(existingRun);

        var command = new FinalizePayrollRunCommand(encRunId, new FinalizePayrollRunRequest());
        var result = await _finalizeHandler.Handle(command, CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal("RunAlreadyFinalized", result.Error.Code);
    }

    [Fact]
    public async Task Finalize_UnresolvedReviewAlerts_WithoutOverride_FailsValidation()
    {
        var runId = Guid.NewGuid();
        var encRunId = "enc-run-2";
        _idEncryption.TryDecrypt(encRunId).Returns(runId);

        var existingRun = new PayrollRun
        {
            Id = runId,
            TenantId = _tenantId,
            Status = PayrollRunStatus.Draft,
            RunNumber = "PR-2026-10-02",
            NeedsReviewCount = 3,
        };
        _runRepository.GetByIdAsync(runId, Arg.Any<CancellationToken>()).Returns(existingRun);

        var command = new FinalizePayrollRunCommand(
            encRunId,
            new FinalizePayrollRunRequest(ForceOverrideReviewAlerts: false)
        );
        var result = await _finalizeHandler.Handle(command, CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal("UnresolvedReviewAlerts", result.Error.Code);
    }

    [Fact]
    public async Task Finalize_CleanRun_SuccessfullyFinalizesAndSeals()
    {
        var runId = Guid.NewGuid();
        var encRunId = "enc-run-3";
        _idEncryption.TryDecrypt(encRunId).Returns(runId);
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns("enc-guid");

        var existingRun = new PayrollRun
        {
            Id = runId,
            TenantId = _tenantId,
            Status = PayrollRunStatus.Draft,
            RunNumber = "PR-2026-10-03",
            NeedsReviewCount = 0,
            TotalGrossEarnings = 50_000m,
            TotalNetPayable = 41_500m,
            TotalEmployeesCount = 5,
        };
        _runRepository.GetByIdAsync(runId, Arg.Any<CancellationToken>()).Returns(existingRun);
        _runRepository
            .GetEmployeeResultsByRunIdAsync(runId, Arg.Any<CancellationToken>())
            .Returns(new List<PayrollEmployeeResult>());

        var command = new FinalizePayrollRunCommand(
            encRunId,
            new FinalizePayrollRunRequest("Approved by CFO")
        );
        var result = await _finalizeHandler.Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(PayrollRunStatus.Finalized, existingRun.Status);
        Assert.NotNull(existingRun.FinalizedAtUtc);
        Assert.Equal("payroll.admin@scripe.internal", existingRun.FinalizedBy);
        Assert.Contains("Approved by CFO", existingRun.Notes);

        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RecordPaymentReference_UnfinalizedRun_FailsValidation()
    {
        var runId = Guid.NewGuid();
        var encRunId = "enc-run-4";
        _idEncryption.TryDecrypt(encRunId).Returns(runId);

        var draftRun = new PayrollRun
        {
            Id = runId,
            TenantId = _tenantId,
            Status = PayrollRunStatus.Draft,
            RunNumber = "PR-2026-10-04",
        };
        _runRepository.GetByIdAsync(runId, Arg.Any<CancellationToken>()).Returns(draftRun);

        var command = new RecordPayrollPaymentReferenceCommand(
            encRunId,
            new RecordPayrollPaymentReferenceRequest("TX-BANK-9988", "BankTransfer")
        );

        var result = await _paymentHandler.Handle(command, CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal("RunNotFinalized", result.Error.Code);
    }

    [Fact]
    public async Task RecordPaymentReference_FinalizedRun_RecordsReferenceWithUnverifiedStatus()
    {
        var runId = Guid.NewGuid();
        var encRunId = "enc-run-5";
        _idEncryption.TryDecrypt(encRunId).Returns(runId);
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns("enc-guid");

        var finalizedRun = new PayrollRun
        {
            Id = runId,
            TenantId = _tenantId,
            Status = PayrollRunStatus.Finalized,
            RunNumber = "PR-2026-10-05",
        };
        _runRepository.GetByIdAsync(runId, Arg.Any<CancellationToken>()).Returns(finalizedRun);
        _runRepository
            .GetEmployeeResultsByRunIdAsync(runId, Arg.Any<CancellationToken>())
            .Returns(new List<PayrollEmployeeResult>());

        var command = new RecordPayrollPaymentReferenceCommand(
            encRunId,
            new RecordPayrollPaymentReferenceRequest(
                "MISR-ACH-102938",
                "BankTransfer",
                "Batch executed via corporate portal"
            )
        );

        var result = await _paymentHandler.Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(PayrollPaymentStatus.PaymentReported, finalizedRun.PaymentStatus);
        Assert.Equal("MISR-ACH-102938", finalizedRun.PaymentReference);
        Assert.Equal("BankTransfer", finalizedRun.PaymentMethod);
        Assert.NotNull(finalizedRun.PaymentReportedAtUtc);
        Assert.Equal("payroll.admin@scripe.internal", finalizedRun.PaymentReportedBy);

        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RecordPaymentReference_RepeatedUpdateOnPaymentReported_UpdatesReferenceWithoutRegressing()
    {
        var runId = Guid.NewGuid();
        var encRunId = "enc-run-repeat";
        _idEncryption.TryDecrypt(encRunId).Returns(runId);
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns("enc-guid");

        var reportedRun = new PayrollRun
        {
            Id = runId,
            TenantId = _tenantId,
            Status = PayrollRunStatus.Finalized,
            RunNumber = "PR-2026-10-06",
            PaymentStatus = PayrollPaymentStatus.PaymentReported,
            PaymentReference = "OLD-REF-001",
            PaymentMethod = "BankTransfer",
            Notes = "Payment: initial batch",
        };
        _runRepository.GetByIdAsync(runId, Arg.Any<CancellationToken>()).Returns(reportedRun);
        _runRepository
            .GetEmployeeResultsByRunIdAsync(runId, Arg.Any<CancellationToken>())
            .Returns(new List<PayrollEmployeeResult>());

        var result = await _paymentHandler.Handle(
            new RecordPayrollPaymentReferenceCommand(
                encRunId,
                new RecordPayrollPaymentReferenceRequest("NEW-REF-002", "Cheque", "reissued cheque")
            ),
            CancellationToken.None
        );

        Assert.True(result.IsSuccess);
        Assert.Equal(PayrollPaymentStatus.PaymentReported, reportedRun.PaymentStatus);
        Assert.Equal("NEW-REF-002", reportedRun.PaymentReference);
        Assert.Equal("Cheque", reportedRun.PaymentMethod);
        Assert.Contains("Payment: reissued cheque", reportedRun.Notes);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RecordPaymentReference_DuplicateIdenticalRetry_IsIdempotentWithoutDuplicatingNotes()
    {
        var runId = Guid.NewGuid();
        var encRunId = "enc-run-dup";
        _idEncryption.TryDecrypt(encRunId).Returns(runId);
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns("enc-guid");

        var originalTimestamp = new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);
        var reportedRun = new PayrollRun
        {
            Id = runId,
            TenantId = _tenantId,
            Status = PayrollRunStatus.Finalized,
            RunNumber = "PR-2026-10-07",
            PaymentStatus = PayrollPaymentStatus.PaymentReported,
            PaymentReference = "REF-DUP-100",
            PaymentMethod = "BankTransfer",
            PaymentReportedAtUtc = originalTimestamp,
            PaymentReportedBy = "operator.a",
            Notes = "Payment: batch confirmed",
        };
        _runRepository.GetByIdAsync(runId, Arg.Any<CancellationToken>()).Returns(reportedRun);
        _runRepository
            .GetEmployeeResultsByRunIdAsync(runId, Arg.Any<CancellationToken>())
            .Returns(new List<PayrollEmployeeResult>());

        var result = await _paymentHandler.Handle(
            new RecordPayrollPaymentReferenceCommand(
                encRunId,
                new RecordPayrollPaymentReferenceRequest("  REF-DUP-100  ", "  BankTransfer  ", "batch confirmed")
            ),
            CancellationToken.None
        );

        Assert.True(result.IsSuccess);
        Assert.Equal(PayrollPaymentStatus.PaymentReported, reportedRun.PaymentStatus);
        Assert.Equal("Payment: batch confirmed", reportedRun.Notes);
        Assert.Equal(originalTimestamp, reportedRun.PaymentReportedAtUtc);
        await _runRepository.DidNotReceive().UpdateRunAsync(Arg.Any<PayrollRun>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RecordPaymentReference_ReconciledRun_ReturnsConflictAndPreservesExistingData()
    {
        var runId = Guid.NewGuid();
        var encRunId = "enc-run-reconciled";
        _idEncryption.TryDecrypt(encRunId).Returns(runId);

        var reconciledAt = new DateTimeOffset(2026, 12, 2, 12, 0, 0, TimeSpan.Zero);
        var reconciledRun = new PayrollRun
        {
            Id = runId,
            TenantId = _tenantId,
            Status = PayrollRunStatus.Finalized,
            RunNumber = "PR-2026-10-08",
            PaymentStatus = PayrollPaymentStatus.Reconciled,
            PaymentReference = "FIN-WIRE-777",
            PaymentMethod = "BankTransfer",
            PaymentReportedAtUtc = reconciledAt,
            PaymentReportedBy = "Finance",
            Notes = "Reconciled in GL",
        };
        _runRepository.GetByIdAsync(runId, Arg.Any<CancellationToken>()).Returns(reconciledRun);

        var result = await _paymentHandler.Handle(
            new RecordPayrollPaymentReferenceCommand(
                encRunId,
                new RecordPayrollPaymentReferenceRequest("OVERWRITE-999", "Cash", "Should fail")
            ),
            CancellationToken.None
        );

        Assert.False(result.IsSuccess);
        Assert.Equal("PayrollAlreadyReconciled", result.Error.Code);
        Assert.Equal(ErrorType.Conflict, result.Error.Type);
        Assert.Equal(PayrollPaymentStatus.Reconciled, reconciledRun.PaymentStatus);
        Assert.Equal("FIN-WIRE-777", reconciledRun.PaymentReference);
        Assert.Equal("BankTransfer", reconciledRun.PaymentMethod);
        Assert.Equal(reconciledAt, reconciledRun.PaymentReportedAtUtc);
        Assert.Equal("Finance", reconciledRun.PaymentReportedBy);
        Assert.Equal("Reconciled in GL", reconciledRun.Notes);
        await _runRepository.DidNotReceive().UpdateRunAsync(Arg.Any<PayrollRun>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(PayrollRunStatus.Draft)]
    [InlineData(PayrollRunStatus.NeedsReview)]
    [InlineData(PayrollRunStatus.ReadyForApproval)]
    public async Task RecordPaymentReference_InvalidRunStatuses_FailWithRunNotFinalized(
        PayrollRunStatus status
    )
    {
        var runId = Guid.NewGuid();
        var encRunId = $"enc-run-{status}";
        _idEncryption.TryDecrypt(encRunId).Returns(runId);

        _runRepository
            .GetByIdAsync(runId, Arg.Any<CancellationToken>())
            .Returns(new PayrollRun { Id = runId, TenantId = _tenantId, Status = status });

        var result = await _paymentHandler.Handle(
            new RecordPayrollPaymentReferenceCommand(
                encRunId,
                new RecordPayrollPaymentReferenceRequest("TX-001", "BankTransfer")
            ),
            CancellationToken.None
        );

        Assert.False(result.IsSuccess);
        Assert.Equal("RunNotFinalized", result.Error.Code);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("", "BankTransfer", "EmptyReferenceNumber")]
    [InlineData("   ", "BankTransfer", "EmptyReferenceNumber")]
    [InlineData("TX-001", "", "EmptyPaymentMethod")]
    [InlineData("TX-001", "   ", "EmptyPaymentMethod")]
    public async Task RecordPaymentReference_BlankRequiredFields_FailValidation(
        string referenceNumber,
        string paymentMethod,
        string expectedCode
    )
    {
        var runId = Guid.NewGuid();
        var encRunId = "enc-run-blank";
        _idEncryption.TryDecrypt(encRunId).Returns(runId);

        _runRepository
            .GetByIdAsync(runId, Arg.Any<CancellationToken>())
            .Returns(
                new PayrollRun
                {
                    Id = runId,
                    TenantId = _tenantId,
                    Status = PayrollRunStatus.Finalized,
                    PaymentStatus = PayrollPaymentStatus.NotReported,
                }
            );

        var result = await _paymentHandler.Handle(
            new RecordPayrollPaymentReferenceCommand(
                encRunId,
                new RecordPayrollPaymentReferenceRequest(referenceNumber, paymentMethod)
            ),
            CancellationToken.None
        );

        Assert.False(result.IsSuccess);
        Assert.Equal(expectedCode, result.Error.Code);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RecordPaymentReference_ConcurrentUpdateException_PropagatesWithoutFalseSuccess()
    {
        var runId = Guid.NewGuid();
        var encRunId = "enc-run-conc";
        _idEncryption.TryDecrypt(encRunId).Returns(runId);

        var finalizedRun = new PayrollRun
        {
            Id = runId,
            TenantId = _tenantId,
            Status = PayrollRunStatus.Finalized,
            PaymentStatus = PayrollPaymentStatus.NotReported,
        };
        _runRepository.GetByIdAsync(runId, Arg.Any<CancellationToken>()).Returns(finalizedRun);
        _unitOfWork
            .SaveChangesAsync(Arg.Any<CancellationToken>())
            .ThrowsAsync(new DbUpdateConcurrencyException("Concurrent payroll payment update."));

        var command = new RecordPayrollPaymentReferenceCommand(
            encRunId,
            new RecordPayrollPaymentReferenceRequest("TX-CONC-1", "BankTransfer")
        );

        Assert.IsAssignableFrom<IIdempotentCommand>(command);
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() =>
            _paymentHandler.Handle(command, CancellationToken.None)
        );
    }

    [Fact]
    public async Task Payslip_AuthorizedOperator_ReturnsFullConfidentiallyScopedPayslip()
    {
        var resultId = Guid.NewGuid();
        var encResultId = "enc-res-1";
        var encRunId = "enc-run-1";
        _idEncryption.TryDecrypt(encResultId).Returns(resultId);
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns("enc-str");

        var staff = new StaffMember
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            FirstName = "Kareem",
            LastName = "Hassan",
            EmployeeCode = "EMP-00777",
            JobTitle = "Principal Engineer",
        };

        var empResult = new PayrollEmployeeResult
        {
            Id = resultId,
            StaffMemberId = staff.Id,
            StaffMember = staff,
            GrossEarnings = 30_000m,
            EmployeeStatutoryWithholdings = 6_542.84m,
            EmployerStatutoryContributions = 3_131.25m,
            NetPayable = 23_457.16m,
            WageBasis = WageBasis.Monthly,
            LineItems = new List<PayrollLineItem>
            {
                new()
                {
                    Id = Guid.NewGuid(),
                    LineType = PayrollLineType.EmployeeSocialInsurance,
                    Amount = 1_837m,
                    Description = "Employee SI (11%)",
                },
                new()
                {
                    Id = Guid.NewGuid(),
                    LineType = PayrollLineType.IncomeTaxWithholding,
                    Amount = 4_690.84m,
                    Description = "Income Tax",
                },
                new()
                {
                    Id = Guid.NewGuid(),
                    LineType = PayrollLineType.MartyrsFund,
                    Amount = 15m,
                    Description = "Martyrs Fund",
                },
                new()
                {
                    Id = Guid.NewGuid(),
                    LineType = PayrollLineType.EmployerSocialInsurance,
                    Amount = 3_131.25m,
                    Description = "Employer SI (18.75%)",
                },
            },
        };

        _runRepository
            .GetEmployeeResultByIdAsync(resultId, Arg.Any<CancellationToken>())
            .Returns(empResult);

        var query = new GetEmployeePayslipQuery(encRunId, encResultId);
        var result = await _payslipHandler.Handle(query, CancellationToken.None);

        Assert.True(result.IsSuccess);
        var payslip = result.Value;
        Assert.Equal(30_000m, payslip.GrossEarnings);
        Assert.Equal(1_837m, payslip.EmployeeSocialInsurance);
        Assert.Equal(4_690.84m, payslip.IncomeTaxWithholding);
        Assert.Equal(15m, payslip.MartyrsFund);
        Assert.Equal(3_131.25m, payslip.EmployerSocialInsurance);
        Assert.Equal(23_457.16m, payslip.NetPayable);
        Assert.Equal("Kareem Hassan", payslip.EmployeeName);
    }

    [Fact]
    public async Task Payslip_SelfServiceStaffMember_AccessesOwnPayslipWithoutUserPermissions()
    {
        var resultId = Guid.NewGuid();
        var encResultId = "enc-res-self";
        var encRunId = "enc-run-self";
        _idEncryption.TryDecrypt(encResultId).Returns(resultId);
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns("enc-str");

        var selfUserId = Guid.NewGuid();
        _currentUser.Id.Returns(selfUserId);
        _currentUser.IsAuthenticated.Returns(true);
        _currentUser.IsOperationalUser.Returns(true);
        _currentUser.GetClaim("principal_type").Returns("user");
        _currentUser.HasPermission("payroll.view").Returns(false);
        _currentUser.HasPermission("payroll.view-sensitive").Returns(false);

        var staff = new StaffMember
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            IdentityUserId = selfUserId, // Own user identity
            FirstName = "Nour",
            LastName = "Adel",
            EmployeeCode = "EMP-00888",
            JobTitle = "UX Designer",
        };
        _staffReader
            .GetActiveStaffIdForUserAsync(_tenantId, selfUserId, Arg.Any<CancellationToken>())
            .Returns(staff.Id);

        var empResult = new PayrollEmployeeResult
        {
            Id = resultId,
            StaffMemberId = staff.Id,
            StaffMember = staff,
            GrossEarnings = 15_000m,
            NetPayable = 12_800m,
            WageBasis = WageBasis.Monthly,
            LineItems = new List<PayrollLineItem>(),
        };

        _runRepository
            .GetEmployeeResultByIdAsync(resultId, Arg.Any<CancellationToken>())
            .Returns(empResult);

        var query = new GetEmployeePayslipQuery(encRunId, encResultId);
        var result = await _payslipHandler.Handle(query, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("Nour Adel", result.Value.EmployeeName);
        Assert.Equal(15_000m, result.Value.GrossEarnings);
    }

    [Fact]
    public async Task Payslip_UnresolvedIdentityUserId_DoesNotGrantSelfServiceAccess()
    {
        var resultId = Guid.NewGuid();
        const string encResultId = "enc-res-unlinked-self";
        var actorUserId = Guid.NewGuid();
        var staffId = Guid.NewGuid();
        _idEncryption.TryDecrypt(encResultId).Returns(resultId);
        _currentUser.Id.Returns(actorUserId);
        _currentUser.IsAuthenticated.Returns(true);
        _currentUser.IsOperationalUser.Returns(true);
        _currentUser.GetClaim("principal_type").Returns("user");
        _currentUser.HasPermission("payroll.view").Returns(false);
        _currentUser.HasPermission("payroll.view-sensitive").Returns(false);
        _runRepository
            .GetEmployeeResultByIdAsync(resultId, Arg.Any<CancellationToken>())
            .Returns(
                new PayrollEmployeeResult
                {
                    Id = resultId,
                    TenantId = _tenantId,
                    StaffMemberId = staffId,
                    StaffMember = new StaffMember
                    {
                        Id = staffId,
                        TenantId = _tenantId,
                        IdentityUserId = actorUserId,
                        FirstName = "Unlinked",
                        LastName = "Staff",
                    },
                    LineItems = [],
                }
            );
        _staffReader
            .GetActiveStaffIdForUserAsync(_tenantId, actorUserId, Arg.Any<CancellationToken>())
            .Returns((Guid?)null);

        var result = await _payslipHandler.Handle(
            new GetEmployeePayslipQuery("enc-run", encResultId),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("PayslipForbidden");
    }
}
