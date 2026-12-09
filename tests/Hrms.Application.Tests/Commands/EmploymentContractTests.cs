using AstraFlow.Assertions;
using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Security;
using Hrms.Application.Abstractions;
using Hrms.Application.Commands.EmploymentContracts;
using Hrms.Application.DTOs;
using Hrms.Application.Mapping;
using Hrms.Application.Queries;
using Hrms.Domain.Entities;
using Hrms.Domain.Interfaces;
using NSubstitute;
using Xunit;

namespace Hrms.Application.Tests.Commands;

public class EmploymentContractTests
{
    private readonly IEmploymentContractRepository _contractRepository =
        Substitute.For<IEmploymentContractRepository>();
    private readonly IStaffMemberRepository _staffRepository =
        Substitute.For<IStaffMemberRepository>();
    private readonly IEmploymentLifecycleChangeRepository _lifecycleRepository =
        Substitute.For<IEmploymentLifecycleChangeRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IHrmsUnitOfWork _unitOfWork = Substitute.For<IHrmsUnitOfWork>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IOperationalScopeAccessResolver _scopeResolver =
        Substitute.For<IOperationalScopeAccessResolver>();
    private readonly SecureIdMapper _ids;
    private readonly IServiceProvider _serviceProvider = Substitute.For<IServiceProvider>();

    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _staffId = Guid.NewGuid();
    private readonly string _staffEncryptedId = "enc-staff-123";

    public EmploymentContractTests()
    {
        _currentUser.TenantId.Returns(_tenantId);
        _currentUser.IsSuperAdmin.Returns(false);
        _scopeResolver
            .HasTenantWideScopeAsync(
                _tenantId,
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        _idEncryption.TryDecrypt(_staffEncryptedId).Returns(_staffId);
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns(ci => $"enc-{ci.Arg<Guid>()}");
        _ids = new SecureIdMapper(new ScripeSecureIdCodec(_idEncryption));
    }

    [Fact]
    public async Task CreateContract_WithValidFixedTerm_ShouldSucceedAndRecordLifecycle()
    {
        var staff = new StaffMember
        {
            Id = _staffId,
            TenantId = _tenantId,
            FirstName = "Karim",
            LastName = "Hassan",
            JobTitle = "Senior Software Engineer",
        };
        _staffRepository.GetByIdAsync(_staffId, Arg.Any<CancellationToken>()).Returns(staff);
        _contractRepository
            .GenerateNextContractNumberAsync(_tenantId, Arg.Any<CancellationToken>())
            .Returns("CNT-2026-0001");
        _contractRepository
            .ContractNumberExistsAsync(
                _tenantId,
                "CNT-2026-0001",
                null,
                Arg.Any<CancellationToken>()
            )
            .Returns(false);
        _contractRepository
            .GetActiveContractByStaffMemberIdAsync(_staffId, Arg.Any<CancellationToken>())
            .Returns((EmploymentContract?)null);

        var handler = new CreateEmploymentContractCommandHandler(
            _contractRepository,
            _staffRepository,
            _lifecycleRepository,
            _idEncryption,
            _unitOfWork,
            _ids,
            _currentUser,
            _serviceProvider,
            _scopeResolver
        );

        var req = new CreateEmploymentContractRequest(
            _staffEncryptedId,
            null,
            "FixedTerm",
            new DateTime(2026, 1, 1),
            new DateTime(2027, 1, 1),
            new DateTime(2025, 12, 15),
            "Lead Architect",
            null,
            "Acme Egypt LLC",
            40m,
            60,
            50000m,
            "EGP",
            null,
            null,
            "Standard full-time employment"
        );

        var result = await handler.Handle(
            new CreateEmploymentContractCommand(req),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.ContractNumber.Should().Be("CNT-2026-0001");
        result.Value.ContractType.Should().Be("FixedTerm");

        await _contractRepository
            .Received(1)
            .AddAsync(
                Arg.Is<EmploymentContract>(c =>
                    c.StaffMemberId == _staffId
                    && c.ContractNumber == "CNT-2026-0001"
                    && c.IsActive == true
                    && c.BaseSalary == 50000m
                ),
                Arg.Any<CancellationToken>()
            );

        await _lifecycleRepository
            .Received(1)
            .AddAsync(
                Arg.Is<EmploymentLifecycleChange>(l =>
                    l.StaffMemberId == _staffId && l.ChangeType == "ContractCreated"
                ),
                Arg.Any<CancellationToken>()
            );

        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateContract_FixedTermWithoutEndDate_ShouldFail()
    {
        var staff = new StaffMember
        {
            Id = _staffId,
            TenantId = _tenantId,
            FirstName = "Sara",
            LastName = "Ali",
        };
        _staffRepository.GetByIdAsync(_staffId, Arg.Any<CancellationToken>()).Returns(staff);

        var handler = new CreateEmploymentContractCommandHandler(
            _contractRepository,
            _staffRepository,
            _lifecycleRepository,
            _idEncryption,
            _unitOfWork,
            _ids,
            _currentUser,
            _serviceProvider,
            _scopeResolver
        );

        var req = new CreateEmploymentContractRequest(
            _staffEncryptedId,
            "CNT-001",
            "FixedTerm",
            new DateTime(2026, 1, 1),
            null, // Missing end date for fixed term!
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null
        );

        var result = await handler.Handle(
            new CreateEmploymentContractCommand(req),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Message.Should().Contain("must specify an end date");
    }

    [Fact]
    public async Task RenewContract_ShouldArchivePreviousAndLinkHistory()
    {
        var prevContractId = Guid.NewGuid();
        var prevContract = new EmploymentContract
        {
            Id = prevContractId,
            TenantId = _tenantId,
            StaffMemberId = _staffId,
            ContractNumber = "CNT-2025-0010",
            ContractType = EmploymentContractType.FixedTerm,
            Status = EmploymentContractStatus.Active,
            StartDate = new DateTime(2025, 1, 1),
            EndDate = new DateTime(2026, 1, 1),
            IsActive = true,
            BaseSalary = 40000m,
        };

        var staff = new StaffMember
        {
            Id = _staffId,
            TenantId = _tenantId,
            FirstName = "Tarek",
            LastName = "Nabil",
        };
        _idEncryption.TryDecrypt("enc-prev-cnt").Returns(prevContractId);
        _contractRepository
            .GetByIdAsync(prevContractId, Arg.Any<CancellationToken>())
            .Returns(prevContract);
        _staffRepository.GetByIdAsync(_staffId, Arg.Any<CancellationToken>()).Returns(staff);
        _contractRepository
            .GenerateNextContractNumberAsync(_tenantId, Arg.Any<CancellationToken>())
            .Returns("CNT-2026-0050");
        _contractRepository
            .ContractNumberExistsAsync(
                _tenantId,
                "CNT-2026-0050",
                null,
                Arg.Any<CancellationToken>()
            )
            .Returns(false);

        var handler = new RenewEmploymentContractCommandHandler(
            _contractRepository,
            _staffRepository,
            _lifecycleRepository,
            _idEncryption,
            _unitOfWork,
            _ids,
            _currentUser,
            _serviceProvider,
            _scopeResolver
        );

        var req = new RenewEmploymentContractRequest(
            "enc-prev-cnt",
            null,
            "IndefiniteTerm",
            new DateTime(2026, 1, 2),
            null,
            new DateTime(2025, 12, 20),
            "Principal Engineer",
            null,
            "Acme Egypt LLC",
            40m,
            60,
            60000m,
            "EGP",
            null,
            null,
            "Promoted to Principal with Indefinite contract",
            "Annual performance review renewal and indefinite term conversion"
        );

        var result = await handler.Handle(
            new RenewEmploymentContractCommand(req),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        prevContract.Status.Should().Be(EmploymentContractStatus.Renewed);
        prevContract.IsActive.Should().BeFalse();

        _contractRepository
            .Received(1)
            .Update(
                Arg.Is<EmploymentContract>(c =>
                    c.Id == prevContractId
                    && c.Status == EmploymentContractStatus.Renewed
                    && c.IsActive == false
                )
            );

        await _contractRepository
            .Received(1)
            .AddAsync(
                Arg.Is<EmploymentContract>(c =>
                    c.PreviousContractId == prevContractId
                    && c.ContractType == EmploymentContractType.IndefiniteTerm
                    && c.IsActive == true
                    && c.BaseSalary == 60000m
                ),
                Arg.Any<CancellationToken>()
            );

        await _lifecycleRepository
            .Received(1)
            .AddAsync(
                Arg.Is<EmploymentLifecycleChange>(l =>
                    l.StaffMemberId == _staffId && l.ChangeType == "ContractRenewed"
                ),
                Arg.Any<CancellationToken>()
            );

        await _unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task TerminateContract_ShouldSetTerminatedStatusAndEndDate()
    {
        var contractId = Guid.NewGuid();
        var contract = new EmploymentContract
        {
            Id = contractId,
            TenantId = _tenantId,
            StaffMemberId = _staffId,
            ContractNumber = "CNT-2025-0010",
            Status = EmploymentContractStatus.Active,
            IsActive = true,
        };

        _idEncryption.TryDecrypt("enc-cnt-99").Returns(contractId);
        _contractRepository
            .GetByIdAsync(contractId, Arg.Any<CancellationToken>())
            .Returns(contract);

        _staffRepository
            .GetByIdAsync(_staffId, Arg.Any<CancellationToken>())
            .Returns(new StaffMember { Id = _staffId, TenantId = _tenantId });

        var handler = new TerminateEmploymentContractCommandHandler(
            _contractRepository,
            _lifecycleRepository,
            _idEncryption,
            _unitOfWork,
            _currentUser,
            _staffRepository,
            _scopeResolver
        );

        var req = new TerminateEmploymentContractRequest(
            new DateTime(2026, 6, 30),
            "Mutual agreement separation"
        );
        var result = await handler.Handle(
            new TerminateEmploymentContractCommand("enc-cnt-99", req),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        contract.Status.Should().Be(EmploymentContractStatus.Terminated);
        contract.IsActive.Should().BeFalse();
        contract.EndDate.Should().Be(new DateTime(2026, 6, 30));

        await _lifecycleRepository
            .Received(1)
            .AddAsync(
                Arg.Is<EmploymentLifecycleChange>(l =>
                    l.StaffMemberId == _staffId && l.ChangeType == "ContractTerminated"
                ),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task UpdateContract_OnActiveContract_AttemptingToAlterCoreTerms_ShouldFail()
    {
        var contractId = Guid.NewGuid();
        var contract = new EmploymentContract
        {
            Id = contractId,
            TenantId = _tenantId,
            StaffMemberId = _staffId,
            ContractType = EmploymentContractType.FixedTerm,
            Status = EmploymentContractStatus.Active,
            StartDate = new DateTime(2026, 1, 1),
            BaseSalary = 50000m,
        };

        _idEncryption.TryDecrypt("enc-cnt-active").Returns(contractId);
        _contractRepository
            .GetByIdAsync(contractId, Arg.Any<CancellationToken>())
            .Returns(contract);

        _staffRepository
            .GetByIdAsync(_staffId, Arg.Any<CancellationToken>())
            .Returns(new StaffMember { Id = _staffId, TenantId = _tenantId });

        var handler = new UpdateEmploymentContractDraftCommandHandler(
            _contractRepository,
            _idEncryption,
            _unitOfWork,
            _ids,
            _serviceProvider,
            _currentUser,
            _staffRepository,
            _scopeResolver
        );

        // Attempting to change salary directly on active contract without renewal
        var req = new UpdateEmploymentContractDraftRequest(
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            65000m, // Changed salary!
            null,
            null,
            null,
            null
        );

        var result = await handler.Handle(
            new UpdateEmploymentContractDraftCommand("enc-cnt-active", req),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result
            .Error.Message.Should()
            .Contain("Signed and active contracts cannot have core terms edited directly");
    }

    [Fact]
    public async Task GetContracts_WithoutSalaryPermission_ShouldMaskBaseSalary()
    {
        var contract = new EmploymentContract
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            StaffMemberId = _staffId,
            ContractNumber = "CNT-001",
            ContractType = EmploymentContractType.FixedTerm,
            Status = EmploymentContractStatus.Active,
            StartDate = new DateTime(2026, 1, 1),
            BaseSalary = 80000m,
        };

        var staff = new StaffMember
        {
            Id = _staffId,
            TenantId = _tenantId,
            FirstName = "Mona",
            LastName = "Zaki",
        };
        _staffRepository.GetByIdAsync(_staffId, Arg.Any<CancellationToken>()).Returns(staff);
        _contractRepository
            .GetByStaffMemberIdAsync(_staffId, Arg.Any<CancellationToken>())
            .Returns(new List<EmploymentContract> { contract });

        // User does NOT have view-salary permission!
        _currentUser.IsSuperAdmin.Returns(false);
        _currentUser.HasPermission("employment-contracts.view-salary").Returns(false);

        var handler = new GetEmploymentContractsByStaffMemberQueryHandler(
            _staffRepository,
            _contractRepository,
            _idEncryption,
            _ids,
            _currentUser,
            _scopeResolver
        );

        var result = await handler.Handle(
            new GetEmploymentContractsByStaffMemberQuery(_staffEncryptedId),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().HaveCount(1);
        result.Value[0].BaseSalary.Should().BeNull(); // BaseSalary is masked!
    }
}
