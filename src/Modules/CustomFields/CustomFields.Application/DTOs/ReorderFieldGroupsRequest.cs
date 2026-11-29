using System.ComponentModel.DataAnnotations;

namespace CustomFields.Application.DTOs;

/// <summary>
/// Request DTO for reordering field groups: the full set of groups the caller wants
/// reassigned a SortOrder, not a single move. See ReorderFieldGroupsCommand's own doc
/// comment for the house pattern this follows.
/// </summary>
public sealed record ReorderFieldGroupsRequest(
    // Fix round 1 (M-1): capped at the model-binding boundary, matching
    // ReorderFieldGroupsCommandHandler.MaxReorderItems -- the handler enforces the same cap
    // independently (with a localized message) since a command handler can also be reached
    // directly by a caller that bypasses model-validation attributes (e.g. from a test or a
    // future in-process caller), not only through this HTTP request DTO.
    [Required]
    [MaxLength(100)]
        IReadOnlyList<ReorderFieldGroupItemRequest> Items
);

/// <summary>One field group's new position within a reorder request.</summary>
/// <summary>
/// Represents the ReorderFieldGroupItemRequest type.
/// </summary>
public sealed record ReorderFieldGroupItemRequest([Required] string Id, int SortOrder);
