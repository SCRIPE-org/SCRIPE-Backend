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
    private static readonly IPAddress MetadataIpv6Address = IPAddress.Parse("fd00:ec2::254");

    private static readonly string[] SensitiveKeyFragments =
    [
        "secret",
        "token",
        "password",
        "authorization",
        "api_key",
        "apikey",
        "private_key",
        "privatekey",
        "signature",
        "cookie",
        "credential",
    ];

    private static readonly string[] SecretValuePrefixes =
    [
        "sk_live_",
        "sk_test_",
        "rk_live_",
        "scr_pat_",
        "whsec_",
        "bearer ",
    ];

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

        var safeHost = $"{parsed.Scheme}://{parsed.IdnHost}";
        if (IsAlwaysBlockedMetadataHost(parsed.IdnHost))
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
            && effectiveOptions.AllowedPrivateHosts.Contains(
                parsed.IdnHost,
                StringComparer.OrdinalIgnoreCase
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
        if (IPAddress.TryParse(parsed.IdnHost, out var literalIp))
        {
            addresses = [literalIp];
        }
        else
        {
            try
            {
                addresses = await _dnsResolver(parsed.IdnHost, ct).ConfigureAwait(false);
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
                var expected = expectedExternalAccountId.Trim();
                if (!string.IsNullOrWhiteSpace(accountIdPropertyName))
                {
                    if (
                        !TryGetStringPropertyCaseInsensitive(
                            doc.RootElement,
                            accountIdPropertyName.Trim(),
                            out var actual
                        )
                        || string.IsNullOrWhiteSpace(actual)
                    )
                    {
                        return new ConnectorResponseValidationResult(
                            false,
                            "Connector.ResponseAccountClaimMissing",
                            byteCount
                        );
                    }

                    if (!string.Equals(actual.Trim(), expected, StringComparison.OrdinalIgnoreCase))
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
                    foreach (var candidateName in candidateNames)
                    {
                        if (
                            TryGetStringPropertyCaseInsensitive(
                                doc.RootElement,
                                candidateName,
                                out var actual
                            )
                            && !string.IsNullOrWhiteSpace(actual)
                            && !string.Equals(
                                actual.Trim(),
                                expected,
                                StringComparison.OrdinalIgnoreCase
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

    private static bool TryGetStringPropertyCaseInsensitive(
        JsonElement obj,
        string propertyName,
        out string? value
    )
    {
        foreach (var prop in obj.EnumerateObject())
        {
            if (string.Equals(prop.Name, propertyName, StringComparison.OrdinalIgnoreCase))
            {
                if (prop.Value.ValueKind == JsonValueKind.String)
                {
                    value = prop.Value.GetString();
                    return true;
                }

                value = null;
                return false;
            }
        }

        value = null;
        return false;
    }

    private static bool IsAlwaysBlockedMetadataHost(string host) =>
        string.Equals(host, "169.254.169.254", StringComparison.OrdinalIgnoreCase)
        || string.Equals(host, "metadata.google.internal", StringComparison.OrdinalIgnoreCase)
        || string.Equals(host, "metadata", StringComparison.OrdinalIgnoreCase);

    private static bool IsMetadataAddress(IPAddress address)
    {
        var normalized = address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address;
        return normalized.Equals(MetadataIpv4Address) || normalized.Equals(MetadataIpv6Address);
    }

    private static bool IsSensitiveKey(string key) =>
        SensitiveKeyFragments.Any(fragment =>
            key.Contains(fragment, StringComparison.OrdinalIgnoreCase)
        );

    private static bool IsSecretShapedValue(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return false;

        var trimmed = value.TrimStart();
        return SecretValuePrefixes.Any(prefix =>
            trimmed.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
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
