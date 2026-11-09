using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace CustomFields.Application.Commands;

/// <summary>
/// Create a new field group -- an ordered UI grouping of field definitions for one
/// entity type (Wave 5 row 5.2, FieldGroup's first write path).
/// </summary>
public sealed record CreateFieldGroupCommand(
    string EntityTypeKey,
    // Wave 6 row 6.5. Positioned second, matching the request DTO, because this command has no
    // trailing-optional convention to preserve -- every parameter is required and the only existing
    // optional (IsGlobal) stays last.
    string StableKey,
    string LabelEn,
    string? LabelAr,
    int SortOrder,
    // Same shape as CreateCustomFieldCommand.IsGlobal: explicit override to force
    // TenantId = null (platform-owned, inherited by every tenant). The handler
    // independently re-checks IsSuperAdmin before honoring this -- never trust it
    // on its own, it arrives from the client.
    bool IsGlobal = false
) : ICommand<string>, IInvalidatesCache, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "CustomFields.Enabled";
    public string[] CachePrefixesToInvalidate => ["CustomFields:"];
}

/// <summary>
/// Update a field group's display metadata. EntityTypeKey and tenant scope are
/// immutable once created -- same convention as UpdateCustomFieldCommand.
/// </summary>
public sealed record UpdateFieldGroupCommand(
    string Id,
    string LabelEn,
    string? LabelAr,
    int SortOrder,
    byte[]? RowVersion = null
) : ICommand, IInvalidatesCache, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "CustomFields.Enabled";
    public string[] CachePrefixesToInvalidate => ["CustomFields:"];
}

/// <summary>
/// Delete a field group (soft delete). Every FieldDefinition currently pointing at
/// this group (across every tenant it is visible to, for a platform-owned group) is
/// ungrouped (FieldGroupId set to null) in the SAME SaveChangesAsync call -- see
/// DeleteFieldGroupCommandHandler's own doc comment for why this cannot rely on the
/// FK's DB-level OnDelete(SetNull) action alone.
/// </summary>
public sealed record DeleteFieldGroupCommand(string Id)
    : ICommand,
        IInvalidatesCache,
        IRequireFeature,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "CustomFields.Enabled";
    public string[] CachePrefixesToInvalidate => ["CustomFields:"];
}

/// <summary>
/// Reorder field groups: a full reordered-array POST covering every group the caller
/// wants to reassign a SortOrder to, the same "house" shape as
/// Identity.Application.Commands.Menu.ReorderMenuItemsCommand -- not a per-move delta.
/// Applying the same payload twice converges to the same final SortOrder values
/// (idempotent), and every item is validated (decrypts, exists, tenant-owned) before
/// any row is mutated, so a single bad item fails the whole request rather than
/// leaving a partially-applied order (safe).
/// </summary>
public sealed record ReorderFieldGroupsCommand(IReadOnlyList<FieldGroupReorderItem> Items)
    : ICommand,
        IInvalidatesCache,
        IRequireFeature,
        IIdempotentCommand
{
    public byte[]? RowVersion { get; set; }
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "CustomFields.Enabled";
    public string[] CachePrefixesToInvalidate => ["CustomFields:"];
}

/// <summary>One field group's new position. Id is the encrypted external id, same
/// convention as every other command in this module.</summary>
/// <summary>
/// Represents the FieldGroupReorderItem type.
/// </summary>
public sealed record FieldGroupReorderItem(string Id, int SortOrder);
