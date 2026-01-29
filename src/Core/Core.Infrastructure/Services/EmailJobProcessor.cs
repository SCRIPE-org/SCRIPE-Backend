using Core.Application.Abstractions;
using Hangfire;

namespace Core.Infrastructure.Services;

/// <summary>
/// Email job processor for Hangfire.
/// This class handles email sending as background jobs.
/// </summary>
public class EmailJobProcessor
{
    private readonly IEmailSender _emailSender;

    public EmailJobProcessor(IEmailSender emailSender)
    {
        _emailSender = emailSender;
    }

    /// <summary>
    /// Send email - called by Hangfire
    /// </summary>
    [AutomaticRetry(Attempts = 3, DelaysInSeconds = [10, 60, 300])]
    public async Task SendEmailAsync(string to, string subject, string body)
    {
        await _emailSender.SendEmailAsync(to, subject, body);
    }

    /// <summary>
    /// Send templated email - called by Hangfire
    /// </summary>
    [AutomaticRetry(Attempts = 3, DelaysInSeconds = [10, 60, 300])]
    public async Task SendTemplatedEmailAsync(
        string to,
        string templateName,
        Dictionary<string, string> placeholders)
    {
        await _emailSender.SendTemplatedEmailAsync(to, templateName, placeholders);
    }
}

