using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Enums;

namespace Finance.Application.Commands;

internal static partial class FinanceHandlerSupport
{
    public static Result<FinanceReferences> ResolveReferences(
        string? reservationId,
        string? priceSnapshotId,
        string? schedulableResourceId,
        string? facilityResourceProfileId,
        IIdEncryptionService ids,
        ILocalizer l
    )
    {
        var reservation = ResolveOptionalId(reservationId, ids, l);
        if (!reservation.IsSuccess)
            return reservation.Error;
        var snapshot = ResolveOptionalId(priceSnapshotId, ids, l);
        if (!snapshot.IsSuccess)
            return snapshot.Error;
        var resource = ResolveOptionalId(schedulableResourceId, ids, l);
        if (!resource.IsSuccess)
            return resource.Error;
        var profile = ResolveOptionalId(facilityResourceProfileId, ids, l);
        if (!profile.IsSuccess)
            return profile.Error;

        return new FinanceReferences(
            reservation.Value,
            snapshot.Value,
            resource.Value,
            profile.Value
        );
    }

    public static async Task<Result<ResolvedScopeMetadata>> ResolveScopeMetadataAsync(
        Guid tenantId,
        OperationalScopeLevel requestedLevel,
        string? encryptedBranchId,
        string? encryptedSiteId,
        string? encryptedDepartmentId,
        Guid? profileId,
        string? sourceEntityTypeKey,
        string? encryptedSourceEntityId,
        IIdEncryptionService ids,
        IEntityTypeRegistry? entityTypes,
        IBranchReader? branches,
        ISiteReader? sites,
        IDepartmentReader? departments,
        ILocalizer l,
        CancellationToken ct
    )
    {
        if (!Enum.IsDefined(requestedLevel))
            return Error.Validation(ErrorCodes.InvalidFormat, l["finance.invalidId"]);

        var branch = ResolveOptionalId(encryptedBranchId, ids, l);
        if (!branch.IsSuccess)
            return branch.Error;
        var site = ResolveOptionalId(encryptedSiteId, ids, l);
        if (!site.IsSuccess)
            return site.Error;
        var department = ResolveOptionalId(encryptedDepartmentId, ids, l);
        if (!department.IsSuccess)
            return department.Error;
        var sourceId = ResolveOptionalId(encryptedSourceEntityId, ids, l);
        if (!sourceId.IsSuccess)
            return sourceId.Error;

        var normalizedKey = NormalizeOptional(sourceEntityTypeKey, 128);
        if (normalizedKey is not null)
        {
            if (entityTypes is null || !entityTypes.IsRegistered(normalizedKey))
                return Error.Validation(
                    ErrorCodes.UnknownEntityType,
                    l["finance.unknownSourceEntityType"]
                );
        }
        else if (sourceId.Value.HasValue)
        {
            return Error.Validation(ErrorCodes.Required, l["finance.unknownSourceEntityType"]);
        }

        var resolvedBranch = branch.Value;
        if (department.Value is { } deptId)
        {
            if (departments is null)
                return Error.NotFound(ErrorCodes.NotFound, l["finance.scopeDepartmentNotFound"]);

            var dept = await departments.GetByIdAsync(tenantId, deptId, ct);
            if (!dept.IsSuccess || dept.Value.BranchId == Guid.Empty)
                return Error.NotFound(ErrorCodes.NotFound, l["finance.scopeDepartmentNotFound"]);

            if (resolvedBranch.HasValue && resolvedBranch.Value != dept.Value.BranchId)
                return Error.Validation(ErrorCodes.InvalidFormat, l["finance.invalidId"]);

            resolvedBranch ??= dept.Value.BranchId;
        }

        if (resolvedBranch is { } brId && branches is not null)
        {
            var bRes = await branches.GetByIdAsync(tenantId, brId, ct);
            if (!bRes.IsSuccess)
                return Error.NotFound(ErrorCodes.NotFound, l["finance.scopeBranchNotFound"]);
        }

        if (site.Value is { } siteId && sites is not null)
        {
            var sRes = await sites.GetByIdAsync(tenantId, siteId, ct);
            if (!sRes.IsSuccess)
                return Error.NotFound(ErrorCodes.NotFound, l["finance.scopeSiteNotFound"]);
        }

        var effectiveLevel = ResolveEffectiveScopeLevel(
            requestedLevel,
            resolvedBranch,
            site.Value,
            department.Value,
            profileId
        );

        return new ResolvedScopeMetadata(
            effectiveLevel,
            resolvedBranch,
            site.Value,
            department.Value,
            normalizedKey,
            sourceId.Value
        );
    }

    public static OperationalScopeLevel ResolveEffectiveScopeLevel(
        OperationalScopeLevel requested,
        Guid? branchId,
        Guid? siteId,
        Guid? departmentId,
        Guid? profileId
    )
    {
        if (requested != OperationalScopeLevel.Tenant)
            return requested;
        if (profileId.HasValue)
            return OperationalScopeLevel.FacilityResource;
        if (departmentId.HasValue)
            return OperationalScopeLevel.Department;
        if (siteId.HasValue)
            return OperationalScopeLevel.Site;
        if (branchId.HasValue)
            return OperationalScopeLevel.Branch;
        return OperationalScopeLevel.Tenant;
    }

    internal sealed record FinanceReferences(
        Guid? ReservationId,
        Guid? PriceSnapshotId,
        Guid? SchedulableResourceId,
        Guid? FacilityResourceProfileId
    );

    internal sealed record ResolvedScopeMetadata(
        OperationalScopeLevel ScopeLevel,
        Guid? BranchId,
        Guid? SiteId,
        Guid? DepartmentId,
        string? SourceEntityTypeKey,
        Guid? SourceEntityId
    );

    internal sealed record DecodedLineAttribution(Guid InvoiceLineId, decimal Amount);
}
