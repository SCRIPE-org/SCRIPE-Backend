using AstraFlow.Mediator;
using CatalogPricing.Application.DTOs;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;
using FluentValidation;

namespace CatalogPricing.Application.Commands;

/// <summary>
/// Creates a purchasable offering (and optionally its underlying catalog item and initial
/// published price book entry) inside the caller's authorized operational scope.
/// </summary>
public sealed record CreateOfferingCommand(
    string? CatalogItemId,
    string Name,
    string? Description,
    string DefaultCurrencyCode,
    string PricingUnit,
    string? BranchId = null,
    string? SiteId = null,
    string? DepartmentId = null,
    string? TaxCategoryId = null,
    decimal? InitialUnitPrice = null,
    string IdempotencyKey = ""
) : ICommand<OfferingResponse>, IRequireFeature, IInvalidatesCache, IIdempotentCommand
{
    public string IdempotencyKey { get; init; } =
        IdempotencyContext.ResolveAmbientKeyOrEmpty(IdempotencyKey);
    public string RequiredFeatureName => "CatalogPricing.Enabled";
    public string[] CachePrefixesToInvalidate => ["CatalogPricing:", "PriceQuotes:"];
}

public sealed class CreateOfferingCommandValidator : AbstractValidator<CreateOfferingCommand>
{
    public CreateOfferingCommandValidator()
    {
        RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
        RuleFor(v => v.DefaultCurrencyCode).NotEmpty().Length(3);
        RuleFor(v => v.PricingUnit).NotEmpty();
    }
}

/// <summary>
/// Publishes a draft offering so it becomes selectable for quote calculation and checkout.
/// </summary>
public sealed record PublishOfferingCommand(string OfferingId, string IdempotencyKey = "")
    : ICommand<OfferingResponse>,
        IRequireFeature,
        IInvalidatesCache,
        IIdempotentCommand
{
    public string IdempotencyKey { get; init; } =
        IdempotencyContext.ResolveAmbientKeyOrEmpty(IdempotencyKey);
    public string RequiredFeatureName => "CatalogPricing.Enabled";
    public string[] CachePrefixesToInvalidate => ["CatalogPricing:", "PriceQuotes:"];
}

public sealed class PublishOfferingCommandValidator : AbstractValidator<PublishOfferingCommand>
{
    public PublishOfferingCommandValidator()
    {
        RuleFor(v => v.OfferingId).NotEmpty();
    }
}
