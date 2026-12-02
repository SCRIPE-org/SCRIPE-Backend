namespace Core.Application.DataExchange;

public sealed record CustomFieldBatchRowInput(
    int RowNumber,
    Guid OwnerEntityId,
    IReadOnlyDictionary<string, string?> Values
);

public sealed record CustomFieldBatchValidationItem(
    int RowNumber,
    IReadOnlyDictionary<string, string?> Values
);

/// <summary>
/// Cross-module contract between DataTransfer / DataExchange providers and the CustomFields module.
/// Enforces FieldMask PATCH semantics on Update/Upsert (unmapped custom fields remain untouched)
/// and applies tier-1 ICustomFieldRestrictionResolver on both schema metadata and export values.
/// </summary>
public interface ICustomFieldBatchDataExchangeBridge
{
    Task<IReadOnlyList<DataExchangeColumnDescriptor>> GetCustomFieldColumnsAsync(
        string entityTypeKey,
        string permissionResource,
        CancellationToken ct = default
    );

    Task<IReadOnlyList<DataExchangeRowValidationError>> ValidateBatchAsync(
        string entityTypeKey,
        string permissionResource,
        IReadOnlySet<string> mappedCustomFieldKeys,
        IReadOnlyList<CustomFieldBatchValidationItem> rows,
        CancellationToken ct = default
    );

    /// <summary>
    /// Applies PATCH updates ONLY for custom field keys present in <paramref name="mappedCustomFieldKeys"/>.
    /// Absent keys are strictly preserved (never nulled).
    /// </summary>
    Task<IReadOnlyList<DataExchangeRowValidationError>> ApplyBatchPatchAsync(
        string entityTypeKey,
        string permissionResource,
        IReadOnlySet<string> mappedCustomFieldKeys,
        IReadOnlyList<CustomFieldBatchRowInput> rows,
        CancellationToken ct = default
    );

    Task<IReadOnlyDictionary<Guid, IReadOnlyDictionary<string, string?>>> GetExportValuesBatchAsync(
        string entityTypeKey,
        string permissionResource,
        IReadOnlyCollection<Guid> ownerIds,
        IReadOnlySet<string> callerRestrictedFields,
        CancellationToken ct = default
    );
}

public sealed class NoOpCustomFieldBatchDataExchangeBridge : ICustomFieldBatchDataExchangeBridge
{
    public Task<IReadOnlyList<DataExchangeColumnDescriptor>> GetCustomFieldColumnsAsync(
        string entityTypeKey,
        string permissionResource,
        CancellationToken ct = default
    ) => Task.FromResult<IReadOnlyList<DataExchangeColumnDescriptor>>([]);

    public Task<IReadOnlyList<DataExchangeRowValidationError>> ValidateBatchAsync(
        string entityTypeKey,
        string permissionResource,
        IReadOnlySet<string> mappedCustomFieldKeys,
        IReadOnlyList<CustomFieldBatchValidationItem> rows,
        CancellationToken ct = default
    ) => Task.FromResult<IReadOnlyList<DataExchangeRowValidationError>>([]);

    public Task<IReadOnlyList<DataExchangeRowValidationError>> ApplyBatchPatchAsync(
        string entityTypeKey,
        string permissionResource,
        IReadOnlySet<string> mappedCustomFieldKeys,
        IReadOnlyList<CustomFieldBatchRowInput> rows,
        CancellationToken ct = default
    ) => Task.FromResult<IReadOnlyList<DataExchangeRowValidationError>>([]);

    public Task<
        IReadOnlyDictionary<Guid, IReadOnlyDictionary<string, string?>>
    > GetExportValuesBatchAsync(
        string entityTypeKey,
        string permissionResource,
        IReadOnlyCollection<Guid> ownerIds,
        IReadOnlySet<string> callerRestrictedFields,
        CancellationToken ct = default
    ) =>
        Task.FromResult<IReadOnlyDictionary<Guid, IReadOnlyDictionary<string, string?>>>(
            new Dictionary<Guid, IReadOnlyDictionary<string, string?>>()
        );
}
