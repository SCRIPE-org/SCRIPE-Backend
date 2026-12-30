using System.Net;
using System.Text.Json;
using Core.Application.Common;
using Core.Domain.Exceptions;
using FluentValidation;

namespace API.Middleware;

/// <summary>
/// Catches all unhandled exceptions and returns standardized JSON responses.
/// Prevents stack trace leakage in production.
/// </summary>
public class GlobalExceptionMiddleware
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly RequestDelegate _next;
    private readonly ILogger<GlobalExceptionMiddleware> _logger;
    private readonly IHostEnvironment _env;

    public GlobalExceptionMiddleware(
        RequestDelegate next,
        ILogger<GlobalExceptionMiddleware> logger,
        IHostEnvironment env
    )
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
            when (ex is OperationCanceledException
                || context.RequestAborted.IsCancellationRequested
                || IsOperationCancelled(ex)
            )
        {
            // Client disconnected / request cancelled — not an error
            _logger.LogDebug("Request cancelled: {Path}", context.Request.Path);
            if (!context.Response.HasStarted)
            {
                context.Response.StatusCode = 499; // nginx-style "Client Closed Request"
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unhandled exception occurred: {Message}", ex.Message);
            await HandleExceptionAsync(context, ex);
        }
    }

    private async Task HandleExceptionAsync(HttpContext context, Exception exception)
    {
        if (context.Response.HasStarted)
        {
            _logger.LogWarning(
                "Response has already started; skipping error response rewrite for {Method} {Path}.",
                context.Request.Method,
                context.Request.Path
            );
            return;
        }

        context.Response.ContentType = "application/json";

        // Type inference works now because all arms return ErrorResponse
        var response = exception switch
        {
            ValidationException validationEx => new ErrorResponse(
                (int)HttpStatusCode.BadRequest,
                Core.Application.Localization.ErrorCodes.ValidationFailed,
                "Validation failed",
                validationEx.Errors.Select(e => e.ErrorMessage)
            ),
            TenantIsolationViolationException => new ErrorResponse(
                (int)HttpStatusCode.Forbidden,
                Core.Application.Localization.ErrorCodes.TenantIsolationViolation,
                ResolveTenantIsolationMessage(context)
            ),
            UnauthorizedAccessException => new ErrorResponse(
                (int)HttpStatusCode.Unauthorized,
                Core.Application.Localization.ErrorCodes.Unauthorized,
                "Unauthorized"
            ),
            KeyNotFoundException => new ErrorResponse(
                (int)HttpStatusCode.NotFound,
                Core.Application.Localization.ErrorCodes.NotFound,
                "Resource not found"
            ),
            ServiceUnavailableException => new ErrorResponse(
                (int)HttpStatusCode.ServiceUnavailable,
                Core.Application.Localization.ErrorCodes.ServiceUnavailable,
                "Service temporarily unavailable"
            ),
            _ => new ErrorResponse(
                (int)HttpStatusCode.InternalServerError,
                Core.Application.Localization.ErrorCodes.InternalError,
                _env.IsDevelopment() ? exception.Message : "An internal error occurred.",
                _env.IsDevelopment() ? new[] { exception.StackTrace ?? "" } : null
            ),
        };

        context.Response.StatusCode = response.StatusCode;
        await context.Response.WriteAsync(JsonSerializer.Serialize(response, JsonOptions));
    }

    private static string ResolveTenantIsolationMessage(HttpContext context)
    {
        const string key = "errors.auth.tenantIsolationViolation";
        const string defaultMessage =
            "Access denied: tenant isolation policy prevented this action.";
        var localizer =
            context.RequestServices?.GetService<Core.Application.Localization.ILocalizer>();
        if (localizer is not null)
        {
            var localized = localizer[key];
            if (
                !string.IsNullOrWhiteSpace(localized)
                && !string.Equals(localized, key, StringComparison.Ordinal)
            )
            {
                return localized;
            }
        }

        return defaultMessage;
    }

    /// <summary>
    /// Detects Oracle ORA-01013 and other DB-wrapped cancellation exceptions.
    /// Oracle wraps OperationCanceledException in its own exception type,
    /// so we need to walk the inner exception chain.
    /// </summary>
    private static bool IsOperationCancelled(Exception ex)
    {
        var current = ex;
        while (current != null)
        {
            if (current is OperationCanceledException)
                return true;

            // ORA-01013: user requested cancel of current operation
            if (current.Message.Contains("ORA-01013", StringComparison.OrdinalIgnoreCase))
                return true;

            current = current.InnerException;
        }
        return false;
    }
}
