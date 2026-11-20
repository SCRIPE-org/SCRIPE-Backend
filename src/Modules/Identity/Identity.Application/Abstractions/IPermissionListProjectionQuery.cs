using Identity.Application.DTOs.Permission;

namespace Identity.Application.Abstractions;

/// <summary>Reads filtered permission responses through the registered database projection.</summary>
public interface IPermissionListProjectionQuery
{
    /// <summary>Gets the matching permission responses without tracking entities.</summary>
    Task<IReadOnlyList<PermissionResponse>> ExecuteAsync(
        string? category,
        string? search,
        CancellationToken cancellationToken = default
    );
}
