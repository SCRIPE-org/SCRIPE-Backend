using AstraFlow.Mapper;
using Core.Application.Abstractions;
using AstraFlow.Assertions;
using Hrms.Application.Abstractions;
using Hrms.Application.Commands.Compensation;
using Hrms.Application.DTOs;
using Hrms.Application.Queries.Compensation;
using Hrms.Domain.Entities;
using Hrms.Domain.Enums;
using Hrms.Domain.Interfaces;
using NSubstitute;
using Xunit;

namespace Hrms.Application.Tests.Commands;

public class Phase05Sprint01CompensationTests
{
    private readonly ICompensationRecordRepository _compensationRepository = Substitute.For<ICompensationRecordRepository>();
    private readonly IStaffMemberRepository _staffRepository = Substitute.For<IStaffMemberRepository>();
    private readonly IEmploymentContractRepository _contractRepository = Substitute.For<IEmploymentContractRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IHrmsUnitOfWork _unitOfWork = Substitute.For<IHrmsUnitOfWork>();
    private readonly IMapper _mapper = Substitute.For<IMapper>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();

    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _staffId = Guid.NewGuid();
    private readonly string _staffEncryptedId = "enc-staff-001";

    public Phase05Sprint01CompensationTests()
    {
        _currentUser.TenantId.Returns(_tenantId);
        _currentUser.IsSuperAdmin.Returns(false);
        _currentUser.HasPermission("compensation.view").Returns(true);
        _currentUser.HasPermission("compensation.manage").Returns(true);

        _idEncryption.TryDecrypt(_staffEncryptedId).Returns(_staffId);
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns(ci => $"enc-{ci.Arg<Guid>()}");
    }

    [Fact]
    public async Task RegisterCompensationRate_WithValidData_ShouldSucceed()
    {
        var staff = new StaffMember { Id = _staffId, TenantId = _tenantId, FirstName = "Ahmed", LastName = "Ali" };
        _staffRepository.GetByIdAsync(_staffId, Arg.Any<CancellationToken>()).Returns(staff);
        _compensationRepository.HasOverlappingRateAsync(_staffId, Arg.Any<DateOnly>(), Arg.Any<DateOnly?>(), null, Arg.Any<CancellationToken>())
            .Returns(false);

        _mapper.Map<CompensationRecordResponse>(Arg.Any<CompensationRecord>())
            .Returns(ci =>
            {
                var cr = ci.Arg<CompensationRecord>();
                return new CompensationRecordResponse(
                    "enc-rec-1",
                    _staffEncryptedId,
                    cr.WageBasis,
                    cr.BaseRate,
                    cr.Currency,
                    cr.EffectiveFrom,
                    cr.EffectiveTo,
                    null,
                    null,
                    cr.ChangeReason,
                    cr.Notes,
                    true,
                    DateTime.UtcNow
                );
            });

        var handler = new RegisterCompensationRateCommandHandler(
            _compensationRepository,
            _staffRepository,
            _contractRepository,
            _idEncryption,
            _unitOfWork,
            _mapper,
            _currentUser);

        var req = new RegisterCompensationRequest(
            _staffEncryptedId,
            WageBasis.Monthly,
            35000m,
            "EGP",
            new DateOnly(2026, 1, 1),
            null,
            null,
            "Annual market adjustment",
            "Approved by management"
        );

        var result = await handler.Handle(new RegisterCompensationRateCommand(req), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().NotBeNull();
        result.Value.BaseRate.Should().Be(35000m);
        result.Value.WageBasis.Should().Be(WageBasis.Monthly);
        result.Value.Currency.Should().Be("EGP");

        await _compensationRepository.Received(1).AddAsync(Arg.Is<CompensationRecord>(c =>
            c.StaffMemberId == _staffId &&
            c.BaseRate == 35000m &&
            c.WageBasis == WageBasis.Monthly &&
            c.Currency == "EGP" &&
            c.IsActive), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RegisterCompensationRate_WithOverlappingDate_ShouldFailConflict()
    {
        var staff = new StaffMember { Id = _staffId, TenantId = _tenantId, FirstName = "Ahmed", LastName = "Ali" };
        _staffRepository.GetByIdAsync(_staffId, Arg.Any<CancellationToken>()).Returns(staff);
        _compensationRepository.HasOverlappingRateAsync(_staffId, Arg.Any<DateOnly>(), Arg.Any<DateOnly?>(), null, Arg.Any<CancellationToken>())
            .Returns(true);

        var handler = new RegisterCompensationRateCommandHandler(
            _compensationRepository,
            _staffRepository,
            _contractRepository,
            _idEncryption,
            _unitOfWork,
            _mapper,
            _currentUser);

        var req = new RegisterCompensationRequest(
            _staffEncryptedId,
            WageBasis.Monthly,
            35000m,
            "EGP",
            new DateOnly(2026, 1, 1),
            null
        );

        var result = await handler.Handle(new RegisterCompensationRateCommand(req), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("OverlappingRate");
        await _compensationRepository.DidNotReceive().AddAsync(Arg.Any<CompensationRecord>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpdateCompensationRate_WithValidData_ShouldUpdateFieldsAndSucceed()
    {
        var recordId = Guid.NewGuid();
        var encRecordId = $"enc-{recordId}";
        _idEncryption.TryDecrypt(encRecordId).Returns(recordId);

        var existing = new CompensationRecord
        {
            Id = recordId,
            StaffMemberId = _staffId,
            TenantId = _tenantId,
            WageBasis = WageBasis.Monthly,
            BaseRate = 30000m,
            Currency = "EGP",
            EffectiveFrom = new DateOnly(2026, 1, 1),
            EffectiveTo = null,
            IsActive = true
        };

        _compensationRepository.GetByIdAsync(recordId, Arg.Any<CancellationToken>()).Returns(existing);
        _compensationRepository.HasOverlappingRateAsync(_staffId, Arg.Any<DateOnly>(), Arg.Any<DateOnly?>(), recordId, Arg.Any<CancellationToken>())
            .Returns(false);

        _mapper.Map<CompensationRecordResponse>(existing).Returns(new CompensationRecordResponse(
            encRecordId,
            _staffEncryptedId,
            WageBasis.Monthly,
            32000m,
            "EGP",
            new DateOnly(2026, 1, 1),
            new DateOnly(2026, 12, 31),
            null,
            null,
            "Cost of living adjustment",
            null,
            true,
            DateTime.UtcNow
        ));

        var handler = new UpdateCompensationRateCommandHandler(
            _compensationRepository,
            _idEncryption,
            _unitOfWork,
            _mapper,
            _currentUser);

        var req = new UpdateCompensationRequest(
            WageBasis.Monthly,
            32000m,
            "EGP",
            new DateOnly(2026, 1, 1),
            new DateOnly(2026, 12, 31),
            "Cost of living adjustment",
            null,
            true
        );

        var result = await handler.Handle(new UpdateCompensationRateCommand(encRecordId, req), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        existing.BaseRate.Should().Be(32000m);
        existing.EffectiveTo.Should().Be(new DateOnly(2026, 12, 31));
        _compensationRepository.Received(1).Update(existing);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetStaffCompensation_WhenActiveRecordExists_ShouldReturnCompensationRecordSource()
    {
        var staff = new StaffMember { Id = _staffId, TenantId = _tenantId, FirstName = "Sara", LastName = "Nabil" };
        _staffRepository.GetByIdAsync(_staffId, Arg.Any<CancellationToken>()).Returns(staff);

        var activeRecord = new CompensationRecord
        {
            Id = Guid.NewGuid(),
            StaffMemberId = _staffId,
            WageBasis = WageBasis.Monthly,
            BaseRate = 42000m,
            Currency = "EGP",
            EffectiveFrom = new DateOnly(2026, 1, 1),
            IsActive = true
        };

        _compensationRepository.GetActiveRateOnDateAsync(_staffId, Arg.Any<DateOnly>(), Arg.Any<CancellationToken>())
            .Returns(activeRecord);

        _mapper.Map<CompensationRecordResponse>(activeRecord).Returns(new CompensationRecordResponse(
            "enc-rec",
            _staffEncryptedId,
            WageBasis.Monthly,
            42000m,
            "EGP",
            new DateOnly(2026, 1, 1),
            null,
            null,
            null,
            null,
            null,
            true,
            DateTime.UtcNow
        ));

        _compensationRepository.GetByStaffMemberIdAsync(_staffId, Arg.Any<CancellationToken>())
            .Returns(new List<CompensationRecord> { activeRecord });

        var handler = new GetStaffCompensationQueryHandler(
            _compensationRepository,
            _staffRepository,
            _contractRepository,
            _idEncryption,
            _mapper,
            _currentUser);

        var result = await handler.Handle(new GetStaffCompensationQuery(_staffEncryptedId), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Source.Should().Be("CompensationRecord");
        result.Value.ActiveRate.Should().NotBeNull();
        result.Value.ActiveRate!.BaseRate.Should().Be(42000m);
        result.Value.History.Should().HaveCount(1);
    }

    [Fact]
    public async Task GetStaffCompensation_WhenNoRecordButContractExists_ShouldSynthesizeBaseline()
    {
        var staff = new StaffMember { Id = _staffId, TenantId = _tenantId, FirstName = "Tarek", LastName = "Adel" };
        _staffRepository.GetByIdAsync(_staffId, Arg.Any<CancellationToken>()).Returns(staff);

        _compensationRepository.GetActiveRateOnDateAsync(_staffId, Arg.Any<DateOnly>(), Arg.Any<CancellationToken>())
            .Returns((CompensationRecord?)null);

        var contract = new EmploymentContract
        {
            Id = Guid.NewGuid(),
            StaffMemberId = _staffId,
            ContractNumber = "CNT-2026-0042",
            BaseSalary = 28000m,
            Currency = "EGP",
            StartDate = new DateTime(2026, 1, 1),
            EndDate = new DateTime(2027, 1, 1),
            IsActive = true
        };

        _contractRepository.GetActiveContractByStaffMemberIdAsync(_staffId, Arg.Any<CancellationToken>())
            .Returns(contract);

        _compensationRepository.GetByStaffMemberIdAsync(_staffId, Arg.Any<CancellationToken>())
            .Returns(new List<CompensationRecord>());

        var handler = new GetStaffCompensationQueryHandler(
            _compensationRepository,
            _staffRepository,
            _contractRepository,
            _idEncryption,
            _mapper,
            _currentUser);

        var result = await handler.Handle(new GetStaffCompensationQuery(_staffEncryptedId), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Source.Should().Be("EmploymentContractBaseline");
        result.Value.ActiveRate.Should().NotBeNull();
        result.Value.ActiveRate!.BaseRate.Should().Be(28000m);
        result.Value.ActiveRate!.WageBasis.Should().Be(WageBasis.Monthly);
        result.Value.ActiveRate!.SourceContractNumber.Should().Be("CNT-2026-0042");
    }

    [Fact]
    public async Task GetStaffCompensation_WhenCallerLacksPermission_ShouldRedactBaseRate()
    {
        var staff = new StaffMember { Id = _staffId, TenantId = _tenantId, FirstName = "Sara", LastName = "Nabil" };
        _staffRepository.GetByIdAsync(_staffId, Arg.Any<CancellationToken>()).Returns(staff);

        var activeRecord = new CompensationRecord
        {
            Id = Guid.NewGuid(),
            StaffMemberId = _staffId,
            WageBasis = WageBasis.Monthly,
            BaseRate = 42000m,
            Currency = "EGP",
            EffectiveFrom = new DateOnly(2026, 1, 1),
            IsActive = true
        };

        _compensationRepository.GetActiveRateOnDateAsync(_staffId, Arg.Any<DateOnly>(), Arg.Any<CancellationToken>())
            .Returns(activeRecord);

        _mapper.Map<CompensationRecordResponse>(activeRecord).Returns(new CompensationRecordResponse(
            "enc-rec",
            _staffEncryptedId,
            WageBasis.Monthly,
            42000m,
            "EGP",
            new DateOnly(2026, 1, 1),
            null,
            null,
            null,
            null,
            null,
            true,
            DateTime.UtcNow
        ));

        _compensationRepository.GetByStaffMemberIdAsync(_staffId, Arg.Any<CancellationToken>())
            .Returns(new List<CompensationRecord> { activeRecord });

        // User has NO salary viewing permissions
        var restrictedUser = Substitute.For<ICurrentUser>();
        restrictedUser.TenantId.Returns(_tenantId);
        restrictedUser.IsSuperAdmin.Returns(false);
        restrictedUser.HasPermission("compensation.view").Returns(false);
        restrictedUser.HasPermission("employment-contracts.view-salary").Returns(false);

        var handler = new GetStaffCompensationQueryHandler(
            _compensationRepository,
            _staffRepository,
            _contractRepository,
            _idEncryption,
            _mapper,
            restrictedUser);

        var result = await handler.Handle(new GetStaffCompensationQuery(_staffEncryptedId), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.ActiveRate.Should().NotBeNull();
        result.Value.ActiveRate!.BaseRate.Should().BeNull(); // REDACTED
        result.Value.History[0].BaseRate.Should().BeNull(); // REDACTED
    }
}

