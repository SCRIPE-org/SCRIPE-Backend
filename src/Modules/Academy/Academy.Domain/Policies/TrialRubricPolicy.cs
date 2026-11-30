using System.Text.Json;
using System.Text.Json.Serialization;

namespace Academy.Domain.Policies;

public sealed record RubricCriterionDefinition(
    string Key,
    string LabelEn,
    string LabelAr,
    decimal WeightPercent
);

public sealed record RubricCriterionInput(
    string Key,
    string? LabelEn,
    string? LabelAr,
    decimal WeightPercent,
    decimal Score
);

public sealed record RubricSnapshotCriterion(
    [property: JsonPropertyName("key")] string Key,
    [property: JsonPropertyName("label")] string Label,
    [property: JsonPropertyName("labelEn")] string LabelEn,
    [property: JsonPropertyName("labelAr")] string LabelAr,
    [property: JsonPropertyName("weight")] decimal Weight,
    [property: JsonPropertyName("score")] decimal Score,
    [property: JsonPropertyName("weightedScore")] decimal WeightedScore
);

public sealed record RubricEvaluationSnapshot(
    [property: JsonPropertyName("schemaVersion")] int SchemaVersion,
    [property: JsonPropertyName("sportId")] Guid SportId,
    [property: JsonPropertyName("overallScore")] decimal OverallScore,
    [property: JsonPropertyName("criteria")] IReadOnlyList<RubricSnapshotCriterion> Criteria
);

public sealed record RubricEvaluationResult(
    bool IsSuccess,
    string? ErrorCode,
    string? ErrorMessage,
    decimal OverallScore,
    string? SnapshotJson,
    RubricEvaluationSnapshot? Snapshot
)
{
    public static RubricEvaluationResult Success(
        decimal overallScore,
        string snapshotJson,
        RubricEvaluationSnapshot snapshot
    ) => new(true, null, null, overallScore, snapshotJson, snapshot);

    public static RubricEvaluationResult Failure(string errorCode, string errorMessage) =>
        new(false, errorCode, errorMessage, 0m, null, null);
}

/// <summary>
/// Domain policy and calculation engine for Academy Trial Rubric Evaluations.
/// Enforces:
/// - Precise decimal mathematics with MidpointRounding.AwayFromZero
/// - Criterion scores bounded in [0.0, 10.0]
/// - Weights total strictly 100%
/// - Criterion and weight alignment against sport's active rubric configuration
/// - Immutably snapshotted rubric at evaluation time
/// </summary>
public static class TrialRubricPolicy
{
    public const int CurrentSchemaVersion = 1;

    // Canonical Sport IDs from SportsCore taxonomy
    public static readonly Guid FootballSportId = Guid.Parse(
        "11111111-1111-1111-1111-111111111111"
    );
    public static readonly Guid BasketballSportId = Guid.Parse(
        "22222222-2222-2222-2222-222222222222"
    );
    public static readonly Guid SwimmingSportId = Guid.Parse(
        "33333333-3333-3333-3333-333333333333"
    );
    public static readonly Guid TennisSportId = Guid.Parse("44444444-4444-4444-4444-444444444444");

    private static readonly IReadOnlyList<RubricCriterionDefinition> FootballRubric =
        new List<RubricCriterionDefinition>
        {
            new("ball_control", "Ball Control & Agility", "التحكم بالكرة والمراوغة", 30m),
            new("tactical_awareness", "Tactical Awareness", "الوعي التكتيكي واتخاذ القرار", 20m),
            new("speed_endurance", "Speed & Endurance", "السرعة واللياقة البدنية", 20m),
            new("composure", "Coachability & Composure", "الانضباط وقابلية التوجيه", 15m),
            new("game_simulation", "Game Simulation", "أداء مباريات المحاكاة", 15m),
        };

    private static readonly IReadOnlyList<RubricCriterionDefinition> BasketballRubric =
        new List<RubricCriterionDefinition>
        {
            new("shooting_ball_handling", "Shooting & Ball Handling", "التصويب والمراوغة", 30m),
            new("court_vision", "Court Vision & Tactical IQ", "الرؤية والوعي التكتيكي", 20m),
            new("speed_agility", "Speed & Agility", "السرعة والرشاقة", 20m),
            new("composure", "Coachability & Defense", "الانضباط والدفاع", 15m),
            new("game_simulation", "Scrimmage Performance", "أداء المباريات التجريبية", 15m),
        };

    private static readonly IReadOnlyList<RubricCriterionDefinition> SwimmingRubric =
        new List<RubricCriterionDefinition>
        {
            new("stroke_technique", "Stroke Technique", "تكنيك السباحة", 30m),
            new("endurance", "Endurance & Stamina", "قوة التحمل واللياقة", 25m),
            new("speed_pacing", "Speed & Pacing", "السرعة وإيقاع السباق", 20m),
            new("starts_turns", "Starts & Turns", "الانطلاق والدوران", 15m),
            new("composure", "Coachability & Focus", "الانضباط والتركيز", 10m),
        };

    private static readonly IReadOnlyList<RubricCriterionDefinition> TennisRubric =
        new List<RubricCriterionDefinition>
        {
            new("stroke_technique", "Stroke & Serve Technique", "تكنيك الضربات والإرسال", 30m),
            new("footwork", "Footwork & Court Coverage", "حركة القدمين وتغطية الملعب", 25m),
            new(
                "tactical_awareness",
                "Tactical Shot Selection",
                "الوعي التكتيكي واختيار الضربات",
                20m
            ),
            new("composure", "Mental Composure", "الثبات الانفعالي", 15m),
            new("game_simulation", "Match Play", "أداء المباريات", 10m),
        };

    private static readonly IReadOnlyList<RubricCriterionDefinition> GenericRubric =
        new List<RubricCriterionDefinition>
        {
            new("technical_execution", "Technical Execution", "الأداء الفني", 30m),
            new("tactical_awareness", "Tactical Understanding", "الفهم التكتيكي", 20m),
            new("physical_fitness", "Physical Fitness", "اللياقة البدنية", 20m),
            new("composure", "Coachability & Attitude", "الانضباط والسلوك", 15m),
            new("game_simulation", "Match & Drill Performance", "أداء التمارين والمباريات", 15m),
        };

    public static IReadOnlyList<RubricCriterionDefinition> GetActiveRubricForSport(
        Guid? sportId,
        string? sportCode = null
    )
    {
        if (
            sportId == FootballSportId
            || string.Equals(sportCode, "FOOTBALL", StringComparison.OrdinalIgnoreCase)
        )
        {
            return FootballRubric;
        }

        if (
            sportId == BasketballSportId
            || string.Equals(sportCode, "BASKETBALL", StringComparison.OrdinalIgnoreCase)
        )
        {
            return BasketballRubric;
        }

        if (
            sportId == SwimmingSportId
            || string.Equals(sportCode, "SWIMMING", StringComparison.OrdinalIgnoreCase)
        )
        {
            return SwimmingRubric;
        }

        if (
            sportId == TennisSportId
            || string.Equals(sportCode, "TENNIS", StringComparison.OrdinalIgnoreCase)
        )
        {
            return TennisRubric;
        }

        return GenericRubric;
    }

    /// <summary>
    /// Computes the overall evaluation score using decimal arithmetic and MidpointRounding.AwayFromZero.
    /// </summary>
    public static decimal CalculateOverallScore(IEnumerable<RubricCriterionInput> inputs)
    {
        decimal sum = 0m;
        foreach (var item in inputs)
        {
            decimal weighted = item.Score * (item.WeightPercent / 100m);
            sum += weighted;
        }

        return Math.Round(sum, 2, MidpointRounding.AwayFromZero);
    }

    /// <summary>
    /// Evaluates rubric scores, strictly enforcing validation and generating an immutable evaluation snapshot.
    /// </summary>
    public static RubricEvaluationResult Evaluate(
        Guid sportId,
        IReadOnlyList<RubricCriterionInput> inputs,
        string? sportCode = null
    )
    {
        if (inputs == null || inputs.Count == 0)
        {
            return RubricEvaluationResult.Failure(
                "InvalidRubricCriteria",
                "At least one evaluation criterion is required."
            );
        }

        var activeRubric = GetActiveRubricForSport(sportId, sportCode);

        // Validate criterion score ranges
        foreach (var item in inputs)
        {
            if (item.Score < 0.0m || item.Score > 10.0m)
            {
                return RubricEvaluationResult.Failure(
                    "ScoreOutOfRange",
                    $"Criterion '{item.Key}' score {item.Score} is outside valid range [0.0, 10.0]."
                );
            }
        }

        // Validate weight total
        decimal totalWeight = inputs.Sum(c => c.WeightPercent);
        if (Math.Abs(totalWeight - 100m) > 0.001m)
        {
            return RubricEvaluationResult.Failure(
                "InvalidRubricWeights",
                $"Rubric weights must total exactly 100%. Current sum: {totalWeight}%."
            );
        }

        // Validate against sport's active rubric config
        if (inputs.Count != activeRubric.Count)
        {
            return RubricEvaluationResult.Failure(
                "MismatchedRubricCriteria",
                $"Evaluation requires exactly {activeRubric.Count} criteria for this sport. Received: {inputs.Count}."
            );
        }

        var activeDict = activeRubric.ToDictionary(k => k.Key, StringComparer.OrdinalIgnoreCase);
        foreach (var item in inputs)
        {
            if (!activeDict.TryGetValue(item.Key, out var def))
            {
                return RubricEvaluationResult.Failure(
                    "MismatchedRubricCriteria",
                    $"Criterion key '{item.Key}' is not part of the active rubric for this sport."
                );
            }

            if (Math.Abs(item.WeightPercent - def.WeightPercent) > 0.001m)
            {
                return RubricEvaluationResult.Failure(
                    "MismatchedRubricCriteria",
                    $"Weight for criterion '{item.Key}' must be {def.WeightPercent}%. Received: {item.WeightPercent}%."
                );
            }
        }

        // Compute decimal scores
        var criteriaSnapshots = new List<RubricSnapshotCriterion>(inputs.Count);
        decimal sum = 0m;

        foreach (var item in inputs)
        {
            var def = activeDict[item.Key];
            decimal weighted = Math.Round(
                item.Score * (def.WeightPercent / 100m),
                4,
                MidpointRounding.AwayFromZero
            );
            sum += item.Score * (def.WeightPercent / 100m);

            criteriaSnapshots.Add(
                new RubricSnapshotCriterion(
                    Key: def.Key,
                    Label: item.LabelEn ?? def.LabelEn,
                    LabelEn: item.LabelEn ?? def.LabelEn,
                    LabelAr: item.LabelAr ?? def.LabelAr,
                    Weight: def.WeightPercent,
                    Score: item.Score,
                    WeightedScore: Math.Round(weighted, 2, MidpointRounding.AwayFromZero)
                )
            );
        }

        decimal overallScore = Math.Round(sum, 2, MidpointRounding.AwayFromZero);

        var snapshot = new RubricEvaluationSnapshot(
            SchemaVersion: CurrentSchemaVersion,
            SportId: sportId,
            OverallScore: overallScore,
            Criteria: criteriaSnapshots
        );

        var jsonOptions = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        };

        string json = JsonSerializer.Serialize(snapshot, jsonOptions);

        return RubricEvaluationResult.Success(
            overallScore: overallScore,
            snapshotJson: json,
            snapshot: snapshot
        );
    }
}
