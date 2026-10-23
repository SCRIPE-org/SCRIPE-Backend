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
        new("USD", "$",  "US Dollar",        "دولار أمريكي"),
        new("EUR", "€",  "Euro",             "يورو"),
        new("EGP", "£",  "Egyptian Pound",   "جنيه مصري"),
        new("SAR", "﷼",  "Saudi Riyal",      "ريال سعودي"),
        new("AED", "د.إ","UAE Dirham",       "درهم إماراتي"),
        new("GBP", "£",  "British Pound",    "جنيه إسترليني"),
        new("JPY", "¥",  "Japanese Yen",     "ين ياباني"),
        new("CNY", "¥",  "Chinese Yuan",     "يوان صيني"),
        new("TRY", "₺",  "Turkish Lira",     "ليرة تركية"),
        new("INR", "₹",  "Indian Rupee",     "روبية هندية"),
        new("BRL", "R$", "Brazilian Real",   "ريال برازيلي"),
        new("KWD", "د.ك","Kuwaiti Dinar",    "دينار كويتي"),
        new("QAR", "﷼",  "Qatari Riyal",     "ريال قطري"),
        new("BHD", ".د.ب","Bahraini Dinar",  "دينار بحريني"),
        new("OMR", "﷼",  "Omani Rial",       "ريال عُماني"),
    ];

    /// <summary>Returns symbol for a Currency enum value.</summary>
    public static string GetSymbol(Currency currency) =>
        All.FirstOrDefault(c => c.Code == currency.ToString())?.Symbol ?? "$";
}
