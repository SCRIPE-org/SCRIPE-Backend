namespace Identity.Application.DTOs.User;

/// <summary>
/// Data transfer object representing a bulk users filter request.
/// </summary>
public sealed record BulkUsersFilterRequest(
    string? Search = null,
    bool? IsActive = null
);
