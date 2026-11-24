using System.Net.Http.Headers;
using System.Text;
using Communication.Infrastructure.Settings;
using Core.Application.Abstractions;
using Core.Application.Emails;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Communication.Infrastructure.Services;

/// <summary>
/// Twilio SMS sender implementation using per-request Basic authorization headers
/// and masked recipient phone logging.
/// </summary>
public sealed class TwilioSmsSender : ISmsSender
{
    private readonly HttpClient _httpClient;
    private readonly SmsSettings _settings;
    private readonly ILogger<TwilioSmsSender> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="TwilioSmsSender"/> class.
    /// </summary>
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

    /// <inheritdoc />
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

        using var content = new FormUrlEncodedContent(
            [
                new KeyValuePair<string, string>("To", phoneNumber),
                new KeyValuePair<string, string>("From", _settings.FromNumber ?? ""),
                new KeyValuePair<string, string>("Body", message),
            ]
        );

        using var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = content };
        request.Headers.Authorization = new AuthenticationHeaderValue(
            "Basic",
            Convert.ToBase64String(
                Encoding.ASCII.GetBytes($"{_settings.AccountSid}:{_settings.AuthToken}")
            )
        );

        var maskedPhone = LogPiiMasker.MaskPhone(phoneNumber);
        try
        {
            using var response = await _httpClient.SendAsync(request, cancellationToken);
            response.EnsureSuccessStatusCode();
            _logger.LogInformation("SMS sent to {PhoneNumber}", maskedPhone);
        }
        catch (Exception ex)
        {
            _logger.LogError(
                "Failed to send SMS to {PhoneNumber}: {Reason}",
                maskedPhone,
                EmailHeaderSanitizer.Sanitize(ex.Message)
            );
            throw;
        }
    }
}
