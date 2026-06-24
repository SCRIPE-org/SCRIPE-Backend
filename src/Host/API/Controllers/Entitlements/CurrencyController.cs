using Entitlements.Application.Queries.Pricing.GetExchangeRates;
using Asp.Versioning;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Domain.Enums;
using Core.Infrastructure.Architecture;

using AstraFlow.Mediator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

using Core.Application.Common;
namespace API.Controllers;

/// <summary>
/// Currency exchange rate endpoints — provides live rates for multi-currency pricing.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[BelongsToModule("Entitlements")]
[Authorize]
[AdminOnly]
[EnableRateLimiting("per-user")]
public class CurrencyController : ControllerBase
{
    private readonly ISender _mediator;

    public CurrencyController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>Get all exchange rates relative to a base currency.</summary>
    [HttpGet("rates")]
    [ProducesResponseType(typeof(Dictionary<string, decimal>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetRates(
        [FromQuery] Currency baseCurrency = Currency.USD,
        CancellationToken ct = default
    )
    {
        var query = new GetExchangeRatesQuery(baseCurrency);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess
            ? Ok(result.Value)
            : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>Get the last time exchange rates were updated.</summary>
    [HttpGet("rates/last-updated")]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetLastUpdated(CancellationToken ct = default)
    {
        var result = await _mediator.Send(new GetLastExchangeRatesUpdateQuery(), ct);
        return result.IsSuccess
            ? Ok(new { lastUpdated = result.Value })
            : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>Force refresh exchange rates from external API.</summary>
    [HttpPost("rates/refresh")]
    [PermissionRequired("editions.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> RefreshRates(CancellationToken ct = default)
    {
        var result = await _mediator.Send(new RefreshExchangeRatesCommand(), ct);
        return result.IsSuccess
            ? NoContent()
            : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>Get list of all supported currencies.</summary>
    [HttpGet("supported")]
    [ProducesResponseType(typeof(List<SupportedCurrencyResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetSupportedCurrencies(CancellationToken ct = default)
    {
        var result = await _mediator.Send(new GetSupportedCurrenciesQuery(), ct);
        return result.IsSuccess
            ? Ok(result.Value)
            : BadRequest(new { error = result.Error.Message });
    }
}
