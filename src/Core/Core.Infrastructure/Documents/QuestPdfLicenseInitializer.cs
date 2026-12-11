using Microsoft.Extensions.Configuration;
using QuestPDF.Infrastructure;

namespace Core.Infrastructure.Documents;

/// <summary>
/// Centralizes QuestPDF license configuration from <see cref="IConfiguration"/> (<c>QuestPDF:LicenseType</c>)
/// so all document renderers across SCRIPE initialize QuestPDF once with a single authoritative policy.
/// </summary>
public static class QuestPdfLicenseInitializer
{
    public const string ConfigurationKey = "QuestPDF:LicenseType";

    private static readonly Lock SyncLock = new();
    private static volatile bool _configuredFromHost;

    /// <summary>
    /// Resolves the <see cref="LicenseType"/> from <c>QuestPDF:LicenseType</c>, defaulting to
    /// <see cref="LicenseType.Community"/> when omitted.
    /// </summary>
    public static LicenseType ResolveLicenseType(IConfiguration? configuration)
    {
        var raw = configuration?[ConfigurationKey]?.Trim();
        if (string.IsNullOrEmpty(raw))
        {
            return LicenseType.Community;
        }

        if (
            Enum.TryParse<LicenseType>(raw, ignoreCase: true, out var parsed)
            && Enum.IsDefined(parsed)
        )
        {
            return parsed;
        }

        throw new InvalidOperationException(
            $"Unsupported '{ConfigurationKey}' value '{raw}'. Supported values: {string.Join(", ", Enum.GetNames<LicenseType>())}."
        );
    }

    /// <summary>
    /// Configures <see cref="QuestPDF.Settings.License"/> once at startup (or updates it when an explicit
    /// <see cref="IConfiguration"/> is supplied for the first time) and returns the applied license type.
    /// </summary>
    public static LicenseType Configure(IConfiguration? configuration = null)
    {
        lock (SyncLock)
        {
            if (configuration is not null)
            {
                var resolved = ResolveLicenseType(configuration);
                QuestPDF.Settings.License = resolved;
                _configuredFromHost = true;
                return resolved;
            }

            if (!_configuredFromHost && QuestPDF.Settings.License is null)
            {
                QuestPDF.Settings.License = LicenseType.Community;
            }

            return QuestPDF.Settings.License ?? LicenseType.Community;
        }
    }

    /// <summary>
    /// Resets the host-configuration latch for isolated unit tests.
    /// </summary>
    internal static void ResetForTests()
    {
        lock (SyncLock)
        {
            _configuredFromHost = false;
            QuestPDF.Settings.License = null;
        }
    }
}
