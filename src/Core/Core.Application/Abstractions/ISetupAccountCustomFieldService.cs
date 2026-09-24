using Core.Application.Common;

namespace Core.Application.Abstractions;

/// <summary>
/// DTO representing a custom field definition and its current value for the public account setup flow.
/// </summary>
public sealed record SetupCustomFieldDto(
    string Key,
    string LabelEn,
    string? LabelAr,
    string? PlaceholderEn,
    string? PlaceholderAr,
    string ValueType,
    bool IsRequired,
    int Sensitivity,
    string? Options,
    string? OptionsAr,
    int SortOrder,
    object? CurrentValue
);

/// <summary>
/// Cross-module service for reading and saving custom fields during public account setup.
/// Authenticated via the cryptographic one-time setup token rather than an interactive session.
/// </summary>
public interface ISetupAccountCustomFieldService
{
    Task<IReadOnlyList<SetupCustomFieldDto>> GetFieldsForSetupAsync(
        string entityTypeKey,
        Guid ownerId,
        Guid? tenantId,
        CancellationToken ct = default
    );

    Task<Result> SaveFieldsFromSetupAsync(
        string entityTypeKey,
        Guid ownerId,
        Guid? tenantId,
        IReadOnlyDictionary<string, object?> values,
        CancellationToken ct = default
    );
}
