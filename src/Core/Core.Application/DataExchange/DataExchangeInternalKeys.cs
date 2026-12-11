namespace Core.Application.DataExchange;

/// <summary>
/// RAM-only transient dictionary keys used internally between <see cref="IEntityDataExchangeProvider"/>
/// implementations and the DataTransfer streaming orchestrator (for example, carrying entity IDs for
/// custom-field hydration when the public <c>Id</c> column is deselected or restricted). Keys matching
/// <see cref="InternalKeyPrefix"/> MUST be stripped before rows exit the streaming pipeline and are
/// defensively ignored by <see cref="ISpreadsheetStreamEngine"/>.
/// </summary>
public static class DataExchangeInternalKeys
{
    public const string InternalKeyPrefix = "__scripe_internal_";
    public const string TransientEntityId = "__scripe_internal_entity_id";

    public static bool IsInternalKey(string? key) =>
        !string.IsNullOrWhiteSpace(key)
        && key.Trim().StartsWith(InternalKeyPrefix, StringComparison.OrdinalIgnoreCase);
}
