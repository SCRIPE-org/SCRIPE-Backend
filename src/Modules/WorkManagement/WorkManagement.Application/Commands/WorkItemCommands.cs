using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using WorkManagement.Domain.Enums;

namespace WorkManagement.Application.Commands;

/// <summary>
/// Create a new work item (task), optionally attached to a registered
/// owning entity-type key + id.
/// </summary>
public sealed record CreateWorkItemCommand(
    string Title,
    string? Description,
    WorkItemStatus Status,
    WorkItemPriority Priority,
    DateTime? DueAt,
    string? OwnerEntityTypeKey,
    Guid? OwnerEntityId,
    Guid? AssignedToId
) : ICommand<string>, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "WorkManagement.Enabled";
    public string[] CachePrefixesToInvalidate => ["WorkItems:"];
}

/// <summary>
/// Update an existing work item. The owning entity binding is immutable once
/// created.
/// </summary>
public sealed record UpdateWorkItemCommand(
    string Id,
    string Title,
    string? Description,
    WorkItemStatus Status,
    WorkItemPriority Priority,
    DateTime? DueAt,
    Guid? AssignedToId,
    bool IsActive
) : ICommand, IInvalidatesCache, IRequireFeature, IHasRestrictableFields
{
    /// <summary>
    /// Concurrency token for optimistic concurrency control.
    /// </summary>
    public byte[]? RowVersion { get; set; }
    public string RequiredFeatureName => "WorkManagement.Enabled";
    public string[] CachePrefixesToInvalidate => ["WorkItems:"];

    /// <summary>
    /// FLS write-path enforcement resource key -- matches the "workitems" key
    /// <c>RestrictedFieldsAuthorizationFilter</c> derives from <c>WorkItemsController</c>.
    /// Known limitation: <see cref="Description"/> is unconditionally assigned by the handler
    /// (no <c>!= null</c> guard), so omitting it clears it rather than leaving it untouched --
    /// same accepted trade-off already shipped on <c>UpdateAdminCommandHandler</c> and Waves 1-2.
    /// </summary>
    public string RestrictableResource => "workitems";
}

/// <summary>
/// Delete a work item (soft delete).
/// </summary>
public sealed record DeleteWorkItemCommand(string Id) : ICommand, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "WorkManagement.Enabled";
    public string[] CachePrefixesToInvalidate => ["WorkItems:"];
}
