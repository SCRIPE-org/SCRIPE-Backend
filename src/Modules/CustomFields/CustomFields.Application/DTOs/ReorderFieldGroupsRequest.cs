using System.ComponentModel.DataAnnotations;

namespace CustomFields.Application.DTOs;

/// <summary>
/// Request DTO for reordering field groups: the full set of groups the caller wants
/// reassigned a SortOrder, not a single move. See ReorderFieldGroupsCommand's own doc
/// comment for the house pattern this follows.
/// </summary>
public sealed record ReorderFieldGroupsRequest(
    [Required] IReadOnlyList<ReorderFieldGroupItemRequest> Items
);

/// <summary>One field group's new position within a reorder request.</summary>
public sealed record ReorderFieldGroupItemRequest(
    [Required] string Id,
    int SortOrder
);
