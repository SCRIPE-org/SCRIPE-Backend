using Core.Infrastructure.Documents;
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
    public static byte[] RenderPieChart(
        IReadOnlyList<(string Label, double Value)> data,
        int width = 500,
        int height = 350
    )
    {
        if (width <= 0 || height <= 0 || data.Count == 0)
            return [];

        var total = data.Sum(d => d.Value);
        if (total <= 0)
            return [];

        using var surface = SKSurface.Create(new SKImageInfo(width, height));
        if (surface is null)
            return [];

        var canvas = surface.Canvas;
        canvas.Clear(SKColors.Transparent);

        var centerX = width * 0.35f;
        var centerY = height / 2f;
        var radius = Math.Min(centerX, centerY) - 20;
        var rect = new SKRect(
            centerX - radius,
            centerY - radius,
            centerX + radius,
            centerY + radius
        );

        using var slicePaint = new SKPaint { Style = SKPaintStyle.Fill, IsAntialias = true };

        float startAngle = -90;
        for (int i = 0; i < data.Count; i++)
        {
            var sweepAngle = (float)(data[i].Value / total * 360);
            slicePaint.Color = Palette[i % Palette.Length];
            canvas.DrawArc(rect, startAngle, sweepAngle, true, slicePaint);
            startAngle += sweepAngle;
        }

        // Legend on the right side
        var legendX = width * 0.65f;
        var legendY = 30f;
        using var textPaint = new SKPaint { Color = new SKColor(60, 60, 60), IsAntialias = true };
        using var dotPaint = new SKPaint { Style = SKPaintStyle.Fill, IsAntialias = true };

        for (int i = 0; i < data.Count && i < 10; i++)
        {
            var pct = total > 0 ? data[i].Value / total * 100 : 0;
            dotPaint.Color = Palette[i % Palette.Length];
            canvas.DrawCircle(legendX, legendY + 4, 5, dotPaint);

            var legendText = $"{data[i].Label} ({pct:F1}%)";
            using var legendFont = new SKFont(
                DocumentFontRegistry.GetSkiaTypefaceForText(legendText),
                12f
            );
            canvas.DrawText(
                legendText,
                legendX + 14,
                legendY + 8,
                SKTextAlign.Left,
                legendFont,
                textPaint
            );
            legendY += 22;
        }

        using var image = surface.Snapshot();
        using var encoded = image.Encode(SKEncodedImageFormat.Png, 90);
        return encoded.ToArray();
    }

    /// <summary>
    /// Render a vertical bar chart with category labels.
    /// </summary>
    public static byte[] RenderBarChart(
        IReadOnlyList<(string Label, double Value)> data,
        int width = 600,
        int height = 300,
        string title = ""
    )
    {
        if (width <= 0 || height <= 0 || data.Count == 0)
            return [];

        using var surface = SKSurface.Create(new SKImageInfo(width, height));
        if (surface is null)
            return [];

        var canvas = surface.Canvas;
        canvas.Clear(SKColors.Transparent);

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
                IsAntialias = true,
            };
            using var titleFont = new SKFont(
                DocumentFontRegistry.GetSkiaTypefaceForText(title, bold: true),
                14f
            );
            canvas.DrawText(title, margin, 20, SKTextAlign.Left, titleFont, titlePaint);
        }

        // Draw bars
        using var barPaint = new SKPaint { Style = SKPaintStyle.Fill, IsAntialias = true };
        using var labelPaint = new SKPaint { Color = new SKColor(80, 80, 80), IsAntialias = true };
        using var valuePaint = new SKPaint { Color = new SKColor(40, 40, 40), IsAntialias = true };
        using var axisPaint = new SKPaint
        {
            Color = new SKColor(200, 200, 200),
            StrokeWidth = 1,
            IsAntialias = true,
        };
        using var valueFont = new SKFont(DocumentFontRegistry.GetSkiaTypeface(), 10f);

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
            canvas.DrawText(
                $"{data[i].Value:N0}",
                x + barWidth / 4,
                y - 4,
                SKTextAlign.Left,
                valueFont,
                valuePaint
            );

            // Label below axis
            var label = data[i].Label.Length > 8 ? data[i].Label[..8] + "…" : data[i].Label;
            using var labelFont = new SKFont(
                DocumentFontRegistry.GetSkiaTypefaceForText(label),
                10f
            );
            canvas.DrawText(
                label,
                x,
                height - margin + 14,
                SKTextAlign.Left,
                labelFont,
                labelPaint
            );
        }

        using var image = surface.Snapshot();
        using var encoded = image.Encode(SKEncodedImageFormat.Png, 90);
        return encoded.ToArray();
    }

    /// <summary>
    /// Render a line chart with a date axis (daily activity).
    /// </summary>
    public static byte[] RenderLineChart(
        IReadOnlyList<(DateTime Date, double Success, double Failure)> data,
        int width = 600,
        int height = 300
    )
    {
        if (width <= 0 || height <= 0 || data.Count < 2)
            return [];

        using var surface = SKSurface.Create(new SKImageInfo(width, height));
        if (surface is null)
            return [];

        var canvas = surface.Canvas;
        canvas.Clear(SKColors.Transparent);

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
        using var legendPaint = new SKPaint { IsAntialias = true };
        using var legendFont = new SKFont(DocumentFontRegistry.GetSkiaTypeface(), 11f);
        using var dotPaint = new SKPaint { Style = SKPaintStyle.Fill, IsAntialias = true };

        dotPaint.Color = new SKColor(16, 185, 129);
        canvas.DrawCircle(margin + 10, 16, 4, dotPaint);
        legendPaint.Color = new SKColor(16, 185, 129);
        canvas.DrawText("Success", margin + 20, 20, SKTextAlign.Left, legendFont, legendPaint);

        dotPaint.Color = new SKColor(239, 68, 68);
        canvas.DrawCircle(margin + 90, 16, 4, dotPaint);
        legendPaint.Color = new SKColor(239, 68, 68);
        canvas.DrawText("Failure", margin + 100, 20, SKTextAlign.Left, legendFont, legendPaint);

        // Date labels
        using var labelPaint = new SKPaint
        {
            Color = new SKColor(120, 120, 120),
            IsAntialias = true,
        };
        using var dateFont = new SKFont(DocumentFontRegistry.GetSkiaTypeface(), 9f);
        var step = Math.Max(1, data.Count / 6);
        for (int i = 0; i < data.Count; i += step)
        {
            var x = margin + (float)i / (data.Count - 1) * chartWidth;
            canvas.DrawText(
                data[i].Date.ToString("MM/dd"),
                x - 12,
                height - margin + 14,
                SKTextAlign.Left,
                dateFont,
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

        using var path = new SKPath();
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
