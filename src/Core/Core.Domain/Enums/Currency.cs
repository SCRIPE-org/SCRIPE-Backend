namespace Core.Domain.Enums;

/// <summary>
/// Supported currencies for subscription pricing.
/// Covers major world currencies + Middle East/Gulf region.
/// </summary>
public enum Currency
{
    /// <summary>US Dollar (base/reference currency)</summary>
    USD = 1,

    /// <summary>Euro</summary>
    EUR = 2,

    /// <summary>Egyptian Pound</summary>
    EGP = 3,

    /// <summary>Saudi Riyal</summary>
    SAR = 4,

    /// <summary>UAE Dirham</summary>
    AED = 5,

    /// <summary>British Pound Sterling</summary>
    GBP = 6,

    /// <summary>Japanese Yen</summary>
    JPY = 7,

    /// <summary>Chinese Yuan</summary>
    CNY = 8,

    /// <summary>Turkish Lira</summary>
    TRY = 9,

    /// <summary>Indian Rupee</summary>
    INR = 10,

    /// <summary>Brazilian Real</summary>
    BRL = 11,

    /// <summary>Kuwaiti Dinar</summary>
    KWD = 12,

    /// <summary>Qatari Riyal</summary>
    QAR = 13,

    /// <summary>Bahraini Dinar</summary>
    BHD = 14,

    /// <summary>Omani Rial</summary>
    OMR = 15,
}
