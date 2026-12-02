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

public class Phase05Sprint02CompensationComponentTests
{
    private readonly ICompensationComponentRepository _componentRepository = Substitute.For<ICompensationComponentRepository>();
    private readonly IStaffMemberRepository _staffRepository = Substitute.For<IStaffMemberRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IHrmsUnitOfWork _unitOfWork = Substitute.For<IHrmsUnitOfWork>();
    private readonly IMapper _mapper = Substitute.For<IMapper>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();

    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _staffId = Guid.NewGuid();
    private readonly string _staffEncryptedId = "enc-staff-002";
    private readonly Guid _userId = Guid.NewGuid();

    public Phase05Sprint02CompensationComponentTests()
    {
        _currentUser.TenantId.Returns(_tenantId);
        _currentUser.Id.Returns(_userId);
        _currentUser.IsSuperAdmin.Returns(false);
        _currentUser.HasPermission("compensation-components.view").Returns(true);
        _currentUser.HasPermission("compensation-components.manage").Returns(true);

        _idEncryption.TryDecrypt(_staffEncryptedId).Returns(_staffId);
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns(ci => $"enc-{ci.Arg<Guid>()}");
    }

    [Fact]
    public async Task CreateCompensationComponent_WithValidAllowance_ShouldSucceed()
    {
        var staff = new StaffMember { Id = _staffId, TenantId = _tenantId, FirstName = "Mona", LastName = "Zaki" };
        _staffRepository.GetByIdAsync(_staffId, Arg.Any<CancellationToken>()).Returns(staff);

        _mapper.Map<CompensationComponentResponse>(Arg.Any<CompensationComponent>())
            .Returns(ci =>
            {
                var c = ci.Arg<CompensationComponent>();
                return new CompensationComponentResponse(
                    "enc-comp-1",
                    _staffEncryptedId,
                    c.Category,
                    c.Frequency,
                    c.Title,
                    c.Code,
                    c.Amount,
                    c.Currency,
                    c.EffectiveFrom,
                    c.EffectiveTo,
                    c.IsTaxable,
                    c.IsSubjectToSocialInsurance,
                    c.Status,
                    c.CancellationReason,
                    c.CancelledAt,
                    null,
                    DateTime.UtcNow
                );
            });

        var handler = new CreateCompensationComponentCommandHandler(
            _componentRepository,
            _staffRepository,
            _idEncryption,
            _unitOfWork,
            _mapper,
            _currentUser);

        var req = new CreateCompensationComponentRequest(
            _staffEncryptedId,
            CompensationComponentCategory.Allowance,
            CompensationComponentFrequency.MonthlyRecurring,
            "Housing Allowance",
            "ALLOW-HOUS",
            5000m,
            "EGP",
            new DateOnly(2026, 1, 1),
            null,
            true,
            false
        );

        var result = await handler.Handle(new CreateCompensationComponentCommand(req), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().NotBeNull();
        result.Value.Category.Should().Be(CompensationComponentCategory.Allowance);
        result.Value.Amount.Should().Be(5000m);
        result.Value.Status.Should().Be(CompensationComponentStatus.Active);

        await _componentRepository.Received(1).AddAsync(Arg.Is<CompensationComponent>(c =>
            c.StaffMemberId == _staffId &&
            c.Category == CompensationComponentCategory.Allowance &&
            c.Amount == 5000m &&
            c.Status == CompensationComponentStatus.Active), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateCompensationComponent_WithDeduction_ShouldSucceedAsExplicitLineItem()
    {
        var staff = new StaffMember { Id = _staffId, TenantId = _tenantId, FirstName = "Hany", LastName = "Ramzy" };
        _staffRepository.GetByIdAsync(_staffId, Arg.Any<CancellationToken>()).Returns(staff);

        _mapper.Map<CompensationComponentResponse>(Arg.Any<CompensationComponent>())
            .Returns(ci =>
            {
                var c = ci.Arg<CompensationComponent>();
                return new CompensationComponentResponse(
                    "enc-ded-1",
                    _staffEncryptedId,
                    c.Category,
                    c.Frequency,
                    c.Title,
                    c.Code,
                    c.Amount,
                    c.Currency,
                    c.EffectiveFrom,
                    c.EffectiveTo,
                    c.IsTaxable,
                    c.IsSubjectToSocialInsurance,
                    c.Status,
                    null,
                    null,
                    null,
                    DateTime.UtcNow
                );
            });

        var handler = new CreateCompensationComponentCommandHandler(
            _componentRepository,
            _staffRepository,
            _idEncryption,
            _unitOfWork,
            _mapper,
            _currentUser);

        var req = new CreateCompensationComponentRequest(
            _staffEncryptedId,
            CompensationComponentCategory.Deduction,
            CompensationComponentFrequency.OneTime,
            "Salary Advance Recovery",
            "DED-ADV",
            2000m,
            "EGP",
            new DateOnly(2026, 2, 1),
            new DateOnly(2026, 2, 28)
        );

        var result = await handler.Handle(new CreateCompensationComponentCommand(req), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Category.Should().Be(CompensationComponentCategory.Deduction);
        result.Value.Frequency.Should().Be(CompensationComponentFrequency.OneTime);
    }

    [Fact]
    public async Task UpdateCompensationComponent_WhenActive_ShouldUpdateFields()
    {
        var compId = Guid.NewGuid();
        var encCompId = $"enc-{compId}";
        _idEncryption.TryDecrypt(encCompId).Returns(compId);

        var existing = new CompensationComponent
        {
            Id = compId,
            StaffMemberId = _staffId,
            TenantId = _tenantId,
            Category = CompensationComponentCategory.Allowance,
            Frequency = CompensationComponentFrequency.MonthlyRecurring,
            Title = "Transport Allowance",
            Amount = 1500m,
            Currency = "EGP",
            EffectiveFrom = new DateOnly(2026, 1, 1),
            Status = CompensationComponentStatus.Active
        };

        _componentRepository.GetByIdAsync(compId, Arg.Any<CancellationToken>()).Returns(existing);

        _mapper.Map<CompensationComponentResponse>(existing).Returns(new CompensationComponentResponse(
            encCompId,
            _staffEncryptedId,
            CompensationComponentCategory.Allowance,
            CompensationComponentFrequency.MonthlyRecurring,
            "Transport Allowance",
            null,
            2000m,
            "EGP",
            new DateOnly(2026, 1, 1),
            null,
            false,
            false,
            CompensationComponentStatus.Active,
            null,
            null,
            null,
            DateTime.UtcNow
        ));

        var handler = new UpdateCompensationComponentCommandHandler(
            _componentRepository,
            _idEncryption,
            _unitOfWork,
            _mapper,
            _currentUser);

        var req = new UpdateCompensationComponentRequest(
            "Transport Allowance",
            null,
            2000m,
            "EGP",
            new DateOnly(2026, 1, 1),
            null,
            false,
            false,
            CompensationComponentStatus.Active
        );

        var result = await handler.Handle(new UpdateCompensationComponentCommand(encCompId, req), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        existing.Amount.Should().Be(2000m);
        _componentRepository.Received(1).Update(existing);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpdateCompensationComponent_WhenCancelled_ShouldFailValidation()
    {
        var compId = Guid.NewGuid();
        var encCompId = $"enc-{compId}";
        _idEncryption.TryDecrypt(encCompId).Returns(compId);

        var existing = new CompensationComponent
        {
            Id = compId,
            StaffMemberId = _staffId,
            TenantId = _tenantId,
            Status = CompensationComponentStatus.Cancelled
        };

        _componentRepository.GetByIdAsync(compId, Arg.Any<CancellationToken>()).Returns(existing);

        var handler = new UpdateCompensationComponentCommandHandler(
            _componentRepository,
            _idEncryption,
            _unitOfWork,
            _mapper,
            _currentUser);

        var req = new UpdateCompensationComponentRequest(
            "Transport Allowance",
            null,
            2000m,
            "EGP",
            new DateOnly(2026, 1, 1),
            null,
            false,
            false,
            CompensationComponentStatus.Active
        );

        var result = await handler.Handle(new UpdateCompensationComponentCommand(encCompId, req), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("CannotUpdateCancelled");
    }

    [Fact]
    public async Task CancelCompensationComponent_WithValidReason_ShouldMarkCancelledWithAudit()
    {
        var compId = Guid.NewGuid();
        var encCompId = $"enc-{compId}";
        _idEncryption.TryDecrypt(encCompId).Returns(compId);

        var existing = new CompensationComponent
        {
            Id = compId,
            StaffMemberId = _staffId,
            TenantId = _tenantId,
            Status = CompensationComponentStatus.Active
        };

        _componentRepository.GetByIdAsync(compId, Arg.Any<CancellationToken>()).Returns(existing);

        _mapper.Map<CompensationComponentResponse>(existing).Returns(new CompensationComponentResponse(
            encCompId,
            _staffEncryptedId,
            CompensationComponentCategory.Bonus,
            CompensationComponentFrequency.OneTime,
            "Sign-on bonus",
            null,
            10000m,
            "EGP",
            new DateOnly(2026, 1, 1),
            null,
            false,
            false,
            CompensationComponentStatus.Cancelled,
            "Employee resigned prior to payout",
            DateTime.UtcNow,
            "enc-user-1",
            DateTime.UtcNow
        ));

        var handler = new CancelCompensationComponentCommandHandler(
            _componentRepository,
            _idEncryption,
            _unitOfWork,
            _mapper,
            _currentUser);

        var req = new CancelCompensationComponentRequest("Employee resigned prior to payout");

        var result = await handler.Handle(new CancelCompensationComponentCommand(encCompId, req), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        existing.Status.Should().Be(CompensationComponentStatus.Cancelled);
        existing.CancellationReason.Should().Be("Employee resigned prior to payout");
        existing.CancelledByUserId.Should().Be(_userId);
        existing.CancelledAt.Should().NotBeNull();
        _componentRepository.Received(1).Update(existing);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetCompensationComponentsSummary_ShouldCalculateCategoryTotalsAndRedactWhenUnauthorized()
    {
        var staff = new StaffMember { Id = _staffId, TenantId = _tenantId, FirstName = "Mona", LastName = "Zaki" };
        _staffRepository.GetByIdAsync(_staffId, Arg.Any<CancellationToken>()).Returns(staff);

        var activeComponents = new List<CompensationComponent>
        {
            new() { Id = Guid.NewGuid(), StaffMemberId = _staffId, Category = CompensationComponentCategory.Allowance, Amount = 3000m, Currency = "EGP", Status = CompensationComponentStatus.Active },
            new() { Id = Guid.NewGuid(), StaffMemberId = _staffId, Category = CompensationComponentCategory.Allowance, Amount = 2000m, Currency = "EGP", Status = CompensationComponentStatus.Active },
            new() { Id = Guid.NewGuid(), StaffMemberId = _staffId, Category = CompensationComponentCategory.Bonus, Amount = 5000m, Currency = "EGP", Status = CompensationComponentStatus.Active },
            new() { Id = Guid.NewGuid(), StaffMemberId = _staffId, Category = CompensationComponentCategory.Commission, Amount = 1500m, Currency = "EGP", Status = CompensationComponentStatus.Active },
            new() { Id = Guid.NewGuid(), StaffMemberId = _staffId, Category = CompensationComponentCategory.Deduction, Amount = 500m, Currency = "EGP", Status = CompensationComponentStatus.Active }
        };

        _componentRepository.GetActiveOnDateAsync(_staffId, Arg.Any<DateOnly>(), Arg.Any<CancellationToken>())
            .Returns(activeComponents);

        _mapper.Map<CompensationComponentResponse>(Arg.Any<CompensationComponent>())
            .Returns(ci =>
            {
                var c = ci.Arg<CompensationComponent>();
                return new CompensationComponentResponse(
                    "enc",
                    _staffEncryptedId,
                    c.Category,
                    c.Frequency,
                    "Item",
                    null,
                    c.Amount,
                    "EGP",
                    new DateOnly(2026, 1, 1),
                    null,
                    false,
                    false,
                    c.Status,
                    null,
                    null,
                    null,
                    DateTime.UtcNow
                );
            });

        // 1. Authorized user test
        var handler = new GetCompensationComponentsSummaryQueryHandler(
            _componentRepository,
            _staffRepository,
            _idEncryption,
            _mapper,
            _currentUser);

        var result = await handler.Handle(new GetCompensationComponentsSummaryQuery(_staffEncryptedId), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.TotalAllowances.Should().Be(5000m);
        result.Value.TotalBonuses.Should().Be(5000m);
        result.Value.TotalCommissions.Should().Be(1500m);
        result.Value.TotalDeductions.Should().Be(500m);
        result.Value.Items.Should().HaveCount(5);

        // 2. Unauthorized user test
        var unauthorizedUser = Substitute.For<ICurrentUser>();
        unauthorizedUser.TenantId.Returns(_tenantId);
        unauthorizedUser.IsSuperAdmin.Returns(false);
        unauthorizedUser.HasPermission("compensation-components.view").Returns(false);
        unauthorizedUser.HasPermission("compensation.view").Returns(false);

        var unauthorizedHandler = new GetCompensationComponentsSummaryQueryHandler(
            _componentRepository,
            _staffRepository,
            _idEncryption,
            _mapper,
            unauthorizedUser);

        var unauthResult = await unauthorizedHandler.Handle(new GetCompensationComponentsSummaryQuery(_staffEncryptedId), CancellationToken.None);

        unauthResult.IsSuccess.Should().BeTrue();
        unauthResult.Value.TotalAllowances.Should().BeNull(); // REDACTED
        unauthResult.Value.TotalBonuses.Should().BeNull(); // REDACTED
        unauthResult.Value.TotalCommissions.Should().BeNull(); // REDACTED
        unauthResult.Value.TotalDeductions.Should().BeNull(); // REDACTED
        unauthResult.Value.Items[0].Amount.Should().BeNull(); // REDACTED
    }
}

