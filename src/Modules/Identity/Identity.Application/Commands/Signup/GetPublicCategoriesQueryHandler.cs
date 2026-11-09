using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Helpers;
using Microsoft.Extensions.Options;

namespace Identity.Application.Commands.Signup;

/// <summary>
/// Represents the GetPublicCategoriesQueryHandler type.
/// </summary>
public sealed class GetPublicCategoriesQueryHandler
    : IRequestHandler<GetPublicCategoriesQuery, IReadOnlyList<PublicCategoryDto>>
{
    private readonly IPublicEditionProvider _editionProvider;
    private readonly IGeoLocationService _geoLocation;
    private readonly GeoIpOptions _geoOptions;

    public GetPublicCategoriesQueryHandler(
        IPublicEditionProvider editionProvider,
        IGeoLocationService geoLocation,
        IOptions<GeoIpOptions> geoOptions
    )
    {
        _editionProvider = editionProvider;
        _geoLocation = geoLocation;
        _geoOptions = geoOptions.Value;
    }

    public async Task<IReadOnlyList<PublicCategoryDto>> Handle(
        GetPublicCategoriesQuery request,
        CancellationToken ct
    )
    {
        var currency = request.Currency;
        if (string.IsNullOrEmpty(currency))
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

            currency = CountryCurrencyMap.Resolve(countryCode).ToString();
        }

        return await _editionProvider.GetPublicCategoriesAsync(currency, request.Lang, ct);
    }
}
