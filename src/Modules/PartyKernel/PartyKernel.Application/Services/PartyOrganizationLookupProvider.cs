using Core.Application.Abstractions;
using Core.Application.Common;
using PartyKernel.Domain.Entities;
using PartyKernel.Domain.Interfaces;

namespace PartyKernel.Application.Services;

/// <summary>Supplies tenant-checkable, TaxId-free organization rows to shared entity pickers.</summary>
public sealed class PartyOrganizationLookupProvider(IPartyOrganizationRepository organizations) : IEntityLookupProvider
{
    public const string PartyOrganizationKey = "party.organization";
    private const string UnnamedOrganization = "Unnamed organization";

    public IReadOnlyList<string> HandledKeys { get; } = [PartyOrganizationKey];

    public async Task<PagedResult<EntityLookupRow>> SearchAsync(
        EntityLookupRequest request, EntityLookupScope scope, CancellationToken ct)
    {
        if (!string.Equals(request.EntityTypeKey, PartyOrganizationKey, StringComparison.OrdinalIgnoreCase))
        {
            return PagedResult<EntityLookupRow>.Empty(request.Page, request.PageSize);
        }

        var (items, totalCount) = await organizations.GetLookupPagedAsync(
            request.Page, request.PageSize, request.Search, ct);
        var projected = items.Select(Project).ToList();
        return new PagedResult<EntityLookupRow>(projected, totalCount, request.Page, request.PageSize);
    }

    public async Task<EntityLookupRow?> ResolveAsync(
        string entityTypeKey, Guid entityId, EntityLookupScope scope, CancellationToken ct)
    {
        if (!string.Equals(entityTypeKey, PartyOrganizationKey, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var organization = await organizations.GetLookupByIdAsync(entityId, ct);
        return organization is null ? null : Project(organization);
    }

    private static EntityLookupRow Project(PartyOrganization organization) => new(
        new EntityLookupItem(
            organization.Id,
            string.IsNullOrWhiteSpace(organization.LegalName) ? UnnamedOrganization : organization.LegalName,
            Secondary: null,
            IsActive: organization.IsActive),
        organization.TenantId);
}
