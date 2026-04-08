namespace Core.Domain.Enums;

/// <summary>
/// Chart types for report visualization.
/// </summary>
public enum ChartType
{
    Table = 0,
    Bar = 1,
    Line = 2,
    Pie = 3,
    Donut = 4,
    Area = 5,
    Scatter = 6,
    Heatmap = 7,
    Funnel = 8,
    Gauge = 9,
    Treemap = 10,
    Radar = 11
}

/// <summary>
/// Aggregate functions for report field calculations.
/// </summary>
public enum AggregateFunction
{
    None = 0,
    Count = 1,
    Sum = 2,
    Average = 3,
    Min = 4,
    Max = 5,
    CountDistinct = 6
}

/// <summary>
/// Output format for report exports.
/// </summary>
public enum ReportOutputFormat
{
    Json = 0,
    Csv = 1,
    Xlsx = 2,
    Pdf = 3
}
