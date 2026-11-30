using Academy.Application.Abstractions;
using Academy.Application.Commands;
using Academy.Application.DTOs;
using Academy.Domain.Entities;
using Academy.Domain.Enums;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using NSubstitute;

namespace Academy.Application.Tests.Seasons;

public class SeasonCommandTests
{
    private readonly IAcademyRepository<AcademySeason> _seasonRepository = Substitute.For<
        IAcademyRepository<AcademySeason>
    >();
    private readonly IAcademyUnitOfWork _unitOfWork = Substitute.For<IAcademyUnitOfWork>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();

    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly CreateSeasonCommandHandler _createHandler;
    private readonly UpdateSeasonCommandHandler _updateHandler;

    public SeasonCommandTests()
    {
        _currentUser.TenantId.Returns(_tenantId);
        _createHandler = new CreateSeasonCommandHandler(
            _seasonRepository,
            _unitOfWork,
            _currentUser,
            _localizer
        );
        _updateHandler = new UpdateSeasonCommandHandler(
            _seasonRepository,
            _unitOfWork,
            _currentUser,
            _localizer
        );
    }

    [Fact]
    public async Task CreateSeason_WithValidPayload_ReturnsSuccess()
    {
        var command = new CreateSeasonCommand(
            "2026/2027 Main Season",
            "الموسم الرئيسي 2026/2027",
            new DateOnly(2026, 9, 1),
            new DateOnly(2027, 8, 31)
        );

        var result = await _createHandler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.NameEn.Should().Be("2026/2027 Main Season");
        result.Value.Status.Should().Be("Draft");
        await _seasonRepository
            .Received(1)
            .AddAsync(Arg.Any<AcademySeason>(), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpdateSeason_WithValidPayload_UpdatesAndReturnsSuccess()
    {
        var seasonId = Guid.NewGuid();
        var existingSeason = new AcademySeason
        {
            Id = seasonId,
            TenantId = _tenantId,
            NameEn = "Old Name",
            NameAr = "اسم قديم",
            StartDate = new DateOnly(2026, 9, 1),
            EndDate = new DateOnly(2027, 5, 31),
            Status = SeasonStatus.Draft,
        };

        _seasonRepository
            .GetByIdAsync(seasonId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<AcademySeason?>(existingSeason));

        var command = new UpdateSeasonCommand(
            seasonId,
            "2026/2027 Updated Season",
            "الموسم المحدث 2026/2027",
            new DateOnly(2026, 9, 1),
            new DateOnly(2027, 8, 31),
            SeasonStatus.Active
        );

        var result = await _updateHandler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.NameEn.Should().Be("2026/2027 Updated Season");
        result.Value.Status.Should().Be("Active");
        existingSeason.Status.Should().Be(SeasonStatus.Active);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpdateSeason_CrossTenantIsolation_ReturnsNotFound()
    {
        var seasonId = Guid.NewGuid();
        var otherTenantSeason = new AcademySeason
        {
            Id = seasonId,
            TenantId = Guid.NewGuid(), // Different tenant
            NameEn = "Tenant B Season",
            NameAr = "موسم مستأجر آخر",
            StartDate = new DateOnly(2026, 9, 1),
            EndDate = new DateOnly(2027, 5, 31),
            Status = SeasonStatus.Draft,
        };

        _seasonRepository
            .GetByIdAsync(seasonId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<AcademySeason?>(otherTenantSeason));

        var command = new UpdateSeasonCommand(
            seasonId,
            "Attempted Hijack",
            "محاولة تعديل",
            new DateOnly(2026, 9, 1),
            new DateOnly(2027, 8, 31),
            SeasonStatus.Active
        );

        var result = await _updateHandler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("Season");
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpdateSeason_InvalidDates_ReturnsValidationError()
    {
        var seasonId = Guid.NewGuid();
        var command = new UpdateSeasonCommand(
            seasonId,
            "Valid Name",
            "اسم صالح",
            new DateOnly(2027, 8, 31),
            new DateOnly(2026, 9, 1), // End before start
            SeasonStatus.Active
        );

        var result = await _updateHandler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("EndDate");
    }
}
