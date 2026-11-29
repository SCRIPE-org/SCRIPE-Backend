namespace Core.Application.Common;

/// <summary>
/// Represents the ErrorType type.
/// </summary>
public enum ErrorType
{
    Failure = 0,
    Validation = 1,
    NotFound = 2,
    Conflict = 3,
    Unauthorized = 4,
    Forbidden = 5,
    ServiceUnavailable = 6,
}
