using System.Net.Http.Json;
using System.Text.Json;
using Core.Application.Abstractions;

namespace Core.Infrastructure.Services;

/// <summary>
/// Split-host HTTP client calling Identity's tenant-bound internal creator authority endpoint.
/// Strictly fails closed (<see cref="CreatorAuthorityStatus.Unavailable"/>) on any transport,
/// HTTP status, JSON, timeout, or schema mismatch error — never returning empty authorized sets.
/// </summary>
public sealed class HttpCreatorSecurityAuthorityResolver : ICreatorSecurityAuthorityResolver
{
    private readonly HttpClient _httpClient;

    public HttpCreatorSecurityAuthorityResolver(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<CreatorAuthorityResult> ResolveForApiKeyAsync(
        Guid tenantId,
        Guid creatorId,
        CancellationToken ct = default
    )
    {
        if (tenantId == Guid.Empty || creatorId == Guid.Empty)
        {
            return CreatorAuthorityResult.TenantMismatch();
        }

        try
        {
            using var response = await _httpClient.GetAsync(
                $"api/v1/Permissions/internal/tenant/{tenantId:D}/creator/{creatorId:D}/api-key-authority",
                ct
            );

            if (!response.IsSuccessStatusCode)
            {
                return CreatorAuthorityResult.Unavailable();
            }

            var payload = await response.Content.ReadFromJsonAsync<CreatorAuthorityResult>(
                cancellationToken: ct
            );
            if (
                payload is null
                || !Enum.IsDefined(payload.Status)
                || payload.Status == CreatorAuthorityStatus.Unavailable
                || payload.Roles is null
                || payload.Permissions is null
                || payload.RestrictedFields is null
                || payload.PermissionScopes is null
                || payload.PlatformOnlyCodes is null
            )
            {
                return CreatorAuthorityResult.Unavailable();
            }

            return payload;
        }
        catch (Exception ex)
            when (ex
                    is HttpRequestException
                        or JsonException
                        or IOException
                        or OperationCanceledException
                        or TimeoutException
                        or Polly.ExecutionRejectedException
            )
        {
            ct.ThrowIfCancellationRequested();
            return CreatorAuthorityResult.Unavailable();
        }
    }
}
