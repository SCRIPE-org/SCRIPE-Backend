using System.Globalization;
using System.Text;
using Core.Application.DataExchange;
using Hrms.Application.DTOs;

namespace Hrms.Application.Commands;

internal static class AttendanceCsvParser
{
    public static List<CsvAttendanceImportRowDto> ParseCsvLines(string csvContent)
    {
        var result = new List<CsvAttendanceImportRowDto>();
        if (string.IsNullOrWhiteSpace(csvContent))
            return result;

        var records = ParseRfc4180Records(csvContent);
        if (records.Count <= 1)
            return result;

        for (int i = 1; i < records.Count; i++)
        {
            var parts = records[i];
            if (parts.Count == 0 || parts.All(string.IsNullOrWhiteSpace))
                continue;

            static string SanitizeCell(string? raw)
            {
                var cleaned = CsvFormulaGuard.StripBidiControls(raw);
                return cleaned.Trim();
            }

            var empCode = parts.Count > 0 ? SanitizeCell(parts[0]) : "";
            var date = parts.Count > 1 ? SanitizeCell(parts[1]) : "";
            var checkIn = parts.Count > 2 ? SanitizeCell(parts[2]) : null;
            if (string.IsNullOrEmpty(checkIn))
                checkIn = null;
            var checkOut = parts.Count > 3 ? SanitizeCell(parts[3]) : null;
            if (string.IsNullOrEmpty(checkOut))
                checkOut = null;
            var tz = parts.Count > 4 ? SanitizeCell(parts[4]) : null;
            if (string.IsNullOrEmpty(tz))
                tz = null;
            var key = parts.Count > 5 ? SanitizeCell(parts[5]) : null;
            if (string.IsNullOrEmpty(key))
                key = null;

            result.Add(new CsvAttendanceImportRowDto(i, empCode, date, checkIn, checkOut, tz, key));
        }

        return result;
    }

    private static List<List<string>> ParseRfc4180Records(string csvContent)
    {
        var rows = new List<List<string>>();
        var currentRow = new List<string>();
        var currentField = new StringBuilder();
        bool inQuotes = false;

        for (int i = 0; i < csvContent.Length; i++)
        {
            char c = csvContent[i];
            if (inQuotes)
            {
                if (c == '"')
                {
                    if (i + 1 < csvContent.Length && csvContent[i + 1] == '"')
                    {
                        currentField.Append('"');
                        i++;
                    }
                    else
                    {
                        inQuotes = false;
                    }
                }
                else
                {
                    currentField.Append(c);
                }
            }
            else
            {
                if (c == '"' && currentField.Length == 0)
                {
                    inQuotes = true;
                }
                else if (c == ',')
                {
                    currentRow.Add(currentField.ToString());
                    currentField.Clear();
                }
                else if (c == '\r' || c == '\n')
                {
                    if (c == '\r' && i + 1 < csvContent.Length && csvContent[i + 1] == '\n')
                    {
                        i++;
                    }

                    currentRow.Add(currentField.ToString());
                    currentField.Clear();
                    if (currentRow.Count > 1 || !string.IsNullOrWhiteSpace(currentRow[0]))
                    {
                        rows.Add(currentRow);
                    }
                    currentRow = new List<string>();
                }
                else
                {
                    currentField.Append(c);
                }
            }
        }

        if (currentField.Length > 0 || currentRow.Count > 0)
        {
            currentRow.Add(currentField.ToString());
            if (currentRow.Count > 1 || !string.IsNullOrWhiteSpace(currentRow[0]))
            {
                rows.Add(currentRow);
            }
        }

        return rows;
    }

    public static DateTimeOffset? ParseDateTime(
        DateOnly date,
        string? timeStr,
        string defaultTimezone
    )
    {
        if (string.IsNullOrWhiteSpace(timeStr))
            return null;

        if (TimeSpan.TryParse(timeStr, CultureInfo.InvariantCulture, out var ts))
        {
            return new DateTimeOffset(
                date.Year,
                date.Month,
                date.Day,
                ts.Hours,
                ts.Minutes,
                ts.Seconds,
                TimeSpan.Zero
            );
        }

        if (
            DateTimeOffset.TryParse(
                timeStr,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                out var dto
            )
        )
        {
            return dto.ToUniversalTime();
        }

        return null;
    }
}
