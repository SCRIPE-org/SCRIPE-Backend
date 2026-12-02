namespace CustomFields.Application.Helpers;

/// <summary>
/// Parser for a Select field's newline-delimited Options column. Conceptually this
/// is Select's own implementation detail (Wave 2 Step 2.1 D33) -- it now backs
/// SelectValueTypeHandler.Validate (CustomFields.Application.ValueTypes) -- but it
/// stays its own internal-static file rather than moving inside that handler
/// because 3 other call sites still depend on it directly, pending their own
/// migration onto the IValueTypeHandler seam: SaveEntityCustomFieldValuesCommandHandler
/// (Task 7's rewire retires this handler's own use), GetBulkEntityCustomFieldValuesQueryHandler
/// and GetEntityCustomFieldValuesQueryHandler (Task 8's Project() rewire), and
/// FieldDefinitionBundleBuilder.BuildOptions (Task 9's Options-ownership-duplication
/// collapse). Do not add new call sites outside those seams -- once Tasks 7-9
/// land, every remaining caller should go through IValueTypeHandler.
///
/// Wave 2 Step 2.5 Task 6 (ruling R8) named a THIRD legitimate seam:
/// TextValueTypeHandler.RunOneOfList (CustomFields.Application.ValueTypes) reuses
/// ParseOptions to read a ValidatorKind.OneOfList field's ValidatorParam as the
/// same newline-delimited allowed-value list shape Options already uses -- it is
/// already inside the IValueTypeHandler seam (an IValueTypeHandler.Validate
/// implementation calling this parser directly, exactly like SelectValueTypeHandler
/// above), just a different handler and a different owning column. This is a
/// deliberate, reviewed addition, not the kind of new call site the prohibition
/// above warns against.
///
/// Options is persisted verbatim with no normalization at write time
/// (CreateCustomFieldCommandHandler), so a stored entry can carry incidental
/// leading/trailing whitespace (e.g. "S \nM \nL"). Both the read path
/// (GetEntityCustomFieldValuesQueryHandler, advertising the allowed options) and
/// the write path (validating a submitted option) must derive the exact same
/// option list from the exact same Options value, or a client that round-trips
/// what GET returned can be rejected by PUT. Trimming here -- once, in one place
/// -- is what keeps them in agreement.
/// </summary>
internal static class CustomFieldOptionsParser
{
    public static string[] ParseOptions(string? options) =>
        (options ?? string.Empty).Split(
            '\n',
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
        );
}
