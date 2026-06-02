using Core.Domain.Enums;

namespace Core.Application.Abstractions;

/// <summary>
/// Service for real-time currency exchange rate conversion.
/// Implementation fetches live rates from external APIs with caching.
/// </summary>
public interface ICurrencyExchangeService
{
    /// <summary>
    /// Get the current exchange rate between two currencies.
    /// </summary>
    /// <param name="from">Source currency</param>
    /// <param name="toCurrency">Target currency</param>
    /// <returns>Exchange rate (multiply by this to convert)</returns>
    Task<decimal> GetExchangeRateAsync(Currency from, Currency toCurrency);

    /// <summary>
    /// Convert an amount from one currency to another.
    /// </summary>
    /// <param name="amount">Amount to convert</param>
    /// <param name="from">Source currency</param>
    /// <param name="toCurrency">Target currency</param>
    /// <returns>Converted amount (rounded to 2 decimal places)</returns>
    Task<decimal> ConvertAsync(decimal amount, Currency from, Currency toCurrency);

    /// <summary>
    /// Get all exchange rates for a base currency.
    /// </summary>
    /// <param name="baseCurrency">Base currency</param>
    /// <returns>Dictionary of currency to rate</returns>
    Task<Dictionary<Currency, decimal>> GetAllRatesAsync(Currency baseCurrency);

    /// <summary>
    /// Get the timestamp of the last rate update.
    /// </summary>
    Task<DateTime?> GetLastUpdateTimeAsync();

    /// <summary>
    /// Force refresh exchange rates from external API.
    /// </summary>
    Task RefreshRatesAsync();
}
