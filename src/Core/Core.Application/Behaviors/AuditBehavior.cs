using System.Diagnostics;
using System.Text.Json;
using System.Text.RegularExpressions;
using Core.Application.Abstractions;
using Core.Application.Common;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Core.Application.Behaviors;

/// <summary>
/// MediatR pipeline behavior that automatically audit-logs commands implementing IAuditedCommand.
/// This eliminates the need for manual IAuditService calls in individual handlers.
///
/// Commands that already have custom audit logic (Login, 2FA, Impersonate, Transfer)
/// should NOT implement this interface to avoid double-logging. Those handlers do NOT use
/// IAuditedCommand and instead call IAuditService directly.
/// </summary>
public sealed class AuditBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    private readonly IAuditService _auditService;
    private readonly ICurrentUser _currentUser;
    private readonly ILogger<AuditBehavior<TRequest, TResponse>> _logger;

    public AuditBehavior(
        IAuditService auditService,
        ICurrentUser currentUser,
        ILogger<AuditBehavior<TRequest, TResponse>> logger
    )
    {
        _auditService = auditService;
        _currentUser = currentUser;
        _logger = logger;
    }

    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken
    )
    {
        // Only intercept commands that implement IAuditedCommand
        if (request is not IAuditedCommand auditable)
        {
            return await next();
        }

        var stopwatch = Stopwatch.StartNew();
        var requestName = typeof(TRequest).Name;

        try
        {
            var response = await next();
            stopwatch.Stop();

            // Determine success based on Result pattern
            var isSuccess = true;
            string? entityId = auditable.AuditEntityId;

            // If the response is a Result, check success/failure
            if (response is Result result)
            {
                isSuccess = result.IsSuccess;
                if (!isSuccess)
                {
                    // Don't log failed business validations as entity changes
                    return response;
                }
            }

            // Fire and forget audit log
            _ = Task.Run(async () =>
            {
                try
                {
                    await _auditService.LogEntityChangeAsync(
                        eventType: auditable.AuditEventType,
                        entityType: auditable.AuditEntityType,
                        entityId: entityId,
                        oldValues: null, // Pipeline doesn't have access to old values
                        newValues: SerializeRequest(request),
                        changedProperties: null,
                        ct: default
                    );
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "AuditBehavior failed to log {Command}", requestName);
                }
            });

            return response;
        }
        catch (Exception ex)
        {
            stopwatch.Stop();

            // Log the failed attempt
            _ = Task.Run(async () =>
            {
                try
                {
                    await _auditService.LogEntityChangeAsync(
                        eventType: auditable.AuditEventType,
                        entityType: auditable.AuditEntityType,
                        entityId: auditable.AuditEntityId,
                        oldValues: null,
                        newValues: null,
                        changedProperties: $"FAILED: {ex.Message}",
                        ct: default
                    );
                }
                catch (Exception auditEx)
                {
                    _logger.LogError(
                        auditEx,
                        "AuditBehavior failed to log error for {Command}",
                        requestName
                    );
                }
            });

            throw;
        }
    }

    /// <summary>
    /// Serialize the command to JSON for audit trail, excluding sensitive fields.
    /// </summary>
    private static string? SerializeRequest(TRequest request)
    {
        try
        {
            // Use a custom serializer that omits password fields
            var options = new JsonSerializerOptions
            {
                WriteIndented = false,
                DefaultIgnoreCondition = System
                    .Text
                    .Json
                    .Serialization
                    .JsonIgnoreCondition
                    .WhenWritingNull,
            };

            var json = JsonSerializer.Serialize(request, request.GetType(), options);

            // Redact sensitive fields in the JSON output
            return RedactSensitiveFields(json);
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// Redact known sensitive field values from the JSON string.
    /// </summary>
    private static string RedactSensitiveFields(string json)
    {
        // Simple regex-free redaction for known sensitive fields
        var sensitiveFields = new[] { "Password", "PasswordHash", "Secret", "Token", "Otp" };

        foreach (var field in sensitiveFields)
        {
            // Match "FieldName":"value" and replace value with "***REDACTED***"
            var lowerField = char.ToLowerInvariant(field[0]) + field[1..];
            json = System.Text.RegularExpressions.Regex.Replace(
                json,
                $@"""{field}""\s*:\s*""[^""]*""",
                $@"""{field}"":""***REDACTED***""",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase
            );
            json = System.Text.RegularExpressions.Regex.Replace(
                json,
                $@"""{lowerField}""\s*:\s*""[^""]*""",
                $@"""{lowerField}"":""***REDACTED***""",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase
            );
        }

        return json;
    }
}
