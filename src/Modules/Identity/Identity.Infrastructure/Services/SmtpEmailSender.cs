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
        string recipient,
        string subject,
        string body,
        CancellationToken cancellationToken = default
    )
    {
        await SendEmailAsync(recipient, subject, body, null, null, null, cancellationToken);
    }

    public async Task SendEmailAsync(
        string recipient,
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
        message.To.Add(recipient);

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
                recipient,
                message.CC.Count,
                message.Bcc.Count,
                message.Attachments.Count,
                subject
            );
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send email to {To}", recipient);
            throw;
        }
    }

    public async Task SendTemplatedEmailAsync(
        string recipient,
        string templateName,
        IDictionary<string, string> templateData,
        CancellationToken cancellationToken = default
    )
    {
        var (subject, body) = GetTemplate(templateName, templateData);
        await SendEmailAsync(recipient, subject, body, cancellationToken);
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
                "Reset your password — SCRIPE",
                $"""
                <html>
                <body style="font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', Roboto, sans-serif; background: #f4f4f5; padding: 40px 0; margin: 0;">
                  <div style="max-width: 520px; margin: 0 auto; background: #fff; border-radius: 12px; overflow: hidden; box-shadow: 0 2px 8px rgba(0,0,0,0.06);">
                    <div style="background: linear-gradient(135deg, #6366f1, #8b5cf6); padding: 32px 24px; text-align: center;">
                      <h1 style="color: #fff; margin: 0; font-size: 22px; font-weight: 600;">Password Reset Code</h1>
                      <p style="color: rgba(255,255,255,0.85); margin: 8px 0 0; font-size: 14px;">Secure verification code</p>
                    </div>
                    <div style="padding: 32px 24px;">
                      <p style="color: #374151; font-size: 15px; line-height: 1.6; margin: 0 0 16px;">
                        Hi <strong>{userName}</strong>,
                      </p>
                      <p style="color: #374151; font-size: 15px; line-height: 1.6; margin: 0 0 24px;">
                        We received a request to reset your SCRIPE password. Use the verification code below to complete the reset process:
                      </p>
                      <div style="text-align: center; margin: 28px 0;">
                        <span style="display: inline-block; background: #f3f4f6; border: 1px dashed #cbd5e1; border-radius: 12px; color: #6366f1; font-family: monospace; font-size: 36px; font-weight: 700; letter-spacing: 8px; padding: 14px 28px; text-align: center;">{code}</span>
                      </div>
                      <p style="color: #9ca3af; font-size: 13px; margin: 24px 0 0; text-align: center;">
                        This code will expire in <strong>10 minutes</strong>. If you did not request a password reset, you can safely ignore this email — your password will not change.
                      </p>
                    </div>
                    <div style="border-top: 1px solid #e5e7eb; padding: 16px 24px; text-align: center;">
                      <p style="color: #9ca3af; font-size: 12px; margin: 0;">Sent by SCRIPE Security</p>
                    </div>
                  </div>
                </body>
                </html>
                """
            ),
            "SignupVerification" => (
                "Verify your email address — SCRIPE",
                $"""
                <html>
                <body style="font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', Roboto, sans-serif; background: #f4f4f5; padding: 40px 0; margin: 0;">
                  <div style="max-width: 520px; margin: 0 auto; background: #fff; border-radius: 12px; overflow: hidden; box-shadow: 0 2px 8px rgba(0,0,0,0.06);">
                    <div style="background: linear-gradient(135deg, #6366f1, #8b5cf6); padding: 32px 24px; text-align: center;">
                      <h1 style="color: #fff; margin: 0; font-size: 22px; font-weight: 600;">Verify Your Email</h1>
                      <p style="color: rgba(255,255,255,0.85); margin: 8px 0 0; font-size: 14px;">Welcome to SCRIPE</p>
                    </div>
                    <div style="padding: 32px 24px;">
                      <p style="color: #374151; font-size: 15px; line-height: 1.6; margin: 0 0 16px;">
                        Hi <strong>{userName}</strong>,
                      </p>
                      <p style="color: #374151; font-size: 15px; line-height: 1.6; margin: 0 0 24px;">
                        Thank you for starting your signup request with SCRIPE. To verify your email address, please use the 6-digit verification code below:
                      </p>
                      <div style="text-align: center; margin: 28px 0;">
                        <span style="display: inline-block; background: #f3f4f6; border: 1px dashed #cbd5e1; border-radius: 12px; color: #6366f1; font-family: monospace; font-size: 36px; font-weight: 700; letter-spacing: 8px; padding: 14px 28px; text-align: center;">{code}</span>
                      </div>
                      <p style="color: #9ca3af; font-size: 13px; margin: 24px 0 0; text-align: center;">
                        This code will expire in <strong>10 minutes</strong>. If you did not make this request, you can safely ignore this email.
                      </p>
                    </div>
                    <div style="border-top: 1px solid #e5e7eb; padding: 16px 24px; text-align: center;">
                      <p style="color: #9ca3af; font-size: 12px; margin: 0;">Sent by SCRIPE Security</p>
                    </div>
                  </div>
                </body>
                </html>
                """
            ),
            "AccountSetup" => BuildAccountSetupTemplate(data),
            "PaymentLink" => BuildPaymentLinkTemplate(data),
            "trial_welcome" => BuildTrialTemplate(data, "Welcome to your trial!",
                "Your trial has started. Explore all the features available in your plan and make the most of your trial period."),
            "trial_midpoint" => BuildTrialTemplate(data, "How's your trial going?",
                "You're halfway through your trial. We hope you're enjoying the experience! If you have any questions, we're here to help."),
            "trial_3days_left" => BuildTrialTemplate(data, "Your trial ends in 3 days",
                "Your trial is almost over — just 3 days left! Upgrade now to keep access to all features without interruption."),
            "trial_last_day" => BuildTrialTemplate(data, "Last day of your trial!",
                "Today is the last day of your trial. Upgrade now to continue with full access. Your data will be preserved when you upgrade."),
            "trial_expired" => BuildTrialTemplate(data, "Your trial has ended",
                "Your trial period has ended. Don't worry — your data is safe. Upgrade anytime to restore full access to all features."),
            "trial_reengagement" => BuildTrialTemplate(data, "We miss you!",
                "It's been a while since your trial ended. We've been adding new features and would love to have you back. Check out what's new!"),
            "MagicLinkLogin" => BuildMagicLinkTemplate(data),
            "PasswordResetMagicLink" => BuildPasswordResetMagicLinkTemplate(data),
            _ => ("Notification", $"You have a notification from SCRIPE. Reference: {code}"),
        };
    }

    private static (string Subject, string Body) BuildMagicLinkTemplate(
        IDictionary<string, string> data)
    {
        var userName = data.TryGetValue("UserName", out var name) ? name : "User";
        var magicLinkUrl = data.TryGetValue("MagicLinkUrl", out var url) ? url : "#";
        var expiryMinutes = data.TryGetValue("ExpiryMinutes", out var exp) ? exp : "10";
        var workspaceCount = data.TryGetValue("WorkspaceCount", out var count) ? count : "1";

        var workspaceText = int.TryParse(workspaceCount, out var wc) && wc > 1
            ? $"access your {wc} workspaces"
            : "sign in to your workspace";

        return (
            "Your Magic Sign-In Link",
            $"""
            <html>
            <body style="font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', Roboto, sans-serif; background: #f4f4f5; padding: 40px 0; margin: 0;">
              <div style="max-width: 520px; margin: 0 auto; background: #fff; border-radius: 12px; overflow: hidden; box-shadow: 0 2px 8px rgba(0,0,0,0.06);">
                <div style="background: linear-gradient(135deg, #6366f1, #8b5cf6); padding: 32px 24px; text-align: center;">
                  <h1 style="color: #fff; margin: 0; font-size: 22px; font-weight: 600;">Sign In with Magic Link</h1>
                  <p style="color: rgba(255,255,255,0.85); margin: 8px 0 0; font-size: 14px;">Instant passwordless authentication</p>
                </div>
                <div style="padding: 32px 24px;">
                  <p style="color: #374151; font-size: 15px; line-height: 1.6; margin: 0 0 16px;">
                    Hi <strong>{userName}</strong>,
                  </p>
                  <p style="color: #374151; font-size: 15px; line-height: 1.6; margin: 0 0 24px;">
                    We received a request to sign in to SCRIPE using a magic link. Click the button below to {workspaceText} instantly.
                  </p>
                  <div style="text-align: center; margin: 0 0 24px;">
                    <a href="{magicLinkUrl}" style="display: inline-block; background: linear-gradient(135deg, #6366f1, #8b5cf6); color: #fff; text-decoration: none; padding: 14px 32px; border-radius: 8px; font-size: 15px; font-weight: 600;">
                      Sign In Instantly
                    </a>
                  </div>
                  <div style="background: #f9fafb; border: 1px solid #e5e7eb; border-radius: 8px; padding: 16px; margin: 0 0 24px;">
                    <p style="color: #6b7280; font-size: 13px; margin: 0 0 4px;">If the button doesn't work, copy this link:</p>
                    <p style="color: #6366f1; font-size: 12px; margin: 0; word-break: break-all;">{magicLinkUrl}</p>
                  </div>
                  <p style="color: #9ca3af; font-size: 13px; margin: 0; text-align: center;">
                    This link will expire in <strong>{expiryMinutes} minutes</strong> and can only be used once. If you did not make this request, you can safely ignore this email.
                  </p>
                </div>
                <div style="border-top: 1px solid #e5e7eb; padding: 16px 24px; text-align: center;">
                  <p style="color: #9ca3af; font-size: 12px; margin: 0;">Sent by SCRIPE Security</p>
                </div>
              </div>
            </body>
            </html>
            """
        );
    }

    private static (string Subject, string Body) BuildPaymentLinkTemplate(
        IDictionary<string, string> data)
    {
        var tenantName = data.TryGetValue("TenantName", out var tn) ? tn : "Your Organization";
        var editionName = data.TryGetValue("EditionName", out var en) ? en : "Subscription";
        var paymentUrl = data.TryGetValue("PaymentUrl", out var pu) ? pu : "#";
        var amount = data.TryGetValue("Amount", out var am) ? am : "—";
        var currency = data.TryGetValue("Currency", out var cu) ? cu : "USD";
        var billingCycle = data.TryGetValue("BillingCycle", out var bc) ? bc : "Monthly";
        // Note: QR code is intentionally NOT included in email templates.
        // Base64 data URIs are blocked by Gmail, Outlook, Apple Mail, and most clients.
        // QR codes are still available via the API response for in-app display.

        return (
            $"Complete your payment — {editionName}",
            $"""
            <html>
            <body style="font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', Roboto, sans-serif; background: #f4f4f5; padding: 40px 0; margin: 0;">
              <div style="max-width: 560px; margin: 0 auto; background: #fff; border-radius: 12px; overflow: hidden; box-shadow: 0 2px 8px rgba(0,0,0,0.06);">
                <div style="background: linear-gradient(135deg, #0ea5e9, #6366f1); padding: 32px 24px; text-align: center;">
                  <h1 style="color: #fff; margin: 0; font-size: 22px; font-weight: 600;">Payment Required</h1>
                  <p style="color: rgba(255,255,255,0.85); margin: 8px 0 0; font-size: 14px;">Complete your subscription setup</p>
                </div>
                <div style="padding: 32px 24px;">
                  <p style="color: #374151; font-size: 15px; line-height: 1.6; margin: 0 0 24px;">
                    Hi,<br/>A subscription to <strong>{editionName}</strong> has been set up for <strong>{tenantName}</strong>. Please complete the payment to activate your plan.
                  </p>

                  <div style="background: #f9fafb; border: 1px solid #e5e7eb; border-radius: 10px; padding: 20px; margin: 0 0 24px;">
                    <table style="width: 100%; border-collapse: collapse;">
                      <tr>
                        <td style="color: #6b7280; font-size: 13px; padding: 6px 0;">Plan</td>
                        <td style="color: #111827; font-size: 14px; font-weight: 600; text-align: right; padding: 6px 0;">{editionName}</td>
                      </tr>
                      <tr>
                        <td style="color: #6b7280; font-size: 13px; padding: 6px 0;">Billing Cycle</td>
                        <td style="color: #111827; font-size: 14px; font-weight: 600; text-align: right; padding: 6px 0;">{billingCycle}</td>
                      </tr>
                      <tr>
                        <td style="color: #6b7280; font-size: 13px; padding: 6px 0;">Amount</td>
                        <td style="color: #111827; font-size: 18px; font-weight: 700; text-align: right; padding: 6px 0;">{amount} {currency}</td>
                      </tr>
                    </table>
                  </div>

                  <div style="text-align: center; margin: 0 0 24px;">
                    <a href="{paymentUrl}" style="display: inline-block; background: linear-gradient(135deg, #0ea5e9, #6366f1); color: #fff; text-decoration: none; padding: 14px 40px; border-radius: 8px; font-size: 16px; font-weight: 600;">
                      Complete Payment
                    </a>
                  </div>

                  <div style="background: #f9fafb; border: 1px solid #e5e7eb; border-radius: 8px; padding: 14px; margin: 0 0 16px;">
                    <p style="color: #6b7280; font-size: 12px; margin: 0 0 4px;">If the button doesn't work, copy this link:</p>
                    <p style="color: #6366f1; font-size: 11px; margin: 0; word-break: break-all;">{paymentUrl}</p>
                </div>
                <div style="border-top: 1px solid #e5e7eb; padding: 16px 24px; text-align: center;">
                  <p style="color: #9ca3af; font-size: 12px; margin: 0;">This is an automated payment notification from SCRIPE. If you didn't expect this email, please contact your administrator.</p>
                </div>
              </div>
            </body>
            </html>
            """
        );
    }

    private static (string Subject, string Body) BuildTrialTemplate(
        IDictionary<string, string> data,
        string headline,
        string message)
    {
        var editionName = data.TryGetValue("EditionName", out var en) ? en : "Trial Plan";
        var daysRemaining = data.TryGetValue("DaysRemaining", out var dr) ? dr : "—";
        var trialEndDate = data.TryGetValue("TrialEndDate", out var ted) ? ted : "soon";

        return (
            headline,
            $"""
            <html>
            <body style="font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', Roboto, sans-serif; background: #f4f4f5; padding: 40px 0; margin: 0;">
              <div style="max-width: 520px; margin: 0 auto; background: #fff; border-radius: 12px; overflow: hidden; box-shadow: 0 2px 8px rgba(0,0,0,0.06);">
                <div style="background: linear-gradient(135deg, #f59e0b, #ef4444); padding: 32px 24px; text-align: center;">
                  <h1 style="color: #fff; margin: 0; font-size: 22px; font-weight: 600;">{headline}</h1>
                </div>
                <div style="padding: 32px 24px;">
                  <p style="color: #374151; font-size: 15px; line-height: 1.6; margin: 0 0 16px;">{message}</p>
                  <div style="background: #f9fafb; border: 1px solid #e5e7eb; border-radius: 8px; padding: 16px; margin: 0 0 24px;">
                    <table style="width: 100%; border-collapse: collapse;">
                      <tr>
                        <td style="color: #6b7280; font-size: 13px; padding: 4px 0;">Plan</td>
                        <td style="color: #111827; font-size: 14px; font-weight: 600; text-align: right; padding: 4px 0;">{editionName}</td>
                      </tr>
                      <tr>
                        <td style="color: #6b7280; font-size: 13px; padding: 4px 0;">Days Remaining</td>
                        <td style="color: #111827; font-size: 14px; font-weight: 600; text-align: right; padding: 4px 0;">{daysRemaining}</td>
                      </tr>
                      <tr>
                        <td style="color: #6b7280; font-size: 13px; padding: 4px 0;">Trial Ends</td>
                        <td style="color: #111827; font-size: 14px; font-weight: 600; text-align: right; padding: 4px 0;">{trialEndDate}</td>
                      </tr>
                    </table>
                  </div>
                  <p style="color: #9ca3af; font-size: 13px; text-align: center; margin: 0;">Contact your administrator to upgrade your plan.</p>
                </div>
                <div style="border-top: 1px solid #e5e7eb; padding: 16px 24px; text-align: center;">
                  <p style="color: #9ca3af; font-size: 12px; margin: 0;">Sent by SCRIPE</p>
                </div>
              </div>
            </body>
            </html>
            """
        );
    }

    private static (string Subject, string Body) BuildPasswordResetMagicLinkTemplate(
        IDictionary<string, string> data)
    {
        var userName = data.TryGetValue("UserName", out var name) ? name : "User";
        var resetLink = data.TryGetValue("ResetLink", out var rl) ? rl : "#";
        var expiryMinutes = data.TryGetValue("ExpiresInMinutes", out var exp) ? exp : "10";

        return (
            "Reset your password — SCRIPE",
            $"""
            <html>
            <body style="font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', Roboto, sans-serif; background: #f4f4f5; padding: 40px 0; margin: 0;">
              <div style="max-width: 520px; margin: 0 auto; background: #fff; border-radius: 12px; overflow: hidden; box-shadow: 0 2px 8px rgba(0,0,0,0.06);">
                <div style="background: linear-gradient(135deg, #ef4444, #f97316); padding: 32px 24px; text-align: center;">
                  <h1 style="color: #fff; margin: 0; font-size: 22px; font-weight: 600;">Password Reset Request</h1>
                  <p style="color: rgba(255,255,255,0.85); margin: 8px 0 0; font-size: 14px;">Secure one-click reset link</p>
                </div>
                <div style="padding: 32px 24px;">
                  <p style="color: #374151; font-size: 15px; line-height: 1.6; margin: 0 0 16px;">
                    Hi <strong>{userName}</strong>,
                  </p>
                  <p style="color: #374151; font-size: 15px; line-height: 1.6; margin: 0 0 24px;">
                    We received a request to reset your SCRIPE password. Click the button below to create a new password.
                  </p>
                  <div style="text-align: center; margin: 0 0 24px;">
                    <a href="{resetLink}" style="display: inline-block; background: linear-gradient(135deg, #ef4444, #f97316); color: #fff; text-decoration: none; padding: 14px 32px; border-radius: 8px; font-size: 15px; font-weight: 600;">
                      Reset My Password
                    </a>
                  </div>
                  <div style="background: #f9fafb; border: 1px solid #e5e7eb; border-radius: 8px; padding: 16px; margin: 0 0 24px;">
                    <p style="color: #6b7280; font-size: 13px; margin: 0 0 4px;">If the button doesn't work, copy this link:</p>
                    <p style="color: #ef4444; font-size: 12px; margin: 0; word-break: break-all;">{resetLink}</p>
                  </div>
                  <p style="color: #9ca3af; font-size: 13px; margin: 0; text-align: center;">
                    This link will expire in <strong>{expiryMinutes} minutes</strong> and can only be used once. If you didn't request a password reset, you can safely ignore this email — your password will not change.
                  </p>
                </div>
                <div style="border-top: 1px solid #e5e7eb; padding: 16px 24px; text-align: center;">
                  <p style="color: #9ca3af; font-size: 12px; margin: 0;">Sent by SCRIPE Security</p>
                </div>
              </div>
            </body>
            </html>
            """
        );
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
