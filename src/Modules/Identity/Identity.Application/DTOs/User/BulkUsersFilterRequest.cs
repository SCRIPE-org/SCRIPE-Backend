namespace Identity.Application.DTOs.User;

public sealed record BulkUsersFilterRequest(
    string? Search = null,
    bool? IsActive = null
);
