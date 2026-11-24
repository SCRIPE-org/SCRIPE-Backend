using System.Security.Cryptography;
using System.Text;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Emails;
using Core.Application.Localization;
using Core.Domain.Enums;
using Identity.Application.Common;
using Identity.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace Identity.Application.Commands.Signup;

/// <summary>
/// Email, audit, subdomain, and cryptographic ref helpers for <see cref="RegisterTenantSelfServiceCommandHandler"/>.
/// </summary>
public sealed partial class RegisterTenantSelfServiceCommandHandler
{
    private async Task<Result<bool>> ValidateSubdomainAvailabilityAsync(
        string subdomain,
        CancellationToken ct
    )
    {
        if (!ReservedSubdomainPolicy.IsValidFormat(subdomain))
        {
            return Error.Validation(ErrorCodes.InvalidFormat, _l["signup.subdomainInvalidFormat"]);
        }

        if (ReservedSubdomainPolicy.IsReserved(subdomain, _configuration))
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                _l["signup.subdomainReserved", new { subdomain }]
            );
        }

        if (await _tenantRepository.CodeExistsAsync(subdomain.ToUpperInvariant(), null, ct))
        {
            return Error.Conflict(
                ErrorCodes.AlreadyExists,
                "This subdomain is already taken. Please choose another."
            );
        }

        if (
            _tenantDomainRepository is not null
            && await _tenantDomainRepository.DomainExistsAsync(
                $"{subdomain}.{_tenancySettings.PlatformDomain}",
                ct: ct
            )
        )
        {
            return Error.Conflict(
                ErrorCodes.AlreadyExists,
                "This subdomain is already taken. Please choose another."
            );
        }

        return true;
    }

    private async Task LogSecurityEventSafelyAsync(
        string eventType,
        string description,
        CancellationToken ct
    )
    {
        try
        {
            await _auditService.LogSecurityEventAsync(eventType, description, ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "Failed to persist security audit event {EventType}",
                eventType
            );
        }
    }

    private async Task QueueWelcomeEmailAsync(
        string email,
        string workspaceName,
        string firstName,
        string subdomain,
        Guid tenantId,
        string tenantCode,
        CancellationToken ct
    )
    {
        try
        {
            var trimmedWorkspace = workspaceName.Trim();
            var loginUrl =
                _urlResolver != null
                    ? await _urlResolver.GetLoginUrlAsync(tenantId, tenantCode, ct)
                    : $"https://{subdomain}.{_tenancySettings.PlatformDomain}";

            var templateData = new Dictionary<string, string>
            {
                { "TenantName", trimmedWorkspace },
                { "AdminName", firstName },
                { "Subdomain", subdomain },
                { "LoginUrl", loginUrl },
            };

            if (_emailQueue != null)
            {
                await _emailQueue.QueueEmailAsync(
                    new EmailMessage(
                        To: email,
                        Subject: $"Welcome to {trimmedWorkspace}",
                        Body: string.Empty,
                        TemplateName: "WelcomeSelfService",
                        TemplateData: templateData,
                        SenderRole: EmailSenderRole.Support
                    ),
                    ct
                );
            }
            else
            {
                await _emailSender
                    .ForRole(EmailSenderRole.Support)
                    .SendTemplatedEmailAsync(email, "WelcomeSelfService", templateData, ct);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "Failed to queue welcome email for self-service signup: {MaskedEmail}",
                LogPiiMasker.MaskEmail(email)
            );
        }
    }

    /// <summary>
    /// Generates a signed, opaque signup reference for the frontend to poll.
    /// </summary>
    private static string GenerateSignupRef(string email, string hmacKey)
    {
        var randomBytes = RandomNumberGenerator.GetBytes(32);
        var payload = Convert
            .ToBase64String(randomBytes)
            .Replace('+', '-')
            .Replace('/', '_')
            .TrimEnd('=');

        var keyBytes = Encoding.UTF8.GetBytes(hmacKey);
        var msgBytes = Encoding.UTF8.GetBytes($"{payload}:{email}");
        var sig = Convert
            .ToBase64String(HMACSHA256.HashData(keyBytes, msgBytes))
            .Replace('+', '-')
            .Replace('/', '_')
            .TrimEnd('=');

        return $"{payload}.{sig}";
    }
}
