

namespace Entitlements.Application.Exceptions;

/// <summary>
/// Application-level exception for Stripe Connect operation failures.
/// Wraps the Stripe SDK's StripeException at the Infrastructure boundary
/// so the Application layer never depends on the Stripe.net NuGet package.
/// </summary>
public sealed class StripeConnectException : Exception
{
    /// <summary>Stripe error code (e.g. "account_invalid", "platform_not_connected"), if available.</summary>
    public string? ErrorCode { get; }

    public StripeConnectException(string message, string? errorCode = null, Exception? inner = null)
        : base(message, inner)
    {
        ErrorCode = errorCode;
    }
}
