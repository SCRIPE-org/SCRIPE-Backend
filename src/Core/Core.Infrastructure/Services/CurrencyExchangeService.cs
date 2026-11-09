using System.Text.Json;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Domain.Enums;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;

namespace Core.Infrastructure.Services;

/// <summary>
/// Real-time currency exchange service using ExchangeRate-API (free, no API key required).
/// https://open.er-api.com/ — Supports 160+ currencies including EGP, SAR, AED.
/// Updates daily with real market rates. Caches until next API update time.
/// Falls back toCurrency hardcoded rates if API is completely unreachable.
/// </summary>
public class CurrencyExchangeService : ICurrencyExchangeService
{
    private readonly HttpClient _httpClient;
    private readonly IMemoryCache _cache;
    private readonly ILogger<CurrencyExchangeService> _logger;

    private const string ExchangeRateApi = "https://open.er-api.com/v6/latest";
    private const string CacheKeyRatesPrefix = "currency_exchange_rates_";
    private const string CacheKeyTimestamp = "currency_exchange_timestamp";
    private static readonly TimeSpan DefaultCacheDuration = TimeSpan.FromHours(24);

    // Fallback rates (USD as base) — used ONLY if API is completely down
    private static readonly Dictionary<string, decimal> FallbackRates = new()
    {
        { "USD", 1.0m },
        { "EUR", 0.92m },
        { "EGP", 50.85m },
        { "SAR", 3.75m },
        { "AED", 3.6725m },
        { "GBP", 0.79m },
        { "JPY", 149.50m },
        { "CNY", 7.25m },
        { "TRY", 32.50m },
        { "INR", 83.50m },
        { "BRL", 5.05m },
        { "KWD", 0.308m },
        { "QAR", 3.64m },
        { "BHD", 0.376m },
        { "OMR", 0.385m },
    };

    public CurrencyExchangeService(
        HttpClient httpClient,
        IMemoryCache cache,
        ILogger<CurrencyExchangeService> logger
    )
    {
        _httpClient = httpClient;
        _cache = cache;
        _logger = logger;
    }

    public async Task<decimal> GetExchangeRateAsync(Currency from, Currency toCurrency)
    {
        if (from == toCurrency)
            return 1.0m;

        var rates = await GetAllRatesAsync(from);
        return rates.TryGetValue(toCurrency, out var rate) ? rate : 1.0m;
    }

    public async Task<decimal> ConvertAsync(decimal amount, Currency from, Currency toCurrency)
    {
        if (amount == 0 || from == toCurrency)
            return amount;

        var rate = await GetExchangeRateAsync(from, toCurrency);
        return Math.Round(amount * rate, 2);
    }

    public async Task<Dictionary<Currency, decimal>> GetAllRatesAsync(Currency baseCurrency)
    {
        var cacheKey = $"{CacheKeyRatesPrefix}{baseCurrency}";

        if (
            _cache.TryGetValue(cacheKey, out Dictionary<Currency, decimal>? cachedRates)
            && cachedRates != null
        )
            return cachedRates;

        var (rates, cacheDuration) = await FetchRatesFromApiAsync(baseCurrency);

        _cache.Set(cacheKey, rates, cacheDuration);
        _cache.Set(CacheKeyTimestamp, DateTime.UtcNow, cacheDuration);

        return rates;
    }

    public Task<DateTime?> GetLastUpdateTimeAsync()
    {
        if (_cache.TryGetValue(CacheKeyTimestamp, out DateTime timestamp))
            return Task.FromResult<DateTime?>(timestamp);

        return Task.FromResult<DateTime?>(null);
    }

    public async Task RefreshRatesAsync()
    {
        // Clear cache for all currencies
        foreach (Currency currency in Enum.GetValues<Currency>())
        {
            _cache.Remove($"{CacheKeyRatesPrefix}{currency}");
        }

        // Pre-fetch USD rates (most common base)
        await GetAllRatesAsync(Currency.USD);

        _logger.LogInformation("Currency exchange rates refreshed at {Time}", DateTime.UtcNow);
    }

    private async Task<(
        Dictionary<Currency, decimal> Rates,
        TimeSpan CacheDuration
    )> FetchRatesFromApiAsync(Currency baseCurrency)
    {
        var baseCurrencyCode = GetCurrencyCode(baseCurrency);
        var cacheDuration = DefaultCacheDuration;

        try
        {
            var url = $"{ExchangeRateApi}/{baseCurrencyCode}";

            _logger.LogDebug("Fetching exchange rates from ExchangeRate-API: {Url}", url);

            var response = await _httpClient.GetAsync(url);

            if (response.IsSuccessStatusCode)
            {
                var json = await response.Content.ReadAsStringAsync();
                var data = JsonSerializer.Deserialize<ExchangeRateApiResponse>(
                    json,
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true }
                );

                if (data?.Result == "success" && data.Rates != null)
                {
                    var result = new Dictionary<Currency, decimal>();

                    foreach (var (currencyCode, rate) in data.Rates)
                    {
                        var currency = ParseCurrencyCode(currencyCode);
                        if (currency.HasValue)
                            result[currency.Value] = rate;
                    }

                    // Ensure base currency rate is 1.0
                    result[baseCurrency] = 1.0m;

                    // Smart cache duration: until API's next update + 5 min buffer
                    if (data.TimeNextUpdateUnix.HasValue)
                    {
                        var nextUpdate = DateTimeOffset
                            .FromUnixTimeSeconds(data.TimeNextUpdateUnix.Value)
                            .UtcDateTime;
                        var timeUntilNextUpdate = nextUpdate - DateTime.UtcNow;
                        if (timeUntilNextUpdate > TimeSpan.Zero)
                        {
                            cacheDuration = timeUntilNextUpdate + TimeSpan.FromMinutes(5);
                            _logger.LogInformation(
                                "Next rate update at {NextUpdate} UTC. Caching for {Hours:F1} hours",
                                nextUpdate,
                                cacheDuration.TotalHours
                            );
                        }
                    }

                    _logger.LogInformation(
                        "Successfully fetched {Count} exchange rates for base {Base}",
                        result.Count,
                        baseCurrencyCode
                    );

                    return (result, cacheDuration);
                }

                _logger.LogWarning(
                    "ExchangeRate-API returned error result: {Result}",
                    data?.Result ?? "null"
                );
            }
            else
            {
                _logger.LogWarning("ExchangeRate-API returned {StatusCode}", response.StatusCode);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                "Failed to fetch exchange rates from ExchangeRate-API ({Reason}). Using fallback rates.",
                ex.Message
            );
        }

        // Fallback: hardcoded rates
        return (GetFallbackRates(baseCurrency), cacheDuration);
    }

    private static Dictionary<Currency, decimal> GetFallbackRates(Currency baseCurrency)
    {
        var result = new Dictionary<Currency, decimal>();
        var baseCurrencyCode = GetCurrencyCode(baseCurrency);

        if (!FallbackRates.TryGetValue(baseCurrencyCode, out var baseRate))
            baseRate = 1.0m;

        foreach (Currency currency in Enum.GetValues<Currency>())
        {
            var currencyCode = GetCurrencyCode(currency);
            if (FallbackRates.TryGetValue(currencyCode, out var rate))
                result[currency] = Math.Round(rate / baseRate, 6);
            else
                result[currency] = 1.0m;
        }

        return result;
    }

    private static string GetCurrencyCode(Currency currency) =>
        currency switch
        {
            Currency.USD => "USD",
            Currency.EUR => "EUR",
            Currency.EGP => "EGP",
            Currency.SAR => "SAR",
            Currency.AED => "AED",
            Currency.GBP => "GBP",
            Currency.JPY => "JPY",
            Currency.CNY => "CNY",
            Currency.TRY => "TRY",
            Currency.INR => "INR",
            Currency.BRL => "BRL",
            Currency.KWD => "KWD",
            Currency.QAR => "QAR",
            Currency.BHD => "BHD",
            Currency.OMR => "OMR",
            _ => "USD",
        };

    private static Currency? ParseCurrencyCode(string code) =>
        code.ToUpperInvariant() switch
        {
            "USD" => Currency.USD,
            "EUR" => Currency.EUR,
            "EGP" => Currency.EGP,
            "SAR" => Currency.SAR,
            "AED" => Currency.AED,
            "GBP" => Currency.GBP,
            "JPY" => Currency.JPY,
            "CNY" => Currency.CNY,
            "TRY" => Currency.TRY,
            "INR" => Currency.INR,
            "BRL" => Currency.BRL,
            "KWD" => Currency.KWD,
            "QAR" => Currency.QAR,
            "BHD" => Currency.BHD,
            "OMR" => Currency.OMR,
            _ => null,
        };

    // ── API Response Model ──

    private class ExchangeRateApiResponse
    {
        [System.Text.Json.Serialization.JsonPropertyName("result")]
        public string? Result { get; set; }

        [System.Text.Json.Serialization.JsonPropertyName("time_last_update_unix")]
        public long? TimeLastUpdateUnix { get; set; }

        [System.Text.Json.Serialization.JsonPropertyName("time_last_update_utc")]
        public string? TimeLastUpdateUtc { get; set; }

        [System.Text.Json.Serialization.JsonPropertyName("time_next_update_unix")]
        public long? TimeNextUpdateUnix { get; set; }

        [System.Text.Json.Serialization.JsonPropertyName("time_next_update_utc")]
        public string? TimeNextUpdateUtc { get; set; }

        [System.Text.Json.Serialization.JsonPropertyName("base_code")]
        public string? BaseCode { get; set; }

        [System.Text.Json.Serialization.JsonPropertyName("rates")]
        public Dictionary<string, decimal>? Rates { get; set; }
    }
}
