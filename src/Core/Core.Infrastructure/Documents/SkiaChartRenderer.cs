using System.Globalization;
using Core.Application.Documents;
using SkiaSharp;

namespace Core.Infrastructure.Documents;

/// <summary>
/// Consolidated, Linux-safe SkiaSharp 3.x chart renderer producing PNG images for PDF and report embeds.
/// Uses the Nexus CVD-safe 5-color series palette, bundled <c>Inter</c>/<c>Cairo</c> fonts, and strict
/// deterministic disposal of all native Skia resources.
/// </summary>
public static class SkiaChartRenderer
{
    private static readonly SKColor[] CvdPalette =
    [
        ParseSkColor(NexusDocumentPalette.CvdChartPalette[0], new SKColor(0x2A, 0x78, 0xD6)),
        ParseSkColor(NexusDocumentPalette.CvdChartPalette[1], new SKColor(0x1B, 0xAF, 0x7A)),
        ParseSkColor(NexusDocumentPalette.CvdChartPalette[2], new SKColor(0xEB, 0x68, 0x34)),
        ParseSkColor(NexusDocumentPalette.CvdChartPalette[3], new SKColor(0x4A, 0x3A, 0xA7)),
        ParseSkColor(NexusDocumentPalette.CvdChartPalette[4], new SKColor(0xE3, 0x49, 0x48)),
    ];

    private static readonly SKColor TextPrimary = new(0x0D, 0x0D, 0x0E);
    private static readonly SKColor TextMuted = new(0x4B, 0x50, 0x4C);
    private static readonly SKColor Hairline = new(0xCF, 0xD4, 0xCD);
    private static readonly SKColor SurfaceSubtle = new(0xEE, 0xF0, 0xEB);

    /// <summary>
    /// Renders a <see cref="ReportChartModel"/> as a PNG byte array. Returns an empty array if dimensions or data are empty.
    /// </summary>
    public static byte[] RenderChart(
        ReportChartModel model,
        bool isRtl = false,
        int width = 640,
        int height = 300,
        string? primaryAccentHex = null
    )
    {
        ArgumentNullException.ThrowIfNull(model);
        if (width <= 0 || height <= 0 || model.Points.Count == 0)
        {
            return [];
        }

        return model.Kind switch
        {
            ReportChartKind.HorizontalBar => RenderHorizontalBarChart(
                model,
                isRtl,
                width,
                height,
                primaryAccentHex
            ),
            ReportChartKind.Bar => RenderVerticalBarChart(
                model,
                isRtl,
                width,
                height,
                primaryAccentHex
            ),
            ReportChartKind.Line => RenderLineChart(model, isRtl, width, height, primaryAccentHex),
            ReportChartKind.Donut => RenderDonutChart(model, isRtl, width, height),
            _ => [],
        };
    }

    private static byte[] RenderHorizontalBarChart(
        ReportChartModel model,
        bool isRtl,
        int width,
        int height,
        string? primaryAccentHex
    )
    {
        var points = model.Points.Take(10).ToList();
        var maxValue = Math.Max(1.0, points.Max(p => Math.Max(0.0, p.Value)));

        using var surface = SKSurface.Create(new SKImageInfo(width, height));
        if (surface is null)
        {
            return [];
        }

        var canvas = surface.Canvas;
        canvas.Clear(SKColors.White);

        var topOffset = DrawHeader(canvas, model, isRtl, width);
        const float outerPad = 20f;
        var labelColumnWidth = Math.Min(180f, width * 0.34f);
        var valueColumnWidth = 64f;
        var barTrackWidth = Math.Max(
            80f,
            width - (outerPad * 2) - labelColumnWidth - valueColumnWidth - 16f
        );
        var availableHeight = Math.Max(80f, height - topOffset - 16f);
        var rowHeight = availableHeight / points.Count;
        var barHeight = Math.Min(20f, rowHeight * 0.56f);

        using var trackPaint = new SKPaint
        {
            Color = SurfaceSubtle,
            Style = SKPaintStyle.Fill,
            IsAntialias = true,
        };
        using var barPaint = new SKPaint { Style = SKPaintStyle.Fill, IsAntialias = true };
        using var labelPaint = new SKPaint { Color = TextPrimary, IsAntialias = true };
        using var valuePaint = new SKPaint { Color = TextMuted, IsAntialias = true };

        for (var i = 0; i < points.Count; i++)
        {
            var pt = points[i];
            var clampedVal = Math.Max(0.0, pt.Value);
            var yCenter = topOffset + (i * rowHeight) + (rowHeight / 2f);
            var barTop = yCenter - (barHeight / 2f);
            var fillWidth = (float)(clampedVal / maxValue * barTrackWidth);

            var labelText = Truncate(pt.Label, 24);
            var valueText = FormatValue(pt.Value, model.ValueFormat);

            using var labelFont = new SKFont(
                DocumentFontRegistry.GetSkiaTypefaceForText(labelText),
                11f
            );
            using var valueFont = new SKFont(
                DocumentFontRegistry.GetSkiaTypefaceForText(valueText, bold: true),
                11f
            );

            barPaint.Color = ResolveSeriesColor(i, pt.ColorHex, primaryAccentHex);

            if (isRtl)
            {
                var trackLeft = outerPad + valueColumnWidth + 8f;
                var labelX = width - outerPad;
                canvas.DrawText(
                    labelText,
                    labelX,
                    yCenter + 4f,
                    SKTextAlign.Right,
                    labelFont,
                    labelPaint
                );
                canvas.DrawRoundRect(
                    new SKRoundRect(
                        new SKRect(
                            trackLeft,
                            barTop,
                            trackLeft + barTrackWidth,
                            barTop + barHeight
                        ),
                        3f
                    ),
                    trackPaint
                );
                if (fillWidth > 0.5f)
                {
                    canvas.DrawRoundRect(
                        new SKRoundRect(
                            new SKRect(
                                trackLeft + barTrackWidth - fillWidth,
                                barTop,
                                trackLeft + barTrackWidth,
                                barTop + barHeight
                            ),
                            3f
                        ),
                        barPaint
                    );
                }
                canvas.DrawText(
                    valueText,
                    outerPad,
                    yCenter + 4f,
                    SKTextAlign.Left,
                    valueFont,
                    valuePaint
                );
            }
            else
            {
                var trackLeft = outerPad + labelColumnWidth + 8f;
                canvas.DrawText(
                    labelText,
                    outerPad,
                    yCenter + 4f,
                    SKTextAlign.Left,
                    labelFont,
                    labelPaint
                );
                canvas.DrawRoundRect(
                    new SKRoundRect(
                        new SKRect(
                            trackLeft,
                            barTop,
                            trackLeft + barTrackWidth,
                            barTop + barHeight
                        ),
                        3f
                    ),
                    trackPaint
                );
                if (fillWidth > 0.5f)
                {
                    canvas.DrawRoundRect(
                        new SKRoundRect(
                            new SKRect(
                                trackLeft,
                                barTop,
                                trackLeft + fillWidth,
                                barTop + barHeight
                            ),
                            3f
                        ),
                        barPaint
                    );
                }
                canvas.DrawText(
                    valueText,
                    trackLeft + barTrackWidth + 8f,
                    yCenter + 4f,
                    SKTextAlign.Left,
                    valueFont,
                    valuePaint
                );
            }
        }

        return EncodePng(surface);
    }

    private static byte[] RenderVerticalBarChart(
        ReportChartModel model,
        bool isRtl,
        int width,
        int height,
        string? primaryAccentHex
    )
    {
        var points = model.Points.Take(12).ToList();
        var maxValue = Math.Max(1.0, points.Max(p => Math.Max(0.0, p.Value)));

        using var surface = SKSurface.Create(new SKImageInfo(width, height));
        if (surface is null)
        {
            return [];
        }

        var canvas = surface.Canvas;
        canvas.Clear(SKColors.White);

        var topOffset = DrawHeader(canvas, model, isRtl, width) + 12f;
        const float leftMargin = 48f;
        const float rightMargin = 24f;
        const float bottomMargin = 38f;
        var chartWidth = Math.Max(80f, width - leftMargin - rightMargin);
        var chartHeight = Math.Max(60f, height - topOffset - bottomMargin);
        var slotWidth = chartWidth / points.Count;
        var barWidth = slotWidth * 0.62f;

        using var axisPaint = new SKPaint
        {
            Color = Hairline,
            StrokeWidth = 1f,
            IsAntialias = true,
        };
        using var gridPaint = new SKPaint
        {
            Color = SurfaceSubtle,
            StrokeWidth = 1f,
            IsAntialias = true,
        };
        using var barPaint = new SKPaint { Style = SKPaintStyle.Fill, IsAntialias = true };
        using var labelPaint = new SKPaint { Color = TextMuted, IsAntialias = true };
        using var valuePaint = new SKPaint { Color = TextPrimary, IsAntialias = true };

        for (var g = 1; g <= 3; g++)
        {
            var gy = topOffset + chartHeight - (chartHeight * g / 4f);
            canvas.DrawLine(leftMargin, gy, leftMargin + chartWidth, gy, gridPaint);
        }

        var baselineY = topOffset + chartHeight;
        canvas.DrawLine(leftMargin, baselineY, leftMargin + chartWidth, baselineY, axisPaint);
        canvas.DrawLine(leftMargin, topOffset, leftMargin, baselineY, axisPaint);

        for (var i = 0; i < points.Count; i++)
        {
            var pt = points[i];
            var slotIndex = isRtl ? points.Count - 1 - i : i;
            var x = leftMargin + (slotIndex * slotWidth) + ((slotWidth - barWidth) / 2f);
            var barHeight = (float)(Math.Max(0.0, pt.Value) / maxValue * chartHeight);
            var y = baselineY - barHeight;

            barPaint.Color = ResolveSeriesColor(i, pt.ColorHex, primaryAccentHex);
            if (barHeight > 0.5f)
            {
                canvas.DrawRoundRect(
                    new SKRoundRect(new SKRect(x, y, x + barWidth, baselineY), 3f, 3f),
                    barPaint
                );
            }

            var valueText = FormatValue(pt.Value, model.ValueFormat);
            using var valueFont = new SKFont(
                DocumentFontRegistry.GetSkiaTypefaceForText(valueText, bold: true),
                9.5f
            );
            canvas.DrawText(
                valueText,
                x + (barWidth / 2f),
                Math.Max(topOffset - 2f, y - 4f),
                SKTextAlign.Center,
                valueFont,
                valuePaint
            );

            var labelText = Truncate(pt.Label, 11);
            using var labelFont = new SKFont(
                DocumentFontRegistry.GetSkiaTypefaceForText(labelText),
                9.5f
            );
            canvas.DrawText(
                labelText,
                x + (barWidth / 2f),
                baselineY + 15f,
                SKTextAlign.Center,
                labelFont,
                labelPaint
            );
        }

        return EncodePng(surface);
    }

    private static byte[] RenderLineChart(
        ReportChartModel model,
        bool isRtl,
        int width,
        int height,
        string? primaryAccentHex
    )
    {
        if (model.Points.Count < 2)
        {
            return RenderVerticalBarChart(model, isRtl, width, height, primaryAccentHex);
        }

        var points = model.Points;
        var hasSecondary = points.Any(p => p.SecondaryValue.HasValue);
        var maxValue = Math.Max(
            1.0,
            points.Max(p =>
                Math.Max(Math.Max(0.0, p.Value), Math.Max(0.0, p.SecondaryValue ?? 0.0))
            )
        );

        using var surface = SKSurface.Create(new SKImageInfo(width, height));
        if (surface is null)
        {
            return [];
        }

        var canvas = surface.Canvas;
        canvas.Clear(SKColors.White);

        var topOffset = DrawHeader(canvas, model, isRtl, width) + 18f;
        const float leftMargin = 48f;
        const float rightMargin = 24f;
        const float bottomMargin = 36f;
        var chartWidth = Math.Max(80f, width - leftMargin - rightMargin);
        var chartHeight = Math.Max(60f, height - topOffset - bottomMargin);
        var baselineY = topOffset + chartHeight;

        using var axisPaint = new SKPaint
        {
            Color = Hairline,
            StrokeWidth = 1f,
            IsAntialias = true,
        };
        using var gridPaint = new SKPaint
        {
            Color = SurfaceSubtle,
            StrokeWidth = 1f,
            IsAntialias = true,
        };
        for (var g = 1; g <= 3; g++)
        {
            var gy = baselineY - (chartHeight * g / 4f);
            canvas.DrawLine(leftMargin, gy, leftMargin + chartWidth, gy, gridPaint);
        }
        canvas.DrawLine(leftMargin, baselineY, leftMargin + chartWidth, baselineY, axisPaint);
        canvas.DrawLine(leftMargin, topOffset, leftMargin, baselineY, axisPaint);

        var primaryColor = ResolveSeriesColor(0, null, primaryAccentHex);
        var secondaryColor = CvdPalette[2]; // CVD orange #EB6834

        DrawSeriesPath(
            canvas,
            points.Select(p => Math.Max(0.0, p.Value)).ToList(),
            primaryColor,
            leftMargin,
            chartWidth,
            chartHeight,
            baselineY,
            maxValue,
            isRtl
        );

        if (hasSecondary)
        {
            DrawSeriesPath(
                canvas,
                points.Select(p => Math.Max(0.0, p.SecondaryValue ?? 0.0)).ToList(),
                secondaryColor,
                leftMargin,
                chartWidth,
                chartHeight,
                baselineY,
                maxValue,
                isRtl
            );
        }

        DrawLineLegend(
            canvas,
            model,
            primaryColor,
            secondaryColor,
            hasSecondary,
            leftMargin,
            topOffset - 12f
        );

        using var labelPaint = new SKPaint { Color = TextMuted, IsAntialias = true };
        var step = Math.Max(1, points.Count / 6);
        for (var i = 0; i < points.Count; i += step)
        {
            var t = (float)i / (points.Count - 1);
            var x = isRtl ? leftMargin + ((1f - t) * chartWidth) : leftMargin + (t * chartWidth);
            var labelText = Truncate(points[i].Label, 10);
            using var dateFont = new SKFont(
                DocumentFontRegistry.GetSkiaTypefaceForText(labelText),
                9f
            );
            canvas.DrawText(
                labelText,
                x,
                baselineY + 15f,
                SKTextAlign.Center,
                dateFont,
                labelPaint
            );
        }

        return EncodePng(surface);
    }

    private static byte[] RenderDonutChart(
        ReportChartModel model,
        bool isRtl,
        int width,
        int height
    )
    {
        var points = model.Points.Where(p => p.Value > 0).Take(8).ToList();
        var total = points.Sum(p => p.Value);
        if (total <= 0)
        {
            return [];
        }

        using var surface = SKSurface.Create(new SKImageInfo(width, height));
        if (surface is null)
        {
            return [];
        }

        var canvas = surface.Canvas;
        canvas.Clear(SKColors.White);

        var topOffset = DrawHeader(canvas, model, isRtl, width) + 8f;
        var availHeight = Math.Max(80f, height - topOffset - 16f);
        var centerX = isRtl ? width * 0.72f : width * 0.28f;
        var centerY = topOffset + (availHeight / 2f);
        var outerRadius = Math.Min(width * 0.20f, (availHeight / 2f) - 10f);
        var innerRadius = outerRadius * 0.56f;

        var outerRect = new SKRect(
            centerX - outerRadius,
            centerY - outerRadius,
            centerX + outerRadius,
            centerY + outerRadius
        );

        using var slicePaint = new SKPaint { Style = SKPaintStyle.Fill, IsAntialias = true };
        using var holePaint = new SKPaint
        {
            Color = SKColors.White,
            Style = SKPaintStyle.Fill,
            IsAntialias = true,
        };
        using var dotPaint = new SKPaint { Style = SKPaintStyle.Fill, IsAntialias = true };
        using var textPaint = new SKPaint { Color = TextPrimary, IsAntialias = true };
        using var mutedPaint = new SKPaint { Color = TextMuted, IsAntialias = true };

        var startAngle = -90f;
        for (var i = 0; i < points.Count; i++)
        {
            var sweep = (float)(points[i].Value / total * 360.0);
            slicePaint.Color = ResolveSeriesColor(i, points[i].ColorHex, null);
            canvas.DrawArc(outerRect, startAngle, sweep, useCenter: true, slicePaint);
            startAngle += sweep;
        }

        canvas.DrawCircle(centerX, centerY, innerRadius, holePaint);

        var totalText = FormatValue(total, model.ValueFormat);
        using var totalFont = new SKFont(
            DocumentFontRegistry.GetSkiaTypefaceForText(totalText, bold: true),
            13f
        );
        canvas.DrawText(totalText, centerX, centerY + 5f, SKTextAlign.Center, totalFont, textPaint);

        var legendY = topOffset + 16f;
        for (var i = 0; i < points.Count; i++)
        {
            var pct = points[i].Value / total * 100.0;
            dotPaint.Color = ResolveSeriesColor(i, points[i].ColorHex, null);
            var legendText = $"{Truncate(points[i].Label, 22)} ({pct:F1}%)";
            using var legendFont = new SKFont(
                DocumentFontRegistry.GetSkiaTypefaceForText(legendText),
                10.5f
            );

            if (isRtl)
            {
                var dotX = (width * 0.44f);
                canvas.DrawCircle(dotX, legendY - 3f, 4.5f, dotPaint);
                canvas.DrawText(
                    legendText,
                    dotX - 12f,
                    legendY + 1f,
                    SKTextAlign.Right,
                    legendFont,
                    mutedPaint
                );
            }
            else
            {
                var dotX = width * 0.53f;
                canvas.DrawCircle(dotX, legendY - 3f, 4.5f, dotPaint);
                canvas.DrawText(
                    legendText,
                    dotX + 12f,
                    legendY + 1f,
                    SKTextAlign.Left,
                    legendFont,
                    mutedPaint
                );
            }

            legendY += 22f;
        }

        return EncodePng(surface);
    }

    private static float DrawHeader(SKCanvas canvas, ReportChartModel model, bool isRtl, int width)
    {
        var y = 22f;
        if (!string.IsNullOrWhiteSpace(model.Title))
        {
            using var titlePaint = new SKPaint { Color = TextPrimary, IsAntialias = true };
            using var titleFont = new SKFont(
                DocumentFontRegistry.GetSkiaTypefaceForText(model.Title, bold: true),
                13f
            );
            var x = isRtl ? width - 20f : 20f;
            var align = isRtl ? SKTextAlign.Right : SKTextAlign.Left;
            canvas.DrawText(model.Title, x, y, align, titleFont, titlePaint);
            y += 16f;
        }

        if (!string.IsNullOrWhiteSpace(model.Subtitle))
        {
            using var subPaint = new SKPaint { Color = TextMuted, IsAntialias = true };
            using var subFont = new SKFont(
                DocumentFontRegistry.GetSkiaTypefaceForText(model.Subtitle),
                10f
            );
            var x = isRtl ? width - 20f : 20f;
            var align = isRtl ? SKTextAlign.Right : SKTextAlign.Left;
            canvas.DrawText(model.Subtitle, x, y, align, subFont, subPaint);
            y += 14f;
        }

        return y + 6f;
    }

    private static void DrawSeriesPath(
        SKCanvas canvas,
        IReadOnlyList<double> values,
        SKColor color,
        float leftMargin,
        float chartWidth,
        float chartHeight,
        float baselineY,
        double maxValue,
        bool isRtl
    )
    {
        using var linePaint = new SKPaint
        {
            Color = color,
            StrokeWidth = 2.25f,
            Style = SKPaintStyle.Stroke,
            IsAntialias = true,
            StrokeCap = SKStrokeCap.Round,
            StrokeJoin = SKStrokeJoin.Round,
        };
        using var dotPaint = new SKPaint
        {
            Color = color,
            Style = SKPaintStyle.Fill,
            IsAntialias = true,
        };
        using var path = new SKPath();

        for (var i = 0; i < values.Count; i++)
        {
            var t = (float)i / (values.Count - 1);
            var x = isRtl ? leftMargin + ((1f - t) * chartWidth) : leftMargin + (t * chartWidth);
            var y = baselineY - (float)(values[i] / maxValue * chartHeight);

            if (i == 0)
            {
                path.MoveTo(x, y);
            }
            else
            {
                path.LineTo(x, y);
            }
        }

        canvas.DrawPath(path, linePaint);

        if (values.Count <= 24)
        {
            for (var i = 0; i < values.Count; i++)
            {
                var t = (float)i / (values.Count - 1);
                var x = isRtl
                    ? leftMargin + ((1f - t) * chartWidth)
                    : leftMargin + (t * chartWidth);
                var y = baselineY - (float)(values[i] / maxValue * chartHeight);
                canvas.DrawCircle(x, y, 3f, dotPaint);
            }
        }
    }

    private static void DrawLineLegend(
        SKCanvas canvas,
        ReportChartModel model,
        SKColor primaryColor,
        SKColor secondaryColor,
        bool hasSecondary,
        float xStart,
        float y
    )
    {
        var primaryLabel = string.IsNullOrWhiteSpace(model.PrimarySeriesLabel)
            ? "Primary"
            : model.PrimarySeriesLabel;
        using var dotPaint = new SKPaint { Style = SKPaintStyle.Fill, IsAntialias = true };
        using var textPaint = new SKPaint { Color = TextMuted, IsAntialias = true };
        using var primaryFont = new SKFont(
            DocumentFontRegistry.GetSkiaTypefaceForText(primaryLabel),
            10f
        );

        dotPaint.Color = primaryColor;
        canvas.DrawCircle(xStart + 6f, y - 3f, 4f, dotPaint);
        canvas.DrawText(primaryLabel, xStart + 15f, y, SKTextAlign.Left, primaryFont, textPaint);

        if (hasSecondary)
        {
            var secondaryLabel = string.IsNullOrWhiteSpace(model.SecondarySeriesLabel)
                ? "Comparison"
                : model.SecondarySeriesLabel;
            using var secondaryFont = new SKFont(
                DocumentFontRegistry.GetSkiaTypefaceForText(secondaryLabel),
                10f
            );
            var offset = xStart + 120f;
            dotPaint.Color = secondaryColor;
            canvas.DrawCircle(offset + 6f, y - 3f, 4f, dotPaint);
            canvas.DrawText(
                secondaryLabel,
                offset + 15f,
                y,
                SKTextAlign.Left,
                secondaryFont,
                textPaint
            );
        }
    }

    private static byte[] EncodePng(SKSurface surface)
    {
        using var image = surface.Snapshot();
        using var encoded = image.Encode(SKEncodedImageFormat.Png, 92);
        return encoded.ToArray();
    }

    private static SKColor ResolveSeriesColor(int index, string? pointHex, string? primaryAccentHex)
    {
        if (DocumentColorHelper.TryParseHexRgb(pointHex, out var pr, out var pg, out var pb))
        {
            return new SKColor(pr, pg, pb);
        }

        if (
            index == 0
            && DocumentColorHelper.TryParseHexRgb(
                primaryAccentHex,
                out var ar,
                out var ag,
                out var ab
            )
            && DocumentColorHelper.GetContrastRatio(
                primaryAccentHex!,
                NexusDocumentPalette.SurfaceWhiteHex
            ) >= 2.5
        )
        {
            return new SKColor(ar, ag, ab);
        }

        return CvdPalette[index % CvdPalette.Length];
    }

    private static SKColor ParseSkColor(string hex, SKColor fallback) =>
        DocumentColorHelper.TryParseHexRgb(hex, out var r, out var g, out var b)
            ? new SKColor(r, g, b)
            : fallback;

    private static string FormatValue(double value, string? format)
    {
        if (!string.IsNullOrWhiteSpace(format))
        {
            return value.ToString(format, CultureInfo.InvariantCulture);
        }

        return Math.Abs(value - Math.Round(value)) < 0.005
            ? value.ToString("N0", CultureInfo.InvariantCulture)
            : value.ToString("N2", CultureInfo.InvariantCulture);
    }

    private static string Truncate(string? value, int maxLen)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var trimmed = value.Trim();
        return trimmed.Length <= maxLen
            ? trimmed
            : string.Concat(trimmed.AsSpan(0, maxLen - 1), "…");
    }
}
