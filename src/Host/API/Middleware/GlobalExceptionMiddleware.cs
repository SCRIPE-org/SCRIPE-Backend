using System.Net;
using System.Text.Json;
using Core.Application.Common;
using FluentValidation;

namespace API.Middleware;

/// <summary>
/// Catches all unhandled exceptions and returns standardized JSON responses.
/// Prevents stack trace leakage in production.
/// </summary>
public class GlobalExceptionMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<GlobalExceptionMiddleware> _logger;
    private readonly IHostEnvironment _env;

    public GlobalExceptionMiddleware(
        RequestDelegate next,
        ILogger<GlobalExceptionMiddleware> logger,
        IHostEnvironment env)
    {
        _next = next;
        _logger = logger;
        _env = env;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unhandled exception occurred: {Message}", ex.Message);
            await HandleExceptionAsync(context, ex);
        }
    }

    private async Task HandleExceptionAsync(HttpContext context, Exception exception)
    {
        context.Response.ContentType = "application/json";
        
        int statusCode;
        string message;
        IEnumerable<string>? errors = null;

        switch (exception)
        {
            case ValidationException validationEx:
                statusCode = (int)HttpStatusCode.BadRequest;
                message = "Validation failed";
                errors = validationEx.Errors.Select(e => e.ErrorMessage);
                break;
            case UnauthorizedAccessException:
                statusCode = (int)HttpStatusCode.Unauthorized;
                message = "Unauthorized";
                break;
            case KeyNotFoundException:
                statusCode = (int)HttpStatusCode.NotFound;
                message = "Resource not found";
                break;
            default:
                statusCode = (int)HttpStatusCode.InternalServerError;
                message = _env.IsDevelopment() ? exception.Message : "An internal error occurred.";
                errors = _env.IsDevelopment() ? new[] { exception.StackTrace ?? "" } : null;
                break;
        }

        var response = new
        {
            StatusCode = statusCode,
            Message = message,
            Errors = errors
        };

        context.Response.StatusCode = response.StatusCode;
        await context.Response.WriteAsync(JsonSerializer.Serialize(response));
    }
}
