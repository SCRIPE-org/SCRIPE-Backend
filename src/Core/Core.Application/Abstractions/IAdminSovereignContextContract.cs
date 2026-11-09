namespace Core.Application.Abstractions;

/// <summary>
/// Cross-module synchronous read contract for the B2B Enterprise Account context.
/// Allows other SCRIPE modules (Venue, CRM, HRMS, Academy, Communication) to query
/// an Administrator's preferences, active branch, and operational availability without
/// taking a physical dependency on the Identity module schema.
/// </summary>
public interface IAdminSovereignContextContract
{
    /// <summary>
    /// Retrieves the administrator's B2B operational context, timezone, and preferences.
    /// </summary>
    Task<AdminSovereignContextDto?> GetAdminContextAsync(
        Guid adminId,
        CancellationToken ct = default
    );
}

/// <summary>
/// Read-only projection of an Administrator's B2B enterprise context exposed across modules.
/// </summary>
public sealed record AdminSovereignContextDto(
    Guid AdminId,
    Guid? TenantId,
    string FullName,
    string Email,
    string? StaffCode,
    string? ActiveBranchName,
    bool IsAvailableForOperations,
    string OperatingTimezone,
    string LanguageCode
);
