using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Helpers;
using Core.Domain.Enums;
using Identity.Application.DTOs.Auth;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Identity.Application.Commands.Signup;

/// <summary>
/// Handles GetPricingContextQuery — resolves the pricing context (visitor's country code,
/// recommended currency, and exchange rates) to serve localized plan selection.
/// </summary>
public sealed class GetPricingContextQueryHandler
    : IRequestHandler<GetPricingContextQuery, PricingContextResponse>
{
    private readonly ICurrencyExchangeService _exchangeService;
    private readonly IGeoLocationService _geoLocation;
    private readonly GeoIpOptions _geoOptions;
    private readonly ILogger<GetPricingContextQueryHandler> _logger;

    public GetPricingContextQueryHandler(
        ICurrencyExchangeService exchangeService,
        IGeoLocationService geoLocation,
        IOptions<GeoIpOptions> geoOptions,
        ILogger<GetPricingContextQueryHandler> logger
    )
    {
        _exchangeService = exchangeService;
        _geoLocation = geoLocation;
        _geoOptions = geoOptions.Value;
        _logger = logger;
    }

    public async Task<PricingContextResponse> Handle(
        GetPricingContextQuery request,
        CancellationToken ct
    )
    {
        var countryCode = GeoIpApplicationHelper.DetectCountry(
            request.CfCountryHeader,
            request.XCountryCodeHeader,
            request.DebugCountryHeaderOrQuery,
            _geoOptions,
            request.IsCloudflareOriginVerified
        );

        if (string.IsNullOrWhiteSpace(countryCode))
        {
            countryCode = await _geoLocation.GetCountryFromIpAsync(request.IpAddress, ct);
        }

        var detectedCurrency = CountryCurrencyMap.Resolve(countryCode);

        // Fetch real-time exchange rates from USD → all supported currencies (cached 24h)
        Dictionary<Currency, decimal> ratesFromUsd;
        try
        {
            ratesFromUsd = await _exchangeService.GetAllRatesAsync(Currency.USD);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "Failed to fetch exchange rates for pricing-context; using 1:1 fallback"
            );
            ratesFromUsd = [];
        }

        var supportedCurrencies = CurrencyMeta
            .All.Select(c =>
            {
                var currencyEnum = Enum.TryParse<Currency>(c.Code, out var e) ? e : Currency.USD;
                var rateFromUsd = ratesFromUsd.TryGetValue(currencyEnum, out var r) ? r : 1m;
                return new SupportedCurrencyDto(
                    Code: c.Code,
                    Symbol: c.Symbol,
                    NameEn: c.NameEn,
                    NameAr: c.NameAr,
                    RateFromUsd: rateFromUsd
                );
            })
            .ToList();

        return new PricingContextResponse(
            DetectedCountry: countryCode,
            RecommendedCurrency: detectedCurrency.ToString(),
            SupportedCurrencies: supportedCurrencies
        );
    }
}
