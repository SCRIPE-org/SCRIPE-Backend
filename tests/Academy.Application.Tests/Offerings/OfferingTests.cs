using Academy.Application.Abstractions;
using Academy.Application.Commands;
using Academy.Application.DTOs;
using Academy.Domain.Entities;
using Academy.Domain.Enums;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Localization;
using NSubstitute;

namespace Academy.Application.Tests.Offerings;

public class OfferingTests
{
    private readonly IAcademyRepository<ProgramOffering> _offeringRepository = Substitute.For<
        IAcademyRepository<ProgramOffering>
    >();
    private readonly IAcademyRepository<AcademyProgram> _programRepository = Substitute.For<
        IAcademyRepository<AcademyProgram>
    >();
    private readonly IAcademyRepository<AcademySeason> _seasonRepository = Substitute.For<
        IAcademyRepository<AcademySeason>
    >();
    private readonly IAcademyRepository<ExternalLocation> _locationRepository = Substitute.For<
        IAcademyRepository<ExternalLocation>
    >();
    private readonly IAcademyUnitOfWork _unitOfWork = Substitute.For<IAcademyUnitOfWork>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();

    private readonly CreateProgramOfferingCommandHandler _createHandler;

    public OfferingTests()
    {
        _createHandler = new CreateProgramOfferingCommandHandler(
            _offeringRepository,
            _programRepository,
            _seasonRepository,
            _locationRepository,
            _unitOfWork,
            _currentUser,
            _localizer,
            AcademyTestDoubles.AllowAllBranches()
        );
    }

    [Fact]
    public async Task CreateOffering_WithAuthorizedBranchAndValidData_Succeeds()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        var branchId = Guid.NewGuid();
        var programId = Guid.NewGuid();
        var seasonId = Guid.NewGuid();

        _currentUser.TenantId.Returns(tenantId);
        _currentUser.CanAccessTenant(tenantId).Returns(true);
        _currentUser.HasRole("TenantAdmin").Returns(true);
        // Leadership authority
        _currentUser.HasPermission("academy-programs.create").Returns(true);
        _currentUser.HasPermission("academy-overview.view").Returns(true);

        _programRepository
            .GetByIdAsync(programId, Arg.Any<CancellationToken>())
            .Returns(new AcademyProgram { Id = programId, TenantId = tenantId });

        _seasonRepository
            .GetByIdAsync(seasonId, Arg.Any<CancellationToken>())
            .Returns(new AcademySeason { Id = seasonId, TenantId = tenantId });

        var command = new CreateProgramOfferingCommand(
            ProgramId: programId,
            BranchId: branchId,
            SeasonId: seasonId,
            ExternalLocationId: null,
            NameEn: "Term 1 Evening Academy",
            NameAr: "أكاديمية الفصل الأول المسائية",
            StartDate: new DateOnly(2026, 9, 1),
            EndDate: new DateOnly(2026, 12, 15),
            MaxCapacity: 25,
            MinCapacity: 5
        );

        // Act
        var result = await _createHandler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().NotBeNull();
        result.Value.BranchId.Should().Be(branchId);
        result.Value.MaxCapacity.Should().Be(25);
        result.Value.MinCapacity.Should().Be(5);
        result.Value.Status.Should().Be("Draft");

        await _offeringRepository
            .Received(1)
            .AddAsync(Arg.Any<ProgramOffering>(), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateOffering_UserWithoutBranchAuthority_IsForbidden()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        var branchId = Guid.NewGuid();
        var otherBranchId = Guid.NewGuid();

        _currentUser.TenantId.Returns(tenantId);
        _currentUser.CanAccessTenant(tenantId).Returns(true);
        // No leadership permission
        _currentUser.HasPermission("academy-programs.create").Returns(false);
        _currentUser.HasPermission("academy-programs.manage").Returns(false);
        _currentUser.HasPermission("academy-overview.view").Returns(false);

        var command = new CreateProgramOfferingCommand(
            ProgramId: Guid.NewGuid(),
            BranchId: branchId, // Attempting to create at branchId without grant
            SeasonId: Guid.NewGuid(),
            ExternalLocationId: null,
            NameEn: "Unauthorized Offering",
            NameAr: "عرض غير مصرح",
            StartDate: new DateOnly(2026, 9, 1),
            EndDate: new DateOnly(2026, 12, 15),
            MaxCapacity: 20
        );

        // Act
        var deniedOfferingHandler = new CreateProgramOfferingCommandHandler(
            _offeringRepository,
            _programRepository,
            _seasonRepository,
            _locationRepository,
            _unitOfWork,
            _currentUser,
            _localizer,
            AcademyTestDoubles.SingleBranchScope(otherBranchId)
        );
        var result = await deniedOfferingHandler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Type.Should().Be(Core.Application.Common.ErrorType.Forbidden);
    }

    [Fact]
    public async Task CreateOffering_EndDateBeforeStartDate_FailsValidation()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        var branchId = Guid.NewGuid();

        _currentUser.TenantId.Returns(tenantId);
        _currentUser.CanAccessTenant(tenantId).Returns(true);
        _currentUser.HasRole("TenantAdmin").Returns(true);
        _currentUser.HasPermission("academy-programs.create").Returns(true);
        _currentUser.HasPermission("academy-overview.view").Returns(true);

        var command = new CreateProgramOfferingCommand(
            ProgramId: Guid.NewGuid(),
            BranchId: branchId,
            SeasonId: Guid.NewGuid(),
            ExternalLocationId: null,
            NameEn: "Invalid Dates Offering",
            NameAr: "عرض بتواريخ خاطئة",
            StartDate: new DateOnly(2026, 12, 15),
            EndDate: new DateOnly(2026, 9, 1), // Invalid
            MaxCapacity: 20
        );

        // Act
        var result = await _createHandler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Type.Should().Be(Core.Application.Common.ErrorType.Validation);
    }

    [Fact]
    public async Task CreateOffering_MaxCapacityLessThanMin_FailsValidation()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        var branchId = Guid.NewGuid();

        _currentUser.TenantId.Returns(tenantId);
        _currentUser.CanAccessTenant(tenantId).Returns(true);
        _currentUser.HasRole("TenantAdmin").Returns(true);
        _currentUser.HasPermission("academy-programs.create").Returns(true);
        _currentUser.HasPermission("academy-overview.view").Returns(true);

        var command = new CreateProgramOfferingCommand(
            ProgramId: Guid.NewGuid(),
            BranchId: branchId,
            SeasonId: Guid.NewGuid(),
            ExternalLocationId: null,
            NameEn: "Invalid Capacity Offering",
            NameAr: "عرض بسعة خاطئة",
            StartDate: new DateOnly(2026, 9, 1),
            EndDate: new DateOnly(2026, 12, 15),
            MaxCapacity: 5,
            MinCapacity: 10 // Invalid: MaxCapacity < MinCapacity
        );

        // Act
        var result = await _createHandler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Type.Should().Be(Core.Application.Common.ErrorType.Validation);
    }
}
