using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Helpers;
using Microsoft.Extensions.Options;

namespace Identity.Application.Queries.Signup;

/// <summary>
/// Represents the GetPublicEditionsQueryHandler type.
/// </summary>
public sealed class GetPublicEditionsQueryHandler
    : IRequestHandler<GetPublicEditionsQuery, IReadOnlyList<PublicEditionDto>>
{
    private readonly IPublicEditionProvider _editionProvider;
    private readonly IGeoLocationService _geoLocation;
    private readonly GeoIpOptions _geoOptions;

    /// <summary>
    /// Initializes a new instance of <see cref="GetPublicEditionsQueryHandler"/>.
    /// </summary>
    /// <param name="editionProvider">Provider for retrieving public subscription edition metadata.</param>
    /// <param name="geoLocation">Service for resolving client country and locale from IP addresses.</param>
    /// <param name="geoOptions">Configuration options for GeoIP resolution behavior.</param>
    public GetPublicEditionsQueryHandler(
        IPublicEditionProvider editionProvider,
        IGeoLocationService geoLocation,
        IOptions<GeoIpOptions> geoOptions
    )
    {
        _editionProvider = editionProvider;
        _geoLocation = geoLocation;
        _geoOptions = geoOptions.Value;
    }

    /// <summary>
    /// Handles <see cref="GetPublicEditionsQuery"/> and returns the query output.
    /// </summary>
    /// <param name="request">The query request parameters.</param>
    /// <param name="ct">A token to cancel the asynchronous operation.</param>
    /// <returns>A <see cref="Result{T}"/> containing the query execution result.</returns>
    public async Task<IReadOnlyList<PublicEditionDto>> Handle(
        GetPublicEditionsQuery request,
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

        return await _editionProvider.GetPublicEditionsAsync(
            request.CategoryId,
            currency,
            request.Lang,
            ct
        );
    }
}

