using System.Net;
using System.Text;
using System.Text.Json;
using Core.Application.Abstractions.Connections;
using Core.Application.Features.Webhooks;
using Microsoft.Extensions.Logging;

namespace Core.Application.Services.Connections;

/// <summary>
/// Enforces CON-DEC-07 defense-in-depth connector egress validation, outbound metadata
/// minimization/redaction, and untrusted JSON payload inspection.
/// </summary>
public sealed partial class ConnectorEgressPolicy : IConnectorEgressPolicy
{
    private const int DefaultMaxJsonDepth = 32;
    private static readonly IPAddress MetadataIpv4Address = IPAddress.Parse("169.254.169.254");
    private static readonly IPAddress AlibabaMetadataIpv4Address = IPAddress.Parse("100.100.100.200");
    private static readonly IPAddress MetadataIpv6Address = IPAddress.Parse("fd00:ec2::254");

    private static readonly string[] SensitiveKeyFragments =
    [
        "secret",
        "token",
        "password",
        "authorization",
        "apikey",
        "privatekey",
        "signature",
        "cookie",
        "credential",
    ];

    private static readonly string[] EmbeddedSecretTokenPrefixes =
    [
        "sk_live_",
        "sk_test_",
        "sc_live_",
        "sc_stage_",
        "sc_dev_",
        "sc_test_",
        "rk_live_",
        "scr_pat_",
        "whsec_",
        "ghp_",
        "github_pat_",
    ];

    private static readonly string[] SecretValuePrefixes = ["enc:", "bearer "];

    private readonly ILogger<ConnectorEgressPolicy> _logger;
    private readonly Func<string, CancellationToken, Task<IPAddress[]>> _dnsResolver;

    /// <summary>Initializes a new <see cref="ConnectorEgressPolicy"/>.</summary>
    public ConnectorEgressPolicy(
        ILogger<ConnectorEgressPolicy> logger,
        Func<string, CancellationToken, Task<IPAddress[]>>? dnsResolver = null
    )
    {
        ArgumentNullException.ThrowIfNull(logger);
        _logger = logger;
        _dnsResolver = dnsResolver ?? Dns.GetHostAddressesAsync;
    }

    /// <inheritdoc />
    public async Task<ConnectorEgressTargetResult> ValidateEgressUrlAsync(
        string? url,
        ConnectorEgressValidationOptions? options = null,
        CancellationToken ct = default
    )
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return new ConnectorEgressTargetResult(false, null, "Connector.EgressUrlEmpty", null);
        }

        var effectiveOptions = options ?? new ConnectorEgressValidationOptions();
        if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out var parsed))
        {
            return new ConnectorEgressTargetResult(
                false,
                null,
                "Connector.EgressUrlInvalidFormat",
                null
            );
        }

        if (!string.Equals(parsed.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        {
            return new ConnectorEgressTargetResult(
                false,
                null,
                "Connector.EgressHttpsRequired",
                null
            );
        }

        if (!string.IsNullOrEmpty(parsed.UserInfo))
        {
            return new ConnectorEgressTargetResult(
                false,
                null,
                "Connector.EgressUserInfoForbidden",
                null
            );
        }

        var normalizedHost = parsed.IdnHost.Trim().TrimEnd('.');
        var safeHost = $"{parsed.Scheme}://{normalizedHost}";
        if (IsAlwaysBlockedMetadataHost(normalizedHost))
        {
            LogBlockedEgress(_logger, safeHost, "Connector.EgressMetadataBlocked");
            return new ConnectorEgressTargetResult(
                false,
                null,
                "Connector.EgressMetadataBlocked",
                safeHost
            );
        }

        var hostExplicitlyAllowlisted =
            effectiveOptions.AllowPrivateNetworkOverride
            && effectiveOptions.AllowedPrivateHosts is not null
            && effectiveOptions.AllowedPrivateHosts.Any(allowed =>
                string.Equals(
                    allowed.Trim().TrimEnd('.'),
                    normalizedHost,
                    StringComparison.OrdinalIgnoreCase
                )
            );

        if (!hostExplicitlyAllowlisted && !WebhookUrlPolicy.TryValidate(url.Trim(), out _))
        {
            LogBlockedEgress(_logger, safeHost, "Connector.EgressHostRejected");
            return new ConnectorEgressTargetResult(
                false,
                null,
                "Connector.EgressHostRejected",
                safeHost
            );
        }

        IPAddress[] addresses;
        if (IPAddress.TryParse(normalizedHost, out var literalIp))
        {
            addresses = [literalIp];
        }
        else
        {
            try
            {
                addresses = await _dnsResolver(normalizedHost, ct).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                LogBlockedEgress(_logger, safeHost, "Connector.EgressDnsFailed");
                return new ConnectorEgressTargetResult(
                    false,
                    null,
                    "Connector.EgressDnsFailed",
                    safeHost
                );
            }
        }

        if (addresses.Length == 0)
        {
            LogBlockedEgress(_logger, safeHost, "Connector.EgressDnsEmpty");
            return new ConnectorEgressTargetResult(
                false,
                null,
                "Connector.EgressDnsEmpty",
                safeHost
            );
        }

        foreach (var address in addresses)
        {
            if (IsMetadataAddress(address))
            {
                LogBlockedEgress(_logger, safeHost, "Connector.EgressMetadataIpBlocked");
                return new ConnectorEgressTargetResult(
                    false,
                    null,
                    "Connector.EgressMetadataIpBlocked",
                    safeHost
                );
            }

            if (!hostExplicitlyAllowlisted && PrivateNetworkIpPolicy.IsPrivateOrReservedIp(address))
            {
                LogBlockedEgress(_logger, safeHost, "Connector.EgressPrivateNetworkBlocked");
                return new ConnectorEgressTargetResult(
                    false,
                    null,
                    "Connector.EgressPrivateNetworkBlocked",
                    safeHost
                );
            }
        }

        return new ConnectorEgressTargetResult(true, parsed, null, safeHost);
    }

    /// <inheritdoc />
    public IReadOnlyDictionary<string, string?> MinimizeAndRedactOutboundMetadata(
        IReadOnlyDictionary<string, string?> metadata,
        IReadOnlySet<string> allowedFields
    )
    {
        ArgumentNullException.ThrowIfNull(metadata);
        ArgumentNullException.ThrowIfNull(allowedFields);

        var sanitized = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        foreach (var (key, value) in metadata)
        {
            if (string.IsNullOrWhiteSpace(key))
                continue;

            var normalizedKey = key.Trim();
            if (!allowedFields.Contains(normalizedKey, StringComparer.OrdinalIgnoreCase))
                continue;

            if (IsSensitiveKey(normalizedKey) || IsSecretShapedValue(value))
            {
                sanitized[normalizedKey] = "[REDACTED]";
                continue;
            }

            sanitized[normalizedKey] = value;
        }

        return sanitized;
    }

    /// <inheritdoc />
    public ConnectorResponseValidationResult ValidateUntrustedJsonResponse(
        string? rawJson,
        string? expectedExternalAccountId = null,
        string? accountIdPropertyName = null,
        int maxResponseBytes = 1024 * 1024
    )
    {
        if (string.IsNullOrWhiteSpace(rawJson))
        {
            return new ConnectorResponseValidationResult(false, "Connector.ResponseEmpty", 0);
        }

        var byteCount = Encoding.UTF8.GetByteCount(rawJson);
        if (maxResponseBytes <= 0 || byteCount > maxResponseBytes)
        {
            return new ConnectorResponseValidationResult(
                false,
                "Connector.ResponseTooLarge",
                byteCount
            );
        }

        try
        {
            using var doc = JsonDocument.Parse(
                rawJson,
                new JsonDocumentOptions
                {
                    MaxDepth = DefaultMaxJsonDepth,
                    AllowTrailingCommas = false,
                    CommentHandling = JsonCommentHandling.Disallow,
                }
            );

            if (doc.RootElement.ValueKind != JsonValueKind.Object)
            {
                return new ConnectorResponseValidationResult(
                    false,
                    "Connector.ResponseNotJsonObject",
                    byteCount
                );
            }

            if (!string.IsNullOrWhiteSpace(expectedExternalAccountId))
            {
                if (!string.IsNullOrWhiteSpace(accountIdPropertyName))
                {
                    var lookup = ReadAccountClaimProperty(
                        doc.RootElement,
                        accountIdPropertyName.Trim(),
                        out var actual
                    );
                    if (lookup == ClaimLookupStatus.DuplicateKey)
                    {
                        return new ConnectorResponseValidationResult(
                            false,
                            "Connector.ResponseDuplicateAccountClaim",
                            byteCount
                        );
                    }

                    if (lookup != ClaimLookupStatus.FoundString || string.IsNullOrWhiteSpace(actual))
                    {
                        return new ConnectorResponseValidationResult(
                            false,
                            "Connector.ResponseAccountClaimMissing",
                            byteCount
                        );
                    }

                    if (!string.Equals(actual, expectedExternalAccountId, StringComparison.Ordinal))
                    {
                        return new ConnectorResponseValidationResult(
                            false,
                            "Connector.ResponseAccountMismatch",
                            byteCount
                        );
                    }
                }
                else
                {
                    string[] candidateNames =
                    [
                        "accountId",
                        "externalAccountId",
                        "merchantId",
                        "account",
                    ];
                    var foundAccount = false;
                    foreach (var candidateName in candidateNames)
                    {
                        var lookup = ReadAccountClaimProperty(
                            doc.RootElement,
                            candidateName,
                            out var actual
                        );
                        if (lookup == ClaimLookupStatus.DuplicateKey)
                        {
                            return new ConnectorResponseValidationResult(
                                false,
                                "Connector.ResponseDuplicateAccountClaim",
                                byteCount
                            );
                        }

                        if (lookup == ClaimLookupStatus.NonString)
                        {
                            return new ConnectorResponseValidationResult(
                                false,
                                "Connector.ResponseAccountMismatch",
                                byteCount
                            );
                        }

                        if (string.IsNullOrWhiteSpace(actual))
                            continue;

                        foundAccount = true;
                        if (
                            !string.Equals(
                                actual,
                                expectedExternalAccountId,
                                StringComparison.Ordinal
                            )
                        )
                        {
                            return new ConnectorResponseValidationResult(
                                false,
                                "Connector.ResponseAccountMismatch",
                                byteCount
                            );
                        }
                    }

                    if (!foundAccount)
                    {
                        return new ConnectorResponseValidationResult(
                            false,
                            "Connector.ResponseAccountClaimMissing",
                            byteCount
                        );
                    }
                }
            }

            return new ConnectorResponseValidationResult(true, null, byteCount);
        }
        catch (JsonException)
        {
            return new ConnectorResponseValidationResult(
                false,
                "Connector.ResponseMalformedJson",
                byteCount
            );
        }
    }

    private static ClaimLookupStatus ReadAccountClaimProperty(
        JsonElement obj,
        string propertyName,
        out string? value
    )
    {
        var matches = 0;
        string? firstString = null;
        var hasNonString = false;

        foreach (var prop in obj.EnumerateObject())
        {
            if (!string.Equals(prop.Name, propertyName, StringComparison.OrdinalIgnoreCase))
                continue;

            matches++;
            if (matches > 1)
            {
                value = null;
                return ClaimLookupStatus.DuplicateKey;
            }

            if (prop.Value.ValueKind == JsonValueKind.String)
            {
                firstString = prop.Value.GetString();
            }
            else
            {
                hasNonString = true;
            }
        }

        if (matches == 0)
        {
            value = null;
            return ClaimLookupStatus.Missing;
        }

        if (hasNonString)
        {
            value = null;
            return ClaimLookupStatus.NonString;
        }

        value = firstString;
        return ClaimLookupStatus.FoundString;
    }

    private enum ClaimLookupStatus
    {
        Missing = 0,
        FoundString = 1,
        DuplicateKey = 2,
        NonString = 3,
    }

    private static bool IsAlwaysBlockedMetadataHost(string host)
    {
        var normalized = host.Trim().TrimEnd('.');
        return string.Equals(normalized, "169.254.169.254", StringComparison.OrdinalIgnoreCase)
            || string.Equals(normalized, "100.100.100.200", StringComparison.OrdinalIgnoreCase)
            || string.Equals(normalized, "127.0.0.1", StringComparison.OrdinalIgnoreCase)
            || string.Equals(normalized, "::1", StringComparison.OrdinalIgnoreCase)
            || string.Equals(normalized, "0.0.0.0", StringComparison.OrdinalIgnoreCase)
            || string.Equals(normalized, "localhost", StringComparison.OrdinalIgnoreCase)
            || normalized.EndsWith(".localhost", StringComparison.OrdinalIgnoreCase)
            || string.Equals(normalized, "localhost.localdomain", StringComparison.OrdinalIgnoreCase)
            || string.Equals(normalized, "metadata.google.internal", StringComparison.OrdinalIgnoreCase)
            || string.Equals(normalized, "metadata.goog", StringComparison.OrdinalIgnoreCase)
            || string.Equals(normalized, "metadata", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsMetadataAddress(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6)
        {
            return IsMetadataAddress(address.MapToIPv4());
        }

        var bytes = address.GetAddressBytes();
        // Check NAT64 (64:ff9b::/96) embedded IPv4 target recursively.
        if (
            address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetworkV6
            && bytes.Length == 16
            && bytes[0] == 0x00
            && bytes[1] == 0x64
            && bytes[2] == 0xff
            && bytes[3] == 0x9b
            && bytes[4] == 0
            && bytes[5] == 0
            && bytes[6] == 0
            && bytes[7] == 0
            && bytes[8] == 0
            && bytes[9] == 0
            && bytes[10] == 0
            && bytes[11] == 0
        )
        {
            var embeddedIpv4 = new IPAddress([bytes[12], bytes[13], bytes[14], bytes[15]]);
            return IsMetadataAddress(embeddedIpv4);
        }

        if (IPAddress.IsLoopback(address))
            return true;

        if (address.Equals(MetadataIpv4Address)
            || address.Equals(AlibabaMetadataIpv4Address)
            || address.Equals(MetadataIpv6Address))
        {
            return true;
        }

        if (address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork && bytes.Length == 4)
        {
            // Unconditionally block 0.0.0.0/8 ("this network") and 169.254.0.0/16 (link-local/IMDS)
            return bytes[0] == 0 || (bytes[0] == 169 && bytes[1] == 254);
        }

        return address.IsIPv6LinkLocal || address.Equals(IPAddress.IPv6Any);
    }

    private static bool IsSensitiveKey(string key)
    {
        var normalized = new string(key.Where(char.IsLetterOrDigit).ToArray());
        return SensitiveKeyFragments.Any(fragment =>
            normalized.Contains(fragment, StringComparison.OrdinalIgnoreCase)
        );
    }

    private static bool IsSecretShapedValue(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return false;

        var trimmed = value.TrimStart();
        return SecretValuePrefixes.Any(prefix =>
                trimmed.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
            )
            || EmbeddedSecretTokenPrefixes.Any(prefix =>
                trimmed.Contains(prefix, StringComparison.OrdinalIgnoreCase)
            );
    }

    [LoggerMessage(
        EventId = 6103,
        Level = LogLevel.Warning,
        Message = "Blocked connector egress target {SafeHost}: {ReasonCode}."
    )]
    private static partial void LogBlockedEgress(
        ILogger logger,
        string safeHost,
        string reasonCode
    );
}
