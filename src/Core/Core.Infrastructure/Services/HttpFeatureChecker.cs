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
public class HttpFeatureChecker : IFeatureChecker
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
