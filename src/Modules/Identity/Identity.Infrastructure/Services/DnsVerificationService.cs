using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Identity.Application.Abstractions;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Production-grade implementation of <see cref="IDnsVerificationService"/> using public
/// DNS-over-HTTPS (DoH) APIs (Cloudflare 1.1.1.1 and Google 8.8.8.8).
///
/// Operates without OS-level DNS socket dependencies or platform-specific resolver quirks,
/// providing real-time, global DNS resolution for domain ownership (TXT) and routing (CNAME).
/// </summary>
public sealed class DnsVerificationService : IDnsVerificationService
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<DnsVerificationService> _logger;

    private const string CloudflareDohBase = "https://cloudflare-dns.com/dns-query";
    private const string GoogleDohBase = "https://dns.google/resolve";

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

        // ── 1. Check TXT Ownership Record ──────────────────────────────────────
        var (txtSuccess, txtResolved) = await QueryTxtRecordAsync(
            expectedTxtHost,
            verificationToken,
            ct
        );
        if (txtSuccess)
        {
            _logger.LogInformation(
                "DNS TXT ownership verification succeeded for domain {Domain}. Token matched.",
                normalizedDomain
            );
            return new DnsVerificationResult(true, true, false, txtResolved, null);
        }

        // ── 2. Check CNAME Routing Record ──────────────────────────────────────
        var (cnameSuccess, cnameResolved) = await QueryCnameRecordAsync(
            normalizedDomain,
            cnameTarget,
            ct
        );
        if (cnameSuccess)
        {
            _logger.LogInformation(
                "DNS CNAME routing verification succeeded for domain {Domain}. Target matched: {Target}",
                normalizedDomain,
                cnameTarget
            );
            return new DnsVerificationResult(true, false, true, cnameResolved, null);
        }

        _logger.LogWarning(
            "DNS verification failed for domain {Domain}. TXT at {TxtHost} not matched. CNAME not matched. Found: {TxtFound} / {CnameFound}",
            normalizedDomain,
            expectedTxtHost,
            txtResolved ?? "none",
            cnameResolved ?? "none"
        );

        return new DnsVerificationResult(
            IsVerified: false,
            TxtRecordFound: false,
            CnameRecordFound: false,
            ResolvedValue: txtResolved ?? cnameResolved,
            FailureReason: $"Required DNS records not found for {normalizedDomain}. Add TXT record '{expectedTxtHost}' or CNAME pointing to '{cnameTarget}'."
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

        // DNS Type 16 = TXT
        var response = await QueryDohAsync(host, "TXT", ct);
        if (response?.Answer is not null && response.Answer.Count > 0)
        {
            foreach (var record in response.Answer)
            {
                if (record.Type == 16 && !string.IsNullOrWhiteSpace(record.Data))
                {
                    var cleanData = record.Data.Trim('"', ' ', '\\');
                    if (
                        cleanData.Contains(expectedToken.Trim(), StringComparison.OrdinalIgnoreCase)
                    )
                    {
                        return (true, cleanData);
                    }
                }
            }

            var firstTxt = response.Answer.FirstOrDefault(a => a.Type == 16)?.Data?.Trim('"', ' ');
            return (false, firstTxt);
        }

        return (false, null);
    }

    private async Task<(bool Matched, string? Value)> QueryCnameRecordAsync(
        string host,
        string expectedTarget,
        CancellationToken ct
    )
    {
        if (string.IsNullOrWhiteSpace(expectedTarget))
            return (false, null);

        // DNS Type 5 = CNAME
        var response = await QueryDohAsync(host, "CNAME", ct);
        if (response?.Answer is not null && response.Answer.Count > 0)
        {
            var cleanExpected = expectedTarget.Trim().TrimEnd('.').ToLowerInvariant();

            foreach (var record in response.Answer)
            {
                if (record.Type == 5 && !string.IsNullOrWhiteSpace(record.Data))
                {
                    var cleanData = record.Data.Trim().TrimEnd('.').ToLowerInvariant();
                    if (cleanData.Equals(cleanExpected, StringComparison.OrdinalIgnoreCase))
                    {
                        return (true, cleanData);
                    }
                }
            }

            var firstCname = response
                .Answer.FirstOrDefault(a => a.Type == 5)
                ?.Data?.Trim()
                .TrimEnd('.');
            return (false, firstCname);
        }

        return (false, null);
    }

    private async Task<DohResponse?> QueryDohAsync(string name, string type, CancellationToken ct)
    {
        // Primary: Cloudflare 1.1.1.1 DNS over HTTPS
        try
        {
            using var request = new HttpRequestMessage(
                HttpMethod.Get,
                $"{CloudflareDohBase}?name={Uri.EscapeDataString(name)}&type={type}"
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
                "Cloudflare DoH query failed for {Name} ({Type}), attempting Google DoH fallback.",
                name,
                type
            );
        }

        // Secondary / Fallback: Google DNS over HTTPS
        try
        {
            using var request = new HttpRequestMessage(
                HttpMethod.Get,
                $"{GoogleDohBase}?name={Uri.EscapeDataString(name)}&type={type}"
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
            _logger.LogWarning(
                ex,
                "Google DoH fallback query also failed for {Name} ({Type}).",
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
