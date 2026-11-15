using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Domain.Interfaces;

namespace Identity.Infrastructure.CrossModule;

/// <summary>
/// Default <see cref="IAdminReader"/>: delegates to <see cref="IAdminRepository"/>,
/// which is already tenant-filtered at the DbContext level. The explicit
/// <c>admin.TenantId != tenantId</c> check below is defense in depth — the loaded row's
/// tenant is verified rather than trusted as the only authorization, so a caller-supplied
/// <paramref name="tenantId"/>/<c>adminId</c> mismatch can never appear valid even if the
/// ambient query filter were ever bypassed. A system admin (TenantId is null) can never
/// match a caller-supplied tenantId, so it is never resolvable through this reader.
/// </summary>
public sealed class AdminReader : IAdminReader
{
    private readonly IAdminRepository _repository;

    /// <summary>
    /// Initializes a new instance of <see cref="AdminReader"/>.
    /// </summary>
    public AdminReader(IAdminRepository repository)
    {
        _repository = repository;
    }

    /// <inheritdoc />
    public async Task<Result<AdminSummary>> GetByIdAsync(
        Guid tenantId,
        Guid adminId,
        CancellationToken ct = default
    )
    {
        var admin = await _repository.GetByIdAsync(adminId, ct);

        // Identical outcome for "does not exist" and "exists in a different tenant" —
        // never let a foreign reference be distinguishable from an absent one.
        if (admin is null || admin.TenantId != tenantId)
        {
            return Error.NotFound(ErrorCodes.NotFound, "The referenced admin was not found.");
        }

        return new AdminSummary(admin.Id, tenantId, admin.Username, admin.Email);
    }
}
