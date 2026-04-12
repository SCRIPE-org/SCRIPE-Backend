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
            "AccountSetup" => BuildAccountSetupTemplate(data),
            _ => ("Notification", $"Code: {code}"),
        };
    }

    private static (string Subject, string Body) BuildAccountSetupTemplate(
        IDictionary<string, string> data)
    {
        var tenantName = data.TryGetValue("TenantName", out var tn) ? tn : "Your Organization";
        var username = data.TryGetValue("Username", out var un) ? un : "admin";
        var setupUrl = data.TryGetValue("SetupUrl", out var su) ? su : "#";
        var expiryHours = data.TryGetValue("ExpiryHours", out var eh) ? eh : "24";

        return (
            $"Set up your account — {tenantName}",
            $"""
            <html>
            <body style="font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', Roboto, sans-serif; background: #f4f4f5; padding: 40px 0;">
              <div style="max-width: 520px; margin: 0 auto; background: #fff; border-radius: 12px; overflow: hidden; box-shadow: 0 2px 8px rgba(0,0,0,0.06);">
                <div style="background: linear-gradient(135deg, #6366f1, #8b5cf6); padding: 32px 24px; text-align: center;">
                  <h1 style="color: #fff; margin: 0; font-size: 22px; font-weight: 600;">Welcome to {tenantName}</h1>
                  <p style="color: rgba(255,255,255,0.85); margin: 8px 0 0; font-size: 14px;">Your administrator account is ready to be activated</p>
                </div>
                <div style="padding: 32px 24px;">
                  <p style="color: #374151; font-size: 15px; line-height: 1.6; margin: 0 0 16px;">
                    Hi <strong>{username}</strong>,
                  </p>
                  <p style="color: #374151; font-size: 15px; line-height: 1.6; margin: 0 0 24px;">
                    An administrator account has been created for you. Click the button below to set your password and activate your account.
                  </p>
                  <div style="text-align: center; margin: 0 0 24px;">
                    <a href="{setupUrl}" style="display: inline-block; background: linear-gradient(135deg, #6366f1, #8b5cf6); color: #fff; text-decoration: none; padding: 14px 32px; border-radius: 8px; font-size: 15px; font-weight: 600;">
                      Activate My Account
                    </a>
                  </div>
                  <div style="background: #f9fafb; border: 1px solid #e5e7eb; border-radius: 8px; padding: 16px; margin: 0 0 24px;">
                    <p style="color: #6b7280; font-size: 13px; margin: 0 0 4px;">If the button doesn't work, copy this link:</p>
                    <p style="color: #6366f1; font-size: 12px; margin: 0; word-break: break-all;">{setupUrl}</p>
                  </div>
                  <p style="color: #9ca3af; font-size: 13px; margin: 0; text-align: center;">
                    This link expires in <strong>{expiryHours} hours</strong>. If it expires, your administrator can resend the invitation.
                  </p>
                </div>
                <div style="border-top: 1px solid #e5e7eb; padding: 16px 24px; text-align: center;">
                  <p style="color: #9ca3af; font-size: 12px; margin: 0;">If you didn't expect this email, you can safely ignore it.</p>
                </div>
              </div>
            </body>
            </html>
            """
        );
    }
}
