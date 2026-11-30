using System.Linq.Expressions;
using Academy.Application.Abstractions;
using Academy.Application.Commands;
using Academy.Application.DTOs;
using Academy.Application.Queries;
using Academy.Domain.Entities;
using Academy.Domain.Enums;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Sports;
using Core.Application.Common;
using Core.Application.Localization;
using NSubstitute;

namespace Academy.Application.Tests.Programs;

public class ProgramTests
{
    private readonly IAcademyRepository<AcademyProgram> _programRepository = Substitute.For<
        IAcademyRepository<AcademyProgram>
    >();
    private readonly IAcademyUnitOfWork _unitOfWork = Substitute.For<IAcademyUnitOfWork>();
    private readonly ISportsCoreContract _sportsContract =
        AcademyTestDoubles.DefaultSportsContract();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();

    private readonly CreateProgramCommandHandler _createHandler;
    private readonly PublishProgramCommandHandler _publishHandler;

    public ProgramTests()
    {
        _createHandler = new CreateProgramCommandHandler(
            _programRepository,
            _unitOfWork,
            _sportsContract,
            _currentUser,
            _localizer,
            AcademyTestDoubles.EnabledFeatures()
        );

        _publishHandler = new PublishProgramCommandHandler(
            _programRepository,
            _unitOfWork,
            _currentUser,
            AcademyTestDoubles.EnabledFeatures()
        );
    }

    [Fact]
    public async Task CreateProgram_WithValidSportAndAgeBounds_Succeeds()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        var sportId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);

        _sportsContract
            .GetSportByIdAsync(sportId, Arg.Any<CancellationToken>())
            .Returns(new SportDto(sportId, "FB", "Football", "كرة القدم", null, null, true));

        var command = new CreateProgramCommand(
            SportId: sportId,
            DisciplineId: null,
            Code: "PROG-FB-01",
            NameEn: "Junior Football Development",
            NameAr: "تطوير كرة القدم للناشئين",
            DescriptionEn: "Foundational training",
            DescriptionAr: "تدريب تأسيسي",
            MinAge: 6,
            MaxAge: 12,
            Level: ProgramLevel.Beginner,
            GenderCriteria: GenderCriteria.Mixed
        );

        // Act
        var result = await _createHandler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().NotBeNull();
        result.Value.Code.Should().Be("PROG-FB-01");
        result.Value.SportId.Should().Be(sportId);
        result.Value.Status.Should().Be("Draft");
        result.Value.MinAge.Should().Be(6);
        result.Value.MaxAge.Should().Be(12);

        await _programRepository
            .Received(1)
            .AddAsync(Arg.Any<AcademyProgram>(), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateProgram_InvalidAgeBounds_FailsValidation()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);

        var command = new CreateProgramCommand(
            SportId: Guid.NewGuid(),
            DisciplineId: null,
            Code: "PROG-INV-01",
            NameEn: "Invalid Age Program",
            NameAr: "برنامج غير صالح",
            DescriptionEn: null,
            DescriptionAr: null,
            MinAge: 16,
            MaxAge: 10, // Invalid: MaxAge < MinAge
            Level: ProgramLevel.Beginner,
            GenderCriteria: GenderCriteria.Mixed
        );

        // Act
        var result = await _createHandler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Type.Should().Be(Core.Application.Common.ErrorType.Validation);
    }

    [Fact]
    public async Task CreateProgram_NonExistentSport_FailsNotFound()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        var sportId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);

        _sportsContract
            .GetSportByIdAsync(sportId, Arg.Any<CancellationToken>())
            .Returns(Result.Failure<SportDto>(Error.NotFound("Sport not found.")));

        var command = new CreateProgramCommand(
            SportId: sportId,
            DisciplineId: null,
            Code: "PROG-ERR-01",
            NameEn: "Non-Existent Sport Program",
            NameAr: "رياضة غير موجودة",
            DescriptionEn: null,
            DescriptionAr: null,
            MinAge: 6,
            MaxAge: 12,
            Level: ProgramLevel.Beginner,
            GenderCriteria: GenderCriteria.Mixed
        );

        // Act
        var result = await _createHandler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Type.Should().Be(Core.Application.Common.ErrorType.NotFound);
    }

    [Fact]
    public async Task PublishProgram_ValidProgram_SetsStatusToPublished()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        var programId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);

        var existingProgram = new AcademyProgram
        {
            Id = programId,
            TenantId = tenantId,
            SportId = Guid.NewGuid(),
            Code = "PROG-ACT-01",
            NameEn = "Publishable Program",
            NameAr = "برنامج للنشر",
            MinAge = 7,
            MaxAge = 14,
            Status = ProgramStatus.Draft,
            Version = 1,
        };

        _programRepository
            .GetByIdAsync(programId, Arg.Any<CancellationToken>())
            .Returns(existingProgram);

        var command = new PublishProgramCommand(programId);

        // Act
        var result = await _publishHandler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Status.Should().Be("Published");
        result.Value.Version.Should().Be(2);

        _programRepository
            .Received(1)
            .Update(Arg.Is<AcademyProgram>(p => p.Status == ProgramStatus.Published));
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetProgramsQuery_ReconcilesDistinctGroupCounts_AcrossMultiTermOfferings()
    {
        // Arrange (DEF-004)
        var tenantId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);

        var program1 = new AcademyProgram
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            SportId = Guid.NewGuid(),
            Code = "PROG-01",
            NameEn = "Youth Football Academy",
            Status = ProgramStatus.Published,
        };
        var program2 = new AcademyProgram
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            SportId = Guid.NewGuid(),
            Code = "PROG-02",
            NameEn = "Junior Swimming Academy",
            Status = ProgramStatus.Published,
        };

        _programRepository
            .GetAllAsync(Arg.Any<CancellationToken>())
            .Returns(new List<AcademyProgram> { program1, program2 });
        _programRepository
            .FindAsync(
                Arg.Any<Expression<Func<AcademyProgram, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<AcademyProgram> { program1, program2 });

        var offering1 = new ProgramOffering
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            ProgramId = program1.Id,
            NameEn = "Fall Term",
        };
        var offering2 = new ProgramOffering
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            ProgramId = program1.Id,
            NameEn = "Spring Term",
        };
        var offering3 = new ProgramOffering
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            ProgramId = program2.Id,
            NameEn = "Annual Term",
        };

        var offeringRepo = Substitute.For<IAcademyRepository<ProgramOffering>>();
        offeringRepo
            .FindAsync(
                Arg.Any<Expression<Func<ProgramOffering, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<ProgramOffering> { offering1, offering2, offering3 });

        var group1 = new TrainingGroup
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            OfferingId = offering1.Id,
            NameEn = "U10 Squad A",
        };
        var group2 = new TrainingGroup
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            OfferingId = offering2.Id,
            NameEn = "U12 Squad B",
        };
        var group3 = new TrainingGroup
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            OfferingId = offering3.Id,
            NameEn = "Swim Starters",
        };

        var groupRepo = Substitute.For<IAcademyRepository<TrainingGroup>>();
        groupRepo
            .FindAsync(
                Arg.Any<Expression<Func<TrainingGroup, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<TrainingGroup> { group1, group2, group3 });

        var handler = new GetProgramsQueryHandler(
            _programRepository,
            _currentUser,
            offeringRepo,
            groupRepo
        );

        // Act
        var result = await handler.Handle(new GetProgramsQuery(), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().HaveCount(2);

        var p1Dto = result.Value.Single(p => p.Id == program1.Id);
        var p2Dto = result.Value.Single(p => p.Id == program2.Id);

        p1Dto.GroupsCount.Should().Be(2);
        p2Dto.GroupsCount.Should().Be(1);

        // Cross-module reconciliation invariant: sum across programs matches total distinct training groups
        var totalProgramGroupsSum = result.Value.Sum(p => p.GroupsCount);
        totalProgramGroupsSum.Should().Be(3);
    }
}
