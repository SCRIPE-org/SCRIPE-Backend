using System.Text.Json;
using Academy.Application.Abstractions;
using Academy.Application.Commands;
using Academy.Application.DTOs;
using Academy.Domain.Entities;
using Academy.Domain.Enums;
using Academy.Domain.Policies;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Sports;
using NSubstitute;
using Xunit;

namespace Academy.Application.Tests.Trials;

public sealed class TrialRubricScoringTests
{
    private readonly IAcademyRepository<AcademyTrial> _trialRepo = Substitute.For<
        IAcademyRepository<AcademyTrial>
    >();
    private readonly IAcademyRepository<AcademyAthlete> _athleteRepo = Substitute.For<
        IAcademyRepository<AcademyAthlete>
    >();
    private readonly IAcademyRepository<ProgramOffering> _offeringRepo = Substitute.For<
        IAcademyRepository<ProgramOffering>
    >();
    private readonly IAcademyRepository<AcademyProgram> _programRepo = Substitute.For<
        IAcademyRepository<AcademyProgram>
    >();
    private readonly IAcademyUnitOfWork _unitOfWork = Substitute.For<IAcademyUnitOfWork>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();

    private readonly SubmitTrialEvaluationCommandHandler _handler;

    public TrialRubricScoringTests()
    {
        _currentUser.CanAccessTenant(Arg.Any<Guid>()).Returns(true);
        _currentUser.HasRole("TenantAdmin").Returns(true);
        _currentUser.HasPermission("academy-overview.view").Returns(true);
        _currentUser.HasPermission("academy-programs.manage").Returns(true);

        _handler = new SubmitTrialEvaluationCommandHandler(
            _trialRepo,
            _athleteRepo,
            _offeringRepo,
            _unitOfWork,
            _currentUser,
            _programRepo,
            AcademyTestDoubles.DefaultSportsContract(),
            AcademyTestDoubles.AllowAllBranches(),
            AcademyTestDoubles.UnrestrictedScopeGuard()
        );
    }

    [Fact]
    public void Decimal_Rounding_AwayFromZero_Rounds_8_565_To_8_57_And_8_575_To_8_58()
    {
        // Explicitly test the required arithmetic rounding specification
        decimal val1 = 8.565m;
        decimal val2 = 8.575m;

        decimal rounded1 = Math.Round(val1, 2, MidpointRounding.AwayFromZero);
        decimal rounded2 = Math.Round(val2, 2, MidpointRounding.AwayFromZero);

        rounded1.Should().Be(8.57m);
        rounded2.Should().Be(8.58m);
    }

    [Fact]
    public void Football_Rubric_Configuration_Has_30_20_20_15_15_Weights_Summing_To_100()
    {
        var footballRubric = TrialRubricPolicy.GetActiveRubricForSport(
            TrialRubricPolicy.FootballSportId
        );

        footballRubric.Should().HaveCount(5);
        footballRubric.Select(c => c.WeightPercent).Sum().Should().Be(100m);

        footballRubric[0].Key.Should().Be("ball_control");
        footballRubric[0].WeightPercent.Should().Be(30m);

        footballRubric[1].Key.Should().Be("tactical_awareness");
        footballRubric[1].WeightPercent.Should().Be(20m);

        footballRubric[2].Key.Should().Be("speed_endurance");
        footballRubric[2].WeightPercent.Should().Be(20m);

        footballRubric[3].Key.Should().Be("composure");
        footballRubric[3].WeightPercent.Should().Be(15m);

        footballRubric[4].Key.Should().Be("game_simulation");
        footballRubric[4].WeightPercent.Should().Be(15m);
    }

    [Fact]
    public void CalculateOverallScore_With_Football_Weights_Produces_Accurate_Decimal()
    {
        // Scores: 9.0 (30%), 8.5 (20%), 8.0 (20%), 9.0 (15%), 8.5 (15%)
        // 9.0*0.30 = 2.70
        // 8.5*0.20 = 1.70
        // 8.0*0.20 = 1.60
        // 9.0*0.15 = 1.35
        // 8.5*0.15 = 1.275
        // Sum = 2.70 + 1.70 + 1.60 + 1.35 + 1.275 = 8.625 -> AwayFromZero rounds to 8.63
        var inputs = new List<RubricCriterionInput>
        {
            new("ball_control", "Ball Control", "التحكم", 30m, 9.0m),
            new("tactical_awareness", "Tactical", "التكتيك", 20m, 8.5m),
            new("speed_endurance", "Speed", "السرعة", 20m, 8.0m),
            new("composure", "Composure", "الانضباط", 15m, 9.0m),
            new("game_simulation", "Simulation", "المحاكاة", 15m, 8.5m),
        };

        decimal overall = TrialRubricPolicy.CalculateOverallScore(inputs);
        overall.Should().Be(8.63m);
    }

    [Fact]
    public void Evaluate_Rejects_When_Weights_Do_Not_Sum_To_100()
    {
        var inputs = new List<RubricCriterionInput>
        {
            new("ball_control", "Ball Control", "التحكم", 30m, 8.0m),
            new("tactical_awareness", "Tactical", "التكتيك", 20m, 8.0m),
            new("speed_endurance", "Speed", "السرعة", 20m, 8.0m),
            new("composure", "Composure", "الانضباط", 15m, 8.0m),
            new("game_simulation", "Simulation", "المحاكاة", 10m, 8.0m), // Total 95%
        };

        var result = TrialRubricPolicy.Evaluate(TrialRubricPolicy.FootballSportId, inputs);

        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be("InvalidRubricWeights");
    }

    [Theory]
    [InlineData(-0.1)]
    [InlineData(-5.0)]
    [InlineData(10.1)]
    [InlineData(15.0)]
    public void Evaluate_Rejects_When_Criterion_Score_Is_Out_Of_Range(decimal invalidScore)
    {
        var inputs = new List<RubricCriterionInput>
        {
            new("ball_control", "Ball Control", "التحكم", 30m, invalidScore),
            new("tactical_awareness", "Tactical", "التكتيك", 20m, 8.0m),
            new("speed_endurance", "Speed", "السرعة", 20m, 8.0m),
            new("composure", "Composure", "الانضباط", 15m, 8.0m),
            new("game_simulation", "Simulation", "المحاكاة", 15m, 8.0m),
        };

        var result = TrialRubricPolicy.Evaluate(TrialRubricPolicy.FootballSportId, inputs);

        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be("ScoreOutOfRange");
    }

    [Fact]
    public void Evaluate_Rejects_When_Criterion_Key_Does_Not_Match_Sport_Rubric()
    {
        var inputs = new List<RubricCriterionInput>
        {
            new("unknown_key", "Unknown", "غير معروف", 30m, 8.0m),
            new("tactical_awareness", "Tactical", "التكتيك", 20m, 8.0m),
            new("speed_endurance", "Speed", "السرعة", 20m, 8.0m),
            new("composure", "Composure", "الانضباط", 15m, 8.0m),
            new("game_simulation", "Simulation", "المحاكاة", 15m, 8.0m),
        };

        var result = TrialRubricPolicy.Evaluate(TrialRubricPolicy.FootballSportId, inputs);

        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be("MismatchedRubricCriteria");
    }

    [Fact]
    public void Evaluate_Generates_Immutable_Snapshot_Json_With_SchemaVersion_SportId_And_Criteria()
    {
        var inputs = new List<RubricCriterionInput>
        {
            new("ball_control", "Ball Control & Agility", "التحكم بالكرة والمراوغة", 30m, 8.5m),
            new(
                "tactical_awareness",
                "Tactical Awareness",
                "الوعي التكتيكي واتخاذ القرار",
                20m,
                9.0m
            ),
            new("speed_endurance", "Speed & Endurance", "السرعة واللياقة البدنية", 20m, 8.0m),
            new("composure", "Coachability & Composure", "الانضباط وقابلية التوجيه", 15m, 8.5m),
            new("game_simulation", "Game Simulation", "أداء مباريات المحاكاة", 15m, 9.0m),
        };

        var result = TrialRubricPolicy.Evaluate(TrialRubricPolicy.FootballSportId, inputs);

        result.IsSuccess.Should().BeTrue();
        result.SnapshotJson.Should().NotBeNullOrWhiteSpace();

        using var doc = JsonDocument.Parse(result.SnapshotJson!);
        var root = doc.RootElement;

        root.GetProperty("schemaVersion").GetInt32().Should().Be(1);
        root.GetProperty("sportId").GetGuid().Should().Be(TrialRubricPolicy.FootballSportId);
        root.GetProperty("overallScore").GetDecimal().Should().Be(result.OverallScore);

        var criteria = root.GetProperty("criteria");
        criteria.GetArrayLength().Should().Be(5);

        var first = criteria[0];
        first.GetProperty("key").GetString().Should().Be("ball_control");
        first.GetProperty("weight").GetDecimal().Should().Be(30m);
        first.GetProperty("score").GetDecimal().Should().Be(8.5m);
        first.GetProperty("weightedScore").GetDecimal().Should().Be(2.55m);
    }

    [Fact]
    public async Task SubmitTrialEvaluation_With_Rubric_Persists_OverallScore_And_BreakdownJson()
    {
        var tenantId = Guid.NewGuid();
        var trialId = Guid.NewGuid();
        var athleteId = Guid.NewGuid();
        var offeringId = Guid.NewGuid();
        var programId = Guid.NewGuid();
        var coachId = Guid.NewGuid();

        _currentUser.TenantId.Returns(tenantId);
        _currentUser.Id.Returns(coachId);

        var trial = new AcademyTrial
        {
            Id = trialId,
            TenantId = tenantId,
            AthleteId = athleteId,
            OfferingId = offeringId,
            Status = TrialStatus.Scheduled,
            ScheduledDate = DateOnly.FromDateTime(DateTime.UtcNow),
        };

        var offering = new ProgramOffering
        {
            Id = offeringId,
            TenantId = tenantId,
            BranchId = Guid.NewGuid(),
            ProgramId = programId,
            NameEn = "Elite Football Academy",
            NameAr = "أكاديمية كرة القدم النخبة",
        };

        var program = new AcademyProgram
        {
            Id = programId,
            TenantId = tenantId,
            SportId = TrialRubricPolicy.FootballSportId,
            NameEn = "Football Program",
            NameAr = "برنامج كرة القدم",
        };

        var athlete = new AcademyAthlete
        {
            Id = athleteId,
            TenantId = tenantId,
            FirstNameEn = "Yousef",
            LastNameEn = "Al-Mansour",
            FirstNameAr = "يوسف",
            LastNameAr = "المنصور",
            DateOfBirth = new DateOnly(2014, 5, 10),
        };

        _trialRepo.GetByIdAsync(trialId, Arg.Any<CancellationToken>()).Returns(trial);
        _offeringRepo.GetByIdAsync(offeringId, Arg.Any<CancellationToken>()).Returns(offering);
        _programRepo.GetByIdAsync(programId, Arg.Any<CancellationToken>()).Returns(program);
        _athleteRepo.GetByIdAsync(athleteId, Arg.Any<CancellationToken>()).Returns(athlete);

        var rubricScores = new List<RubricCriterionScoreDto>
        {
            new("ball_control", "Ball Control & Agility", "التحكم بالكرة والمراوغة", 30m, 8.8m),
            new(
                "tactical_awareness",
                "Tactical Awareness",
                "الوعي التكتيكي واتخاذ القرار",
                20m,
                8.5m
            ),
            new("speed_endurance", "Speed & Endurance", "السرعة واللياقة البدنية", 20m, 8.0m),
            new("composure", "Coachability & Composure", "الانضباط وقابلية التوجيه", 15m, 9.0m),
            new("game_simulation", "Game Simulation", "أداء مباريات المحاكاة", 15m, 8.5m),
        };

        var command = new SubmitTrialEvaluationCommand(
            TrialId: trialId,
            TechnicalRecommendation: "Promote to Squad A",
            RecommendedLevel: ProgramLevel.Advanced,
            TechnicalScore: null,
            TechnicalNotes: "Top-tier tactical awareness and composure under press",
            RubricScores: rubricScores
        );

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().NotBeNull();

        // 8.8*0.30 = 2.64
        // 8.5*0.20 = 1.70
        // 8.0*0.20 = 1.60
        // 9.0*0.15 = 1.35
        // 8.5*0.15 = 1.275
        // Sum = 2.64 + 1.70 + 1.60 + 1.35 + 1.275 = 8.565 -> AwayFromZero rounds to 8.57
        result.Value.OverallScore.Should().Be(8.57m);
        result.Value.RubricBreakdownJson.Should().NotBeNullOrEmpty();
        result.Value.TechnicalScore.Should().Be(9); // Rounded int for legacy compatibility
        result.Value.Status.Should().Be(TrialStatus.Evaluated.ToString());

        trial.OverallScore.Should().Be(8.57m);
        trial.RubricBreakdownJson.Should().NotBeNullOrEmpty();
        trial.EvaluatingCoachId.Should().Be(coachId);
    }

    [Fact]
    public async Task SubmitTrialEvaluation_Without_Rubric_Preserves_Legacy_Score_Leaving_OverallScore_Null()
    {
        var tenantId = Guid.NewGuid();
        var trialId = Guid.NewGuid();
        var athleteId = Guid.NewGuid();
        var offeringId = Guid.NewGuid();
        var coachId = Guid.NewGuid();

        _currentUser.TenantId.Returns(tenantId);
        _currentUser.Id.Returns(coachId);

        var trial = new AcademyTrial
        {
            Id = trialId,
            TenantId = tenantId,
            AthleteId = athleteId,
            OfferingId = offeringId,
            Status = TrialStatus.Scheduled,
            ScheduledDate = DateOnly.FromDateTime(DateTime.UtcNow),
        };

        var offering = new ProgramOffering
        {
            Id = offeringId,
            TenantId = tenantId,
            BranchId = Guid.NewGuid(),
            ProgramId = Guid.NewGuid(),
            NameEn = "Football Academy",
            NameAr = "أكاديمية كرة القدم",
        };

        _trialRepo.GetByIdAsync(trialId, Arg.Any<CancellationToken>()).Returns(trial);
        _offeringRepo.GetByIdAsync(offeringId, Arg.Any<CancellationToken>()).Returns(offering);

        var command = new SubmitTrialEvaluationCommand(
            TrialId: trialId,
            TechnicalRecommendation: "Standard Squad",
            RecommendedLevel: ProgramLevel.Intermediate,
            TechnicalScore: 8,
            TechnicalNotes: "Legacy evaluation without rubric metrics",
            RubricScores: null
        );

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.TechnicalScore.Should().Be(8);
        result.Value.OverallScore.Should().BeNull();
        result.Value.RubricBreakdownJson.Should().BeNull();

        trial.TechnicalScore.Should().Be(8);
        trial.OverallScore.Should().BeNull();
        trial.RubricBreakdownJson.Should().BeNull();
    }
}
