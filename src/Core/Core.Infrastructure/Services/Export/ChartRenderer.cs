using SkiaSharp;

namespace Core.Infrastructure.Services.Export;

/// <summary>
/// Renders charts as PNG byte arrays using SkiaSharp for embedding in PDF reports.
/// </summary>
public static class ChartRenderer
{
    private static readonly SKColor[] Palette =
    [
        new(59, 130, 246), // Blue
        new(16, 185, 129), // Emerald
        new(245, 158, 11), // Amber
        new(239, 68, 68), // Red
        new(139, 92, 246), // Violet
        new(236, 72, 153), // Pink
        new(14, 165, 233), // Sky
        new(34, 197, 94), // Green
        new(249, 115, 22), // Orange
        new(168, 85, 247), // Purple
    ];

    /// <summary>
    /// Render a pie chart with labels and percentages.
    /// </summary>
    [Obsolete]
    public static byte[] RenderPieChart(
        IReadOnlyList<(string Label, double Value)> data,
        int width = 500,
        int height = 350
    )
    {
        using var surface = SKSurface.Create(new SKImageInfo(width, height));
        var canvas = surface.Canvas;
        canvas.Clear(SKColors.Transparent);

        if (data.Count == 0)
            return [];

        var total = data.Sum(d => d.Value);
        if (total <= 0)
            return [];

        var centerX = width * 0.35f;
        var centerY = height / 2f;
        var radius = Math.Min(centerX, centerY) - 20;
        var rect = new SKRect(
            centerX - radius,
            centerY - radius,
            centerX + radius,
            centerY + radius
        );

        float startAngle = -90;
        for (int i = 0; i < data.Count; i++)
        {
            var sweepAngle = (float)(data[i].Value / total * 360);
            using var paint = new SKPaint
            {
                Style = SKPaintStyle.Fill,
                Color = Palette[i % Palette.Length],
                IsAntialias = true,
            };
            canvas.DrawArc(rect, startAngle, sweepAngle, true, paint);
            startAngle += sweepAngle;
        }

        // Legend on the right side
        var legendX = width * 0.65f;
        var legendY = 30f;
        using var textPaint = new SKPaint
        {
            Color = new SKColor(60, 60, 60),
            TextSize = 12,
            IsAntialias = true,
            Typeface = SKTypeface.FromFamilyName("Arial"),
        };

        for (int i = 0; i < data.Count && i < 10; i++)
        {
            var pct = total > 0 ? data[i].Value / total * 100 : 0;
            using var dotPaint = new SKPaint
            {
                Style = SKPaintStyle.Fill,
                Color = Palette[i % Palette.Length],
                IsAntialias = true,
            };
            canvas.DrawCircle(legendX, legendY + 4, 5, dotPaint);
            canvas.DrawText($"{data[i].Label} ({pct:F1}%)", legendX + 14, legendY + 8, textPaint);
            legendY += 22;
        }

        using var image = surface.Snapshot();
        using var encoded = image.Encode(SKEncodedImageFormat.Png, 90);
        return encoded.ToArray();
    }

    /// <summary>
    /// Render a vertical bar chart with category labels.
    /// </summary>
    [Obsolete]
    public static byte[] RenderBarChart(
        IReadOnlyList<(string Label, double Value)> data,
        int width = 600,
        int height = 300,
        string title = ""
    )
    {
        using var surface = SKSurface.Create(new SKImageInfo(width, height));
        var canvas = surface.Canvas;
        canvas.Clear(SKColors.Transparent);

        if (data.Count == 0)
            return [];

        var maxValue = data.Max(d => d.Value);
        if (maxValue <= 0)
            maxValue = 1;

        var margin = 60f;
        var chartWidth = width - margin * 2;
        var chartHeight = height - margin * 2;
        var barWidth = chartWidth / data.Count * 0.7f;
        var gap = chartWidth / data.Count * 0.3f;

        // Title
        if (!string.IsNullOrWhiteSpace(title))
        {
            using var titlePaint = new SKPaint
            {
                Color = new SKColor(40, 40, 40),
                TextSize = 14,
                IsAntialias = true,
                Typeface = SKTypeface.FromFamilyName(
                    "Arial",
                    SKFontStyleWeight.Bold,
                    SKFontStyleWidth.Normal,
                    SKFontStyleSlant.Upright
                ),
            };
            canvas.DrawText(title, margin, 20, titlePaint);
        }

        // Draw bars
        using var barPaint = new SKPaint { Style = SKPaintStyle.Fill, IsAntialias = true };
        using var labelPaint = new SKPaint
        {
            Color = new SKColor(80, 80, 80),
            TextSize = 10,
            IsAntialias = true,
            Typeface = SKTypeface.FromFamilyName("Arial"),
        };
        using var valuePaint = new SKPaint
        {
            Color = new SKColor(40, 40, 40),
            TextSize = 10,
            IsAntialias = true,
            Typeface = SKTypeface.FromFamilyName("Arial"),
        };
        using var axisPaint = new SKPaint
        {
            Color = new SKColor(200, 200, 200),
            StrokeWidth = 1,
            IsAntialias = true,
        };

        // X axis
        canvas.DrawLine(margin, height - margin, width - margin, height - margin, axisPaint);
        // Y axis
        canvas.DrawLine(margin, margin, margin, height - margin, axisPaint);

        for (int i = 0; i < data.Count; i++)
        {
            var x = margin + i * (barWidth + gap) + gap / 2;
            var barHeight = (float)(data[i].Value / maxValue * chartHeight);
            var y = height - margin - barHeight;

            barPaint.Color = Palette[i % Palette.Length];
            canvas.DrawRect(x, y, barWidth, barHeight, barPaint);

            // Value above bar
            canvas.DrawText($"{data[i].Value:N0}", x + barWidth / 4, y - 4, valuePaint);

            // Label below axis
            var label = data[i].Label.Length > 8 ? data[i].Label[..8] + "…" : data[i].Label;
            canvas.DrawText(label, x, height - margin + 14, labelPaint);
        }

        using var image = surface.Snapshot();
        using var encoded = image.Encode(SKEncodedImageFormat.Png, 90);
        return encoded.ToArray();
    }

    /// <summary>
    /// Render a line chart with a date axis (daily activity).
    /// </summary>
    [Obsolete]
    public static byte[] RenderLineChart(
        IReadOnlyList<(DateTime Date, double Success, double Failure)> data,
        int width = 600,
        int height = 300
    )
    {
        using var surface = SKSurface.Create(new SKImageInfo(width, height));
        var canvas = surface.Canvas;
        canvas.Clear(SKColors.Transparent);

        if (data.Count < 2)
            return [];

        var maxValue = data.Max(d => Math.Max(d.Success, d.Failure));
        if (maxValue <= 0)
            maxValue = 1;

        var margin = 60f;
        var chartWidth = width - margin * 2;
        var chartHeight = height - margin * 2;

        // Axis
        using var axisPaint = new SKPaint
        {
            Color = new SKColor(200, 200, 200),
            StrokeWidth = 1,
            IsAntialias = true,
        };
        canvas.DrawLine(margin, height - margin, width - margin, height - margin, axisPaint);
        canvas.DrawLine(margin, margin, margin, height - margin, axisPaint);

        // Lines
        DrawLine(
            canvas,
            data.Select(d => d.Success).ToList(),
            new SKColor(16, 185, 129),
            margin,
            chartWidth,
            chartHeight,
            height,
            maxValue
        );
        DrawLine(
            canvas,
            data.Select(d => d.Failure).ToList(),
            new SKColor(239, 68, 68),
            margin,
            chartWidth,
            chartHeight,
            height,
            maxValue
        );

        // Legend
        using var legendPaint = new SKPaint
        {
            TextSize = 11,
            IsAntialias = true,
            Typeface = SKTypeface.FromFamilyName("Arial"),
        };
        using var dotPaint = new SKPaint { Style = SKPaintStyle.Fill, IsAntialias = true };

        dotPaint.Color = new SKColor(16, 185, 129);
        canvas.DrawCircle(margin + 10, 16, 4, dotPaint);
        legendPaint.Color = new SKColor(16, 185, 129);
        canvas.DrawText("Success", margin + 20, 20, legendPaint);

        dotPaint.Color = new SKColor(239, 68, 68);
        canvas.DrawCircle(margin + 90, 16, 4, dotPaint);
        legendPaint.Color = new SKColor(239, 68, 68);
        canvas.DrawText("Failure", margin + 100, 20, legendPaint);

        // Date labels
        using var labelPaint = new SKPaint
        {
            Color = new SKColor(120, 120, 120),
            TextSize = 9,
            IsAntialias = true,
        };
        var step = Math.Max(1, data.Count / 6);
        for (int i = 0; i < data.Count; i += step)
        {
            var x = margin + (float)i / (data.Count - 1) * chartWidth;
            canvas.DrawText(
                data[i].Date.ToString("MM/dd"),
                x - 12,
                height - margin + 14,
                labelPaint
            );
        }

        using var image = surface.Snapshot();
        using var encoded = image.Encode(SKEncodedImageFormat.Png, 90);
        return encoded.ToArray();
    }

    private static void DrawLine(
        SKCanvas canvas,
        IReadOnlyList<double> values,
        SKColor color,
        float margin,
        float chartWidth,
        float chartHeight,
        int height,
        double maxValue
    )
    {
        using var paint = new SKPaint
        {
            Color = color,
            StrokeWidth = 2,
            Style = SKPaintStyle.Stroke,
            IsAntialias = true,
        };

        var path = new SKPath();
        for (int i = 0; i < values.Count; i++)
        {
            var x = margin + (float)i / (values.Count - 1) * chartWidth;
            var y = height - margin - (float)(values[i] / maxValue * chartHeight);
            if (i == 0)
                path.MoveTo(x, y);
            else
                path.LineTo(x, y);
        }
        canvas.DrawPath(path, paint);
    }
}
