using Core.Application.Abstractions;
using Microsoft.AspNetCore.Http;

namespace Core.Infrastructure.Services;

/// <summary>
/// Implementation of IHttpContextInfo using ASP.NET Core HttpContext
/// Provides null-safe access to HTTP context properties
/// </summary>
public class HttpContextInfoService : IHttpContextInfo
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public HttpContextInfoService(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    private HttpContext? Context => _httpContextAccessor?.HttpContext;

    public string? IpAddress
    {
        get
        {
            try
            {
                if (_httpContextAccessor?.HttpContext == null)
                    return null;
                return _httpContextAccessor.HttpContext.Connection?.RemoteIpAddress?.ToString();
            }
            catch
            {
                return null;
            }
        }
    }

    public string? UserAgent
    {
        get
        {
            try
            {
                return Context?.Request?.Headers?.UserAgent.ToString();
            }
            catch
            {
                return null;
            }
        }
    }

    public string? CorrelationId
    {
        get
        {
            try
            {
                return Context?.Items?["CorrelationId"]?.ToString()
                    ?? Context?.Request?.Headers?["X-Correlation-ID"].FirstOrDefault();
            }
            catch
            {
                return null;
            }
        }
    }

    public string? RequestPath
    {
        get
        {
            try
            {
                return Context?.Request?.Path.Value;
            }
            catch
            {
                return null;
            }
        }
    }

    public string? HttpMethod
    {
        get
        {
            try
            {
                return Context?.Request?.Method;
            }
            catch
            {
                return null;
            }
        }
    }
}
