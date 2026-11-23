using System.Net.Http.Json;
using Communication.Infrastructure.Settings;
using Core.Application.Abstractions;
using Core.Application.Emails;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Communication.Infrastructure.Services;

/// <summary>
/// Twilio SMS sender implementation.
/// </summary>
public sealed class TwilioSmsSender : ISmsSender
{
    private readonly HttpClient _httpClient;
    private readonly SmsSettings _settings;
    private readonly ILogger<TwilioSmsSender> _logger;

    public TwilioSmsSender(
        HttpClient httpClient,
        IOptions<SmsSettings> settings,
        ILogger<TwilioSmsSender> logger
    )
    {
        _httpClient = httpClient;
        _settings = settings.Value;
        _logger = logger;
    }

    public async Task SendSmsAsync(
        string phoneNumber,
        string message,
        CancellationToken cancellationToken = default
    )
    {
        if (string.IsNullOrEmpty(_settings.AccountSid) || string.IsNullOrEmpty(_settings.AuthToken))
        {
            _logger.LogWarning("Twilio credentials not configured");
            return;
        }

        var url =
            $"https://api.twilio.com/2010-04-01/Accounts/{_settings.AccountSid}/Messages.json";

        var content = new FormUrlEncodedContent(
            new[]
            {
                new KeyValuePair<string, string>("To", phoneNumber),
                new KeyValuePair<string, string>("From", _settings.FromNumber ?? ""),
                new KeyValuePair<string, string>("Body", message),
            }
        );

        _httpClient.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue(
                "Basic",
                Convert.ToBase64String(
                    System.Text.Encoding.ASCII.GetBytes(
                        $"{_settings.AccountSid}:{_settings.AuthToken}"
                    )
                )
            );

        var safePhone = EmailHeaderSanitizer.Sanitize(phoneNumber);
        try
        {
            var response = await _httpClient.PostAsync(url, content, cancellationToken);
            response.EnsureSuccessStatusCode();
            _logger.LogInformation("SMS sent to {PhoneNumber}", safePhone);
        }
        catch (Exception ex)
        {
            _logger.LogError(
                "Failed to send SMS to {PhoneNumber}: {Reason}",
                safePhone,
                EmailHeaderSanitizer.Sanitize(ex.Message)
            );
            throw;
        }
    }
}
