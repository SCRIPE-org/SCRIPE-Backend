using Core.Application.Abstractions;
using Microsoft.AspNetCore.Http;

namespace Core.Infrastructure.Services;

/// <summary>
/// Implementation of IHttpContextInfo using ASP.NET Core HttpContext
/// </summary>
public class HttpContextInfoService : IHttpContextInfo
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public HttpContextInfoService(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    private HttpContext? Context => _httpContextAccessor.HttpContext;

    public string? IpAddress => Context?.Connection.RemoteIpAddress?.ToString();

    public string? UserAgent => Context?.Request.Headers.UserAgent.ToString();

    public string? CorrelationId =>
        Context?.Items["CorrelationId"]?.ToString()
        ?? Context?.Request.Headers["X-Correlation-ID"].FirstOrDefault();

    public string? RequestPath => Context?.Request.Path.Value;

    public string? HttpMethod => Context?.Request.Method;
}
