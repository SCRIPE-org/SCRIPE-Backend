using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Identity.Application.Abstractions;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Implementation of <see cref="IDnsVerificationService"/> using DNS-over-HTTPS (DoH)
/// endpoints (Cloudflare 1.1.1.1 with Google 8.8.8.8 fallback) for TXT ownership and CNAME routing checks.
/// </summary>
public sealed class DnsVerificationService : IDnsVerificationService
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<DnsVerificationService> _logger;

    private const string CloudflareDohBase = "https://cloudflare-dns.com/dns-query";
    private const string GoogleDohBase = "https://dns.google/resolve";

    /// <summary>
    /// Initializes a new instance of the <see cref="DnsVerificationService"/> class.
    /// </summary>
    /// <param name="httpClient">HTTP client used for DNS-over-HTTPS queries.</param>
    /// <param name="logger">Structured diagnostic logger.</param>
    public DnsVerificationService(HttpClient httpClient, ILogger<DnsVerificationService> logger)
    {
        _httpClient = httpClient;
        _logger = logger;

        if (
            _httpClient.Timeout > TimeSpan.FromSeconds(5)
            || _httpClient.Timeout == Timeout.InfiniteTimeSpan
        )
        {
            _httpClient.Timeout = TimeSpan.FromSeconds(5);
        }
    }

    /// <inheritdoc />
    public async Task<DnsVerificationResult> VerifyDomainAsync(
        string domain,
        string verificationToken,
        string verificationPrefix,
        string cnameTarget,
        CancellationToken ct = default
    )
    {
        if (string.IsNullOrWhiteSpace(domain))
            return new DnsVerificationResult(false, false, false, null, "Domain name is empty.");

        var normalizedDomain = domain.Trim().ToLowerInvariant().TrimEnd('.');
        var expectedTxtHost = $"{verificationPrefix.Trim().TrimEnd('.')}.{normalizedDomain}";

        _logger.LogInformation(
            "Executing live DNS verification for domain {Domain}. Expected TXT host: {TxtHost}",
            normalizedDomain,
            expectedTxtHost
        );

        var (txtSuccess, txtResolved) = await QueryTxtRecordAsync(
            expectedTxtHost,
            verificationToken,
            ct
        );

        // Advisory CNAME check for routing diagnostics only. Because the shared CNAME target
        // (e.g. admin.scripe.org) is identical across tenants, CNAME alone MUST NEVER prove
        // domain ownership (prevents dangling-CNAME custom domain hijacking).
        var (cnameSuccess, cnameResolved) = await QueryCnameRecordAsync(
            normalizedDomain,
            cnameTarget,
            ct
        );

        if (txtSuccess)
        {
            _logger.LogInformation(
                "DNS TXT ownership verification succeeded for domain {Domain}. CNAME routing matched: {CnameMatched}",
                normalizedDomain,
                cnameSuccess
            );
            return new DnsVerificationResult(
                IsVerified: true,
                TxtRecordFound: true,
                CnameRecordFound: cnameSuccess,
                ResolvedValue: txtResolved,
                FailureReason: null
            );
        }

        _logger.LogWarning(
            "DNS TXT ownership verification failed for domain {Domain}. TXT at {TxtHost} not matched (CNAME matched: {CnameMatched}). Found: {TxtFound} / {CnameFound}",
            normalizedDomain,
            expectedTxtHost,
            cnameSuccess,
            txtResolved ?? "none",
            cnameResolved ?? "none"
        );

        return new DnsVerificationResult(
            IsVerified: false,
            TxtRecordFound: false,
            CnameRecordFound: cnameSuccess,
            ResolvedValue: txtResolved ?? cnameResolved,
            FailureReason: $"Required DNS TXT ownership record not matched for {normalizedDomain}. Add exact TXT record '{expectedTxtHost}' with your tenant verification token."
        );
    }

    private async Task<(bool Matched, string? Value)> QueryTxtRecordAsync(
        string host,
        string expectedToken,
        CancellationToken ct
    )
    {
        if (string.IsNullOrWhiteSpace(expectedToken))
            return (false, null);

        var trimmedExpected = expectedToken.Trim();
        var response = await QueryDohAsync(host, "TXT", ct);
        if (response?.Answer is null || response.Answer.Count == 0)
            return (false, null);

        foreach (var record in response.Answer)
        {
            if (record.Type == 16 && !string.IsNullOrWhiteSpace(record.Data))
            {
                var cleanData = NormalizeTxtRecordData(record.Data);
                if (string.Equals(cleanData, trimmedExpected, StringComparison.Ordinal))
                    return (true, cleanData);
            }
        }

        var firstTxt = response
            .Answer.FirstOrDefault(a => a.Type == 16)
            ?.Data is { } raw
            ? NormalizeTxtRecordData(raw)
            : null;
        return (false, firstTxt);
    }

    /// <summary>
    /// Normalizes DoH TXT wire data by joining RFC 1035 multi-chunk quoted segments
    /// (e.g. <c>"part1" "part2"</c>) and trimming enclosing quotes/whitespace.
    /// </summary>
    private static string NormalizeTxtRecordData(string rawData)
    {
        var trimmed = rawData.Trim();
        if (trimmed.StartsWith('"') && trimmed.EndsWith('"') && trimmed.Length >= 2)
        {
            // Concatenate adjacent quoted chunks ("a" "b" -> ab) used by DNS TXT responses.
            return trimmed[1..^1].Replace("\" \"", string.Empty, StringComparison.Ordinal).Trim();
        }

        return trimmed.Trim('"', ' ');
    }

    private async Task<(bool Matched, string? Value)> QueryCnameRecordAsync(
        string host,
        string expectedTarget,
        CancellationToken ct
    )
    {
        if (string.IsNullOrWhiteSpace(expectedTarget))
            return (false, null);

        var response = await QueryDohAsync(host, "CNAME", ct);
        if (response?.Answer is null || response.Answer.Count == 0)
            return (false, null);

        var cleanExpected = expectedTarget.Trim().TrimEnd('.').ToLowerInvariant();
        foreach (var record in response.Answer)
        {
            if (record.Type == 5 && !string.IsNullOrWhiteSpace(record.Data))
            {
                var cleanData = record.Data.Trim().TrimEnd('.').ToLowerInvariant();
                if (cleanData.Equals(cleanExpected, StringComparison.OrdinalIgnoreCase))
                    return (true, cleanData);
            }
        }

        var firstCname = response
            .Answer.FirstOrDefault(a => a.Type == 5)
            ?.Data?.Trim()
            .TrimEnd('.');
        return (false, firstCname);
    }

    private async Task<DohResponse?> QueryDohAsync(string name, string type, CancellationToken ct)
    {
        return await TryQueryProviderAsync(CloudflareDohBase, "Cloudflare DoH", name, type, ct)
            ?? await TryQueryProviderAsync(GoogleDohBase, "Google DoH fallback", name, type, ct);
    }

    private async Task<DohResponse?> TryQueryProviderAsync(
        string baseUrl,
        string providerLabel,
        string name,
        string type,
        CancellationToken ct
    )
    {
        try
        {
            using var request = new HttpRequestMessage(
                HttpMethod.Get,
                $"{baseUrl}?name={Uri.EscapeDataString(name)}&type={type}"
            );
            request.Headers.Add("Accept", "application/dns-json");

            using var response = await _httpClient.SendAsync(request, ct);
            if (response.IsSuccessStatusCode)
            {
                var doh = await response.Content.ReadFromJsonAsync<DohResponse>(
                    cancellationToken: ct
                );
                if (doh is not null)
                    return doh;
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogDebug(
                ex,
                "{Provider} query failed for {Name} ({Type}).",
                providerLabel,
                name,
                type
            );
        }

        return null;
    }

    private sealed record DohResponse(
        [property: JsonPropertyName("Status")] int Status,
        [property: JsonPropertyName("Answer")] List<DohAnswer>? Answer
    );

    private sealed record DohAnswer(
        [property: JsonPropertyName("name")] string Name,
        [property: JsonPropertyName("type")] int Type,
        [property: JsonPropertyName("TTL")] int Ttl,
        [property: JsonPropertyName("data")] string Data
    );
}
