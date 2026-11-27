namespace Core.Application.Common;

/// <summary>
/// Exception thrown when a required platform capability or transport is disabled or temporarily unavailable,
/// mapped to HTTP <c>503 Service Unavailable</c> by <c>GlobalExceptionMiddleware</c>.
/// </summary>
public sealed class ServiceUnavailableException : Exception
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ServiceUnavailableException"/> class.
    /// </summary>
    /// <param name="message">Human-readable description of the unavailable service.</param>
    public ServiceUnavailableException(string message)
        : base(message) { }

    /// <summary>
    /// Initializes a new instance of the <see cref="ServiceUnavailableException"/> class.
    /// </summary>
    /// <param name="message">Human-readable description of the unavailable service.</param>
    /// <param name="innerException">The underlying exception that caused the unavailability.</param>
    public ServiceUnavailableException(string message, Exception innerException)
        : base(message, innerException) { }
}
