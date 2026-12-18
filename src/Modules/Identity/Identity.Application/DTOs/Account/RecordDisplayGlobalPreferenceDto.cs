using System.ComponentModel.DataAnnotations;

namespace Identity.Application.DTOs.Account;

/// <summary>
/// Global personal defaults for record View details and Edit presentation modes (S05 Amendment A).
/// Owned by the My Account personal preferences scope.
/// </summary>
/// <param name="ViewMode">Default presentation mode for viewing record details ("adaptive", "full_page", "side_sheet", "split_view", or "expanded_row").</param>
/// <param name="EditMode">Default presentation mode for editing records ("adaptive", "full_page", "side_sheet", or "dialog").</param>
public sealed record RecordDisplayGlobalPreferenceDto(
    [MaxLength(32)] string ViewMode = "adaptive",
    [MaxLength(32)] string EditMode = "adaptive"
);
