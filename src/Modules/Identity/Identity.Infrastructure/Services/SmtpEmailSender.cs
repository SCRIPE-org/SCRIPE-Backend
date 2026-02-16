using System.Net;
using System.Net.Mail;
using Core.Application.Abstractions;
using Identity.Infrastructure.Settings;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Identity.Infrastructure.Services;

/// <summary>
/// SMTP email sender implementation.
/// </summary>
public sealed class SmtpEmailSender : IEmailSender
{
    private readonly EmailSettings _settings;
    private readonly ILogger<SmtpEmailSender> _logger;

    public SmtpEmailSender(IOptions<EmailSettings> settings, ILogger<SmtpEmailSender> logger)
    {
        _settings = settings.Value;
        _logger = logger;
    }

    public async Task SendEmailAsync(
        string to,
        string subject,
        string body,
        CancellationToken cancellationToken = default
    )
    {
        await SendEmailAsync(to, subject, body, null, null, null, cancellationToken);
    }

    public async Task SendEmailAsync(
        string to,
        string subject,
        string body,
        IEnumerable<string>? cc,
        IEnumerable<string>? bcc,
        IEnumerable<EmailAttachment>? attachments = null,
        CancellationToken cancellationToken = default
    )
    {
        using var client = new SmtpClient(_settings.Host, _settings.Port)
        {
            EnableSsl = _settings.EnableSsl,
            Credentials = new NetworkCredential(_settings.User, _settings.Pass),
        };

        var message = new MailMessage
        {
            From = new MailAddress(_settings.FromEmail, _settings.FromName),
            Subject = subject,
            Body = body,
            IsBodyHtml = true,
        };
        message.To.Add(to);

        // Add CC recipients
        if (cc != null)
        {
            foreach (var addr in cc)
            {
                if (!string.IsNullOrWhiteSpace(addr))
                    message.CC.Add(addr.Trim());
            }
        }

        // Add BCC recipients
        if (bcc != null)
        {
            foreach (var addr in bcc)
            {
                if (!string.IsNullOrWhiteSpace(addr))
                    message.Bcc.Add(addr.Trim());
            }
        }

        // Add attachments
        if (attachments != null)
        {
            foreach (var att in attachments)
            {
                var stream = new MemoryStream(att.Content);
                message.Attachments.Add(new Attachment(stream, att.FileName, att.ContentType));
            }
        }

        try
        {
            await client.SendMailAsync(message, cancellationToken);
            _logger.LogInformation(
                "Email sent to {To} (CC: {CcCount}, BCC: {BccCount}, Attachments: {AttCount}) with subject: {Subject}",
                to,
                message.CC.Count,
                message.Bcc.Count,
                message.Attachments.Count,
                subject
            );
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send email to {To}", to);
            throw;
        }
    }

    public async Task SendTemplatedEmailAsync(
        string to,
        string templateName,
        IDictionary<string, string> templateData,
        CancellationToken cancellationToken = default
    )
    {
        var (subject, body) = GetTemplate(templateName, templateData);
        await SendEmailAsync(to, subject, body, cancellationToken);
    }

    private static (string Subject, string Body) GetTemplate(
        string templateName,
        IDictionary<string, string> data
    )
    {
        var userName = data.TryGetValue("UserName", out var name) ? name : "User";
        var code = data.TryGetValue("Code", out var c) ? c : "";

        return templateName switch
        {
            "EmailVerification" => (
                "Verify your email address",
                $"""
                <html>
                <body>
                    <h2>Email Verification</h2>
                    <p>Hi {userName},</p>
                    <p>Your verification code is: <strong>{code}</strong></p>
                    <p>This code expires in 10 minutes.</p>
                </body>
                </html>
                """
            ),
            "PasswordReset" => (
                "Reset your password",
                $"""
                <html>
                <body>
                    <h2>Password Reset</h2>
                    <p>Hi {userName},</p>
                    <p>Your password reset code is: <strong>{code}</strong></p>
                    <p>This code expires in 10 minutes.</p>
                    <p>If you didn't request this, please ignore this email.</p>
                </body>
                </html>
                """
            ),
            _ => ("Notification", $"Code: {code}"),
        };
    }
}
