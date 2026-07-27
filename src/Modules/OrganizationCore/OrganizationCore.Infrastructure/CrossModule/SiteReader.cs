using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using OrganizationCore.Domain.Interfaces;

namespace OrganizationCore.Infrastructure.CrossModule;

/// <summary>
/// Default <see cref="ISiteReader"/>: delegates to <see cref="ISiteRepository"/>, which
/// is already tenant-filtered at the DbContext level. The explicit
/// <c>site.TenantId != tenantId</c> check below is defense in depth — the loaded row's
/// tenant is verified rather than trusted as the only authorization, so a caller-supplied
/// <paramref name="tenantId"/>/<c>siteId</c> mismatch can never appear valid even if the
/// ambient query filter were ever bypassed.
/// </summary>
public sealed class SiteReader : ISiteReader
{
    private readonly ISiteRepository _repository;

    public SiteReader(ISiteRepository repository)
    {
        _repository = repository;
    }

    public async Task<Result<SiteSummary>> GetByIdAsync(Guid tenantId, Guid siteId, CancellationToken ct = default)
    {
        var site = await _repository.GetByIdAsync(siteId, ct);

        // Identical outcome for "does not exist" and "exists in a different tenant" —
        // never let a foreign reference be distinguishable from an absent one.
        if (site is null || site.TenantId != tenantId)
        {
            return Error.NotFound(ErrorCodes.NotFound, "The referenced site was not found.");
        }

        return new SiteSummary(site.Id, tenantId, site.Name, site.TimeZone);
    }
}
