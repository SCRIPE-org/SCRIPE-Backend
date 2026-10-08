namespace Core.Application.Abstractions.Plugins;

/// <summary>
/// Represents the PluginApiRequest type.
/// </summary>
public record PluginApiRequest(
    Guid InstallationId,
    Guid TenantId,
    string HttpMethod,
    string Path,
    string? BodyJson,
    Dictionary<string, string>? Headers
);

/// <summary>
/// Represents the PluginApiResponse type.
/// </summary>
public record PluginApiResponse(
    int StatusCode,
    string? BodyJson,
    bool IsSuccess,
    string? ErrorMessage
);

/// <summary>
/// Represents the IPluginGateway type.
/// </summary>
public interface IPluginGateway
{
    Task<PluginApiResponse> ForwardAsync(PluginApiRequest request, CancellationToken ct);
}
