using System;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading;
using System.Threading.Tasks;
using Core.Application.Abstractions;

namespace Core.Infrastructure.Services;

/// <summary>
/// HTTP client proxy for IFeatureChecker used in microservices deployment mode.
/// Routes calls to the Entitlements microservice.
/// </summary>
public class HttpFeatureChecker : IFeatureChecker, ITenantCredentialLimitSource
{
    private readonly HttpClient _httpClient;

    public HttpFeatureChecker(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<bool> IsEnabledAsync(
        Guid tenantId,
        string featureName,
        CancellationToken ct = default
    )
    {
        try
        {
            var response = await _httpClient.GetFromJsonAsync<bool>(
                $"api/v1/Features/internal/check-enabled?tenantId={tenantId}&featureName={Uri.EscapeDataString(featureName)}",
                ct
            );
            return response;
        }
        catch
        {
            // Fail closed when Entitlements service is unreachable
            return false;
        }
    }

    public async Task<int> GetLimitAsync(
        Guid tenantId,
        string featureName,
        CancellationToken ct = default
    )
    {
        try
        {
            var response = await _httpClient.GetFromJsonAsync<int>(
                $"api/v1/Features/internal/limit?tenantId={tenantId}&featureName={Uri.EscapeDataString(featureName)}",
                ct
            );
            return response;
        }
        catch
        {
            // Fail closed when Entitlements service is unreachable
            return 0;
        }
    }

    /// <inheritdoc />
    public async Task<int?> GetCredentialLimitAsync(Guid tenantId, CancellationToken ct)
    {
        if (tenantId == Guid.Empty)
            return null;

        try
        {
            using var response = await _httpClient.GetAsync(
                $"api/v1/Features/internal/tenant/{tenantId:D}/credential-limit",
                ct
            );
            if (!response.IsSuccessStatusCode)
                return null;

            var payload = await response.Content.ReadFromJsonAsync<TenantCredentialLimitResponse>(
                cancellationToken: ct
            );
            if (payload is null)
                return null;

            return payload.Status switch
            {
                TenantCredentialLimitResponse.UnlimitedStatus when payload.Limit == -1 => -1,
                TenantCredentialLimitResponse.FiniteStatus when payload.Limit is >= 0 =>
                    payload.Limit.Value,
                _ => null,
            };
        }
        catch (Exception ex)
            when (ex
                    is HttpRequestException
                        or System.Text.Json.JsonException
                        or IOException
                        or OperationCanceledException
                        or TimeoutException
                        or Polly.ExecutionRejectedException
            )
        {
            ct.ThrowIfCancellationRequested();
            return null;
        }
    }

    public async Task<int> GetTenantTierLevelAsync(Guid tenantId, CancellationToken ct = default)
    {
        try
        {
            var response = await _httpClient.GetFromJsonAsync<int>(
                $"api/v1/Features/internal/tier?tenantId={tenantId}",
                ct
            );
            return response;
        }
        catch
        {
            return 0;
        }
    }
}
