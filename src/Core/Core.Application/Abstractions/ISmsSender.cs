namespace Core.Application.Abstractions;

/// <summary>
/// SMS sending service abstraction.
/// </summary>
public interface ISmsSender
{
    /// <summary>
    /// Send an SMS to the specified phone number.
    /// </summary>
    /// <param name="phoneNumber">Recipient phone number.</param>
    /// <param name="message">SMS content.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task SendSmsAsync(
        string phoneNumber,
        string message,
        CancellationToken cancellationToken = default
    );
}
