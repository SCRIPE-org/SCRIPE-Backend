namespace Core.Application.Common;

/// <summary>
/// Standard error response structure for all API errors.
/// Required for consistent Swagger documentation and frontend error handling.
/// </summary>
public record ErrorResponse(
    int StatusCode,
    string Message,
    IEnumerable<string>? Errors = null
)
{
    /// <summary>
    /// Example error for Swagger documentation
    /// </summary>
    public static ErrorResponse Example => new(400, "Validation Failed", new[] { "Username is required", "Password is too weak" });
}
