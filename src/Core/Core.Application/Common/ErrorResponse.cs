namespace Core.Application.Common;

/// <summary>
/// Standard error response structure for all API errors.
/// Follows RFC 9457 ProblemDetails + Google AIP-193 Error Model.
///
/// Every error response includes:
/// - StatusCode: HTTP status code (400, 401, 404, etc.)
/// - ErrorCode: Machine-readable, language-independent code (e.g. "ENTITY_NOT_FOUND")
/// - Message: Human-readable, localized error message
/// - Errors: Validation error details (optional, for 422 responses)
///
/// Example response:
/// {
///   "statusCode": 404,
///   "errorCode": "ENTITY_NOT_FOUND",
///   "message": "Admin not found" (en) / "المشرف غير موجود" (ar),
///   "errors": null
/// }
/// </summary>
public record ErrorResponse(
    int StatusCode,
    string ErrorCode,
    string Message,
    IEnumerable<string>? Errors = null
)
{
    /// <summary>
    /// Example error for Swagger documentation
    /// </summary>
    public static ErrorResponse Example =>
        new(
            400,
            "VALIDATION_FAILED",
            "Validation Failed",
            ["Username is required", "Password is too weak"]
        );

    /// <summary>
    /// Create an ErrorResponse from an Error record.
    /// Maps ErrorType to HTTP status code and uses the Error's Code as ErrorCode.
    /// </summary>
    public static ErrorResponse FromError(Error error) =>
        new(GetStatusCode(error.Type), error.Code, error.Message);

    /// <summary>
    /// Map ErrorType to HTTP status code.
    /// </summary>
    private static int GetStatusCode(ErrorType type) =>
        type switch
        {
            ErrorType.Validation => 422,
            ErrorType.NotFound => 404,
            ErrorType.Conflict => 409,
            ErrorType.Unauthorized => 401,
            ErrorType.Forbidden => 403,
            ErrorType.ServiceUnavailable => 503,
            _ => 500,
        };
}
