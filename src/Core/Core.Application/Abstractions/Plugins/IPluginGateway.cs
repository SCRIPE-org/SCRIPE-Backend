namespace Core.Application.Abstractions.Plugins;

public record PluginApiRequest(
    Guid InstallationId,
    Guid TenantId,
    string HttpMethod,
    string Path,
    string? BodyJson,
    Dictionary<string, string>? Headers
);

public record PluginApiResponse(
    int StatusCode,
    string? BodyJson,
    bool IsSuccess,
    string? ErrorMessage
);

public interface IPluginGateway
{
    Task<PluginApiResponse> ForwardAsync(PluginApiRequest request, CancellationToken ct);
}
