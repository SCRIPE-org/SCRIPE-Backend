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
) : ICommand, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "WorkManagement.Enabled";
    public string[] CachePrefixesToInvalidate => ["WorkItems:"];
}

/// <summary>
/// Delete a work item (soft delete).
/// </summary>
public sealed record DeleteWorkItemCommand(string Id) : ICommand, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "WorkManagement.Enabled";
    public string[] CachePrefixesToInvalidate => ["WorkItems:"];
}
