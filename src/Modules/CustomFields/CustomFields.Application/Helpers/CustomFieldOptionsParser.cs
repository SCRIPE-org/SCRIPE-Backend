namespace CustomFields.Application.Helpers;

/// <summary>
/// Shared parser for a Select field's newline-delimited Options column. Options is
/// persisted verbatim with no normalization at write time
/// (CreateCustomFieldCommandHandler), so a stored entry can carry incidental
/// leading/trailing whitespace (e.g. "S \nM \nL"). Both the read path
/// (GetEntityCustomFieldValuesQueryHandler, advertising the allowed options) and
/// the write path (SaveEntityCustomFieldValuesCommandHandler.AssignScalar,
/// validating a submitted option) must derive the exact same option list from the
/// exact same Options value, or a client that round-trips what GET returned can be
/// rejected by PUT. Trimming here -- once, in one place -- is what keeps them in
/// agreement.
/// </summary>
internal static class CustomFieldOptionsParser
{
    public static string[] ParseOptions(string? options) =>
        (options ?? string.Empty).Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}
