namespace Core.Application.Documents;

/// <summary>
/// Semantic data type hint for report table columns across PDF and styled XLSX renderers.
/// </summary>
public enum ReportColumnKind
{
    Text = 1,
    Number = 2,
    Currency = 3,
    Percent = 4,
    Date = 5,
    DateTime = 6,
    Phone = 7,
    Boolean = 8,
    StatusBadge = 9,
}
