using Core.Domain.Enums;

namespace Core.Application.Helpers;

/// <summary>
/// Metadata for all supported currencies.
/// Used to populate the pricing-context response with display info
/// so the frontend never has to hardcode currency symbols or names.
/// </summary>
public static class CurrencyMeta
{
    /// <summary>
    /// Represents the SupportedCurrencyInfo type.
    /// </summary>
    public record SupportedCurrencyInfo(
        string Code,
        string Symbol,
        string NameEn,
        string NameAr
    );

    public static readonly IReadOnlyList<SupportedCurrencyInfo> All =
    [
        new("USD", "$",  "US Dollar",        "Ø¯ÙˆÙ„Ø§Ø± Ø£Ù…Ø±ÙŠÙƒÙŠ"),
        new("EUR", "â‚¬",  "Euro",             "ÙŠÙˆØ±Ùˆ"),
        new("EGP", "Â£",  "Egyptian Pound",   "Ø¬Ù†ÙŠÙ‡ Ù…ØµØ±ÙŠ"),
        new("SAR", "ï·¼",  "Saudi Riyal",      "Ø±ÙŠØ§Ù„ Ø³Ø¹ÙˆØ¯ÙŠ"),
        new("AED", "Ø¯.Ø¥","UAE Dirham",       "Ø¯Ø±Ù‡Ù… Ø¥Ù…Ø§Ø±Ø§ØªÙŠ"),
        new("GBP", "Â£",  "British Pound",    "Ø¬Ù†ÙŠÙ‡ Ø¥Ø³ØªØ±Ù„ÙŠÙ†ÙŠ"),
        new("JPY", "Â¥",  "Japanese Yen",     "ÙŠÙ† ÙŠØ§Ø¨Ø§Ù†ÙŠ"),
        new("CNY", "Â¥",  "Chinese Yuan",     "ÙŠÙˆØ§Ù† ØµÙŠÙ†ÙŠ"),
        new("TRY", "â‚º",  "Turkish Lira",     "Ù„ÙŠØ±Ø© ØªØ±ÙƒÙŠØ©"),
        new("INR", "â‚¹",  "Indian Rupee",     "Ø±ÙˆØ¨ÙŠØ© Ù‡Ù†Ø¯ÙŠØ©"),
        new("BRL", "R$", "Brazilian Real",   "Ø±ÙŠØ§Ù„ Ø¨Ø±Ø§Ø²ÙŠÙ„ÙŠ"),
        new("KWD", "Ø¯.Ùƒ","Kuwaiti Dinar",    "Ø¯ÙŠÙ†Ø§Ø± ÙƒÙˆÙŠØªÙŠ"),
        new("QAR", "ï·¼",  "Qatari Riyal",     "Ø±ÙŠØ§Ù„ Ù‚Ø·Ø±ÙŠ"),
        new("BHD", ".Ø¯.Ø¨","Bahraini Dinar",  "Ø¯ÙŠÙ†Ø§Ø± Ø¨Ø­Ø±ÙŠÙ†ÙŠ"),
        new("OMR", "ï·¼",  "Omani Rial",       "Ø±ÙŠØ§Ù„ Ø¹ÙÙ…Ø§Ù†ÙŠ"),
    ];

    /// <summary>Returns symbol for a Currency enum value.</summary>
    public static string GetSymbol(Currency currency) =>
        All.FirstOrDefault(c => c.Code == currency.ToString())?.Symbol ?? "$";
}
