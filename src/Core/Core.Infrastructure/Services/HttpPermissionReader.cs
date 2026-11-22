using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading;
using System.Threading.Tasks;
using Core.Application.Abstractions;

namespace Core.Infrastructure.Services;

/// <summary>
/// HTTP client proxy for IPermissionReader used in microservices deployment mode.
/// Routes calls to the Identity microservice.
/// </summary>
public class HttpPermissionReader : IPermissionReader
{
    private readonly HttpClient _httpClient;

    public HttpPermissionReader(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<IReadOnlyList<Guid>> GetPermissionIdsByModuleAsync(
        string requiredModule,
        CancellationToken ct = default
    )
    {
        try
        {
            var response = await _httpClient.GetFromJsonAsync<List<Guid>>(
                $"api/v1/Permissions/internal/by-module/{Uri.EscapeDataString(requiredModule)}",
                ct
            );
            return response ?? new List<Guid>();
        }
        catch
        {
            return new List<Guid>();
        }
    }

    public async Task<IReadOnlyList<Guid>> GetPermissionIdsByModulesAsync(
        IEnumerable<string> requiredModules,
        CancellationToken ct = default
    )
    {
        try
        {
            var response = await _httpClient.PostAsJsonAsync(
                "api/v1/Permissions/internal/by-modules",
                requiredModules,
                ct
            );

            if (response.IsSuccessStatusCode)
            {
                var result = await response.Content.ReadFromJsonAsync<List<Guid>>(
                    cancellationToken: ct
                );
                return result ?? new List<Guid>();
            }
        }
        catch
        {
            // Ignore and return empty list
        }

        return new List<Guid>();
    }
}
