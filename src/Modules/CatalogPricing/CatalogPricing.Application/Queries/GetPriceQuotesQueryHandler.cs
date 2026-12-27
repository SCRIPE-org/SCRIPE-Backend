using AstraFlow.Mediator;
using CatalogPricing.Application.Authorization;
using CatalogPricing.Application.DTOs;
using CatalogPricing.Domain.Entities;
using CatalogPricing.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Microsoft.Extensions.DependencyInjection;

namespace CatalogPricing.Application.Queries;

/// <summary>
/// Lists price quotes within caller operational scope (SQL-pushed filtering) and resolves
/// individual quote breakdown details safely.
/// </summary>
public sealed class GetPriceQuotesQueryHandler
    : IRequestHandler<GetPriceQuotesQuery, Result<PagedResult<PriceQuoteResponse>>>
{
    private const string Permission = "catalog-pricing.calculate-quote.view";
    private readonly IPriceQuoteRepository _quotes;
    private readonly CatalogPricingOperationalScopeGuard _scope;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _ids;
    private readonly ILocalizer _l;
    private readonly ISchedulableResourceReader? _resources;

    [ActivatorUtilitiesConstructor]
    public GetPriceQuotesQueryHandler(
        IPriceQuoteRepository quotes,
        CatalogPricingOperationalScopeGuard scope,
        ICurrentUser currentUser,
        IIdEncryptionService ids,
        ILocalizer localizer,
        ISchedulableResourceReader? resources = null
    )
    {
        _quotes = quotes;
        _scope = scope;
        _currentUser = currentUser;
        _ids = ids;
        _l = localizer;
        _resources = resources;
    }

    public async Task<Result<PagedResult<PriceQuoteResponse>>> Handle(
        GetPriceQuotesQuery request,
        CancellationToken ct
    )
    {
        var tenantId = _currentUser.EffectiveTenantId ?? _currentUser.TenantId;
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty)
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, _l["pricing.tenantRequired"]);
        if (!_currentUser.HasPermission(Permission))
            return Error.Forbidden(ErrorCodes.Forbidden, _l["pricing.permissionDenied"]);

        PriceQuoteStatus? statusFilter = null;
        if (!string.IsNullOrWhiteSpace(request.Status))
        {
            if (
                !Enum.TryParse<PriceQuoteStatus>(
                    request.Status.Trim(),
                    ignoreCase: true,
                    out var parsedStatus
                )
            )
                return Error.Validation(ErrorCodes.InvalidFormat, _l["pricing.quoteInputInvalid"]);
            statusFilter = parsedStatus;
        }

        Guid? branchFilterId = null;
        if (request.BranchId is not null)
        {
            branchFilterId = _ids.TryDecrypt(request.BranchId);
            if (!branchFilterId.HasValue || branchFilterId.Value == Guid.Empty)
                return Error.Validation(ErrorCodes.InvalidFormat, _l["pricing.quoteInputInvalid"]);

            var branchAccess = await _scope.EnsureCanAccessScopeAsync(
                tenantId.Value,
                branchFilterId,
                null,
                null,
                ct: ct
            );
            if (!branchAccess.IsSuccess)
                return branchAccess.Error;
        }

        var candidates = await _quotes.GetScopeCandidatesAsync(statusFilter, branchFilterId, ct);
        var profilePairs = new List<(Guid ProfileId, Guid ResourceId)>();
        foreach (var c in candidates)
        {
            var profileId = c.FacilityResourceProfileId ?? Guid.Empty;
            var resId = c.SchedulableResourceId ?? Guid.Empty;
            if (profileId == Guid.Empty && resId == Guid.Empty)
                continue;

            if (profileId == Guid.Empty && resId != Guid.Empty && _resources is not null)
            {
                var res = await _resources.GetByIdAsync(tenantId.Value, resId, ct);
                if (res.IsSuccess)
                    profileId = res.Value.FacilityResourceProfileId;
            }

            if (profileId != Guid.Empty)
                profilePairs.Add((profileId, resId));
        }

        var scopeFilter = await _scope.ResolveAccessibleScopeAsync(
            tenantId.Value,
            candidates.Where(c => c.BranchId.HasValue).Select(c => c.BranchId!.Value).ToArray(),
            candidates
                .Where(c => c.DepartmentId.HasValue)
                .Select(c => c.DepartmentId!.Value)
                .ToArray(),
            candidates.Where(c => c.SiteId.HasValue).Select(c => c.SiteId!.Value).ToArray(),
            profilePairs,
            ct
        );

        var (items, totalCount) = await _quotes.GetScopedPagedAsync(
            statusFilter,
            branchFilterId,
            scopeFilter.IsTenantWide,
            scopeFilter.AllowedBranchIds.ToArray(),
            scopeFilter.AllowedDepartmentIds.ToArray(),
            scopeFilter.AllowedSiteIds.ToArray(),
            scopeFilter.AllowedProfileIds.ToArray(),
            scopeFilter.AllowedResourceIds.ToArray(),
            request.Page,
            request.PageSize,
            ct
        );

        var mapped = items.Select(q => MapToResponse(q, [], _ids)).ToList();

        return new PagedResult<PriceQuoteResponse>(
            mapped,
            totalCount,
            request.Page,
            request.PageSize
        );
    }

    internal static PriceQuoteResponse MapToResponse(
        PriceQuote quote,
        IReadOnlyList<PriceQuoteLine> lines,
        IIdEncryptionService ids
    ) =>
        new(
            ids.Encrypt(quote.Id),
            quote.QuoteNumber,
            ids.Encrypt(quote.OfferingId),
            quote.SchedulableResourceId.HasValue
                ? ids.Encrypt(quote.SchedulableResourceId.Value)
                : null,
            ids.Encrypt(quote.ContactId),
            quote.Quantity,
            quote.RequestedStartUtc,
            quote.RequestedEndUtc,
            quote.CurrencyCode,
            quote.SubtotalAmount,
            quote.DiscountAmount,
            quote.TaxAmount,
            quote.RoundingAdjustment,
            quote.GrandTotal,
            quote.Status,
            quote.ExpiresAtUtc,
            lines
                .Select(l => new PriceQuoteLineResponse(
                    l.Description,
                    l.LineType,
                    l.Amount,
                    l.SortOrder
                ))
                .ToArray(),
            [],
            WasIdempotentReplay: false,
            quote.BranchId.HasValue ? ids.Encrypt(quote.BranchId.Value) : null,
            quote.SiteId.HasValue ? ids.Encrypt(quote.SiteId.Value) : null,
            quote.DepartmentId.HasValue ? ids.Encrypt(quote.DepartmentId.Value) : null,
            quote.SourceEntityTypeKey,
            quote.SourceEntityId.HasValue ? ids.Encrypt(quote.SourceEntityId.Value) : null
        );
}

/// <summary>Reads a single quote and its breakdown lines within operational scope.</summary>
public sealed class GetPriceQuoteByIdQueryHandler
    : IRequestHandler<GetPriceQuoteByIdQuery, Result<PriceQuoteResponse>>
{
    private const string Permission = "catalog-pricing.calculate-quote.view";
    private readonly IPriceQuoteRepository _quotes;
    private readonly IPriceQuoteLineRepository _quoteLines;
    private readonly CatalogPricingOperationalScopeGuard _scope;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _ids;
    private readonly ILocalizer _l;
    private readonly ISchedulableResourceReader? _resources;

    [ActivatorUtilitiesConstructor]
    public GetPriceQuoteByIdQueryHandler(
        IPriceQuoteRepository quotes,
        IPriceQuoteLineRepository quoteLines,
        CatalogPricingOperationalScopeGuard scope,
        ICurrentUser currentUser,
        IIdEncryptionService ids,
        ILocalizer localizer,
        ISchedulableResourceReader? resources = null
    )
    {
        _quotes = quotes;
        _quoteLines = quoteLines;
        _scope = scope;
        _currentUser = currentUser;
        _ids = ids;
        _l = localizer;
        _resources = resources;
    }

    public async Task<Result<PriceQuoteResponse>> Handle(
        GetPriceQuoteByIdQuery request,
        CancellationToken ct
    )
    {
        var tenantId = _currentUser.EffectiveTenantId ?? _currentUser.TenantId;
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty)
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, _l["pricing.tenantRequired"]);
        if (!_currentUser.HasPermission(Permission))
            return Error.Forbidden(ErrorCodes.Forbidden, _l["pricing.permissionDenied"]);

        var quoteId = _ids.TryDecrypt(request.PriceQuoteId);
        if (!quoteId.HasValue || quoteId.Value == Guid.Empty)
            return Error.NotFound(ErrorCodes.NotFound, _l["pricing.quoteUnavailableForSnapshot"]);

        var quote = await _quotes.GetByIdAsync(quoteId.Value, ct);
        if (quote is null || quote.IsDeleted || quote.TenantId != tenantId.Value)
            return Error.NotFound(ErrorCodes.NotFound, _l["pricing.quoteUnavailableForSnapshot"]);

        var profileId = quote.FacilityResourceProfileId;
        if (!profileId.HasValue && quote.SchedulableResourceId.HasValue && _resources is not null)
        {
            var res = await _resources.GetByIdAsync(
                tenantId.Value,
                quote.SchedulableResourceId.Value,
                ct
            );
            if (res.IsSuccess)
                profileId = res.Value.FacilityResourceProfileId;
        }

        var scopeCheck = await _scope.EnsureCanAccessScopeAsync(
            tenantId.Value,
            quote.BranchId,
            quote.SiteId,
            quote.DepartmentId,
            profileId,
            quote.SchedulableResourceId,
            ct
        );
        if (!scopeCheck.IsSuccess)
            return scopeCheck.Error;

        var lines = await _quoteLines.GetByQuoteIdAsync(quote.Id, ct);
        return GetPriceQuotesQueryHandler.MapToResponse(quote, lines, _ids);
    }
}
