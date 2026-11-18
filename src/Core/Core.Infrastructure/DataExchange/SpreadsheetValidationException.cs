namespace Core.Infrastructure.DataExchange;

/// <summary>
/// Exception thrown when uploaded spreadsheet structure, signature, XML safety,
/// encoding, or bounded size/row policies fail OWASP or parser validation.
/// </summary>
public sealed class SpreadsheetValidationException(string message, Exception? innerException = null)
    : InvalidOperationException(message, innerException);
