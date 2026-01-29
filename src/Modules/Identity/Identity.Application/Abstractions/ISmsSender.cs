namespace Identity.Application.Abstractions;

/// <summary>
/// SMS sending service abstraction.
/// </summary>
public interface ISmsSender
{
    /// <summary>
    /// Send an SMS to the specified phone number.
    /// </summary>
    /// <param name="phoneNumber">Recipient phone number (E.164 format).</param>
    /// <param name="message">SMS message content.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task SendSmsAsync(
        string phoneNumber,
        string message,
        CancellationToken cancellationToken = default
    );
}
