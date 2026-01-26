namespace Core.Application.Common;

/// <summary>
/// Represents an error with a code and message. Used with Result pattern.
/// </summary>
public sealed record Error(string Code, string Message, ErrorType Type = ErrorType.Failure)
{
    /// <summary>
    /// Represents no error (success state)
    /// </summary>
    public static readonly Error None = new(string.Empty, string.Empty, ErrorType.Failure);

    /// <summary>
    /// Represents a null value error
    /// </summary>
    public static readonly Error NullValue = new(
        "Error.NullValue",
        "A null value was provided",
        ErrorType.Validation
    );

    // Common error factories
    public static Error NotFound(string entity, object id) =>
        new($"{entity}.NotFound", $"{entity} with ID '{id}' was not found", ErrorType.NotFound);

    public static Error NotFound(string entity) =>
        new($"{entity}.NotFound", $"{entity} was not found", ErrorType.NotFound);

    public static Error Conflict(string message) =>
        new("Error.Conflict", message, ErrorType.Conflict);

    public static Error Validation(string message) =>
        new("Error.Validation", message, ErrorType.Validation);

    public static Error Unauthorized(string message = "Unauthorized access") =>
        new("Error.Unauthorized", message, ErrorType.Unauthorized);

    public static Error Forbidden(string message = "Access forbidden") =>
        new("Error.Forbidden", message, ErrorType.Forbidden);

    public static Error Problem(string message) => new("Error.Problem", message, ErrorType.Failure);
}
