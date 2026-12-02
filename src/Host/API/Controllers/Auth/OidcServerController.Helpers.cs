using Microsoft.AspNetCore.DataProtection;
using OpenIddict.Abstractions;

namespace API.Controllers;

/// <summary>
/// Consent CSRF ticket validation and query-string serialization helpers for <see cref="OidcServerController"/>.
/// </summary>
public sealed partial class OidcServerController
{
    private bool ValidateConsentTicket(
        string submittedTicket,
        string userId,
        string? clientId,
        string? scope
    )
    {
        if (string.IsNullOrEmpty(submittedTicket))
            return false;

        try
        {
            var decrypted = _protector.Unprotect(submittedTicket);
            var parts = decrypted.Split('|');
            if (parts.Length != 4)
                return false;

            var ticketUserId = parts[0];
            var ticketClientId = parts[1];
            var ticketScope = parts[2];
            var ticketTimestamp = long.Parse(parts[3]);

            if (ticketUserId != userId || ticketClientId != clientId || ticketScope != scope)
                return false;

            // Ticket expires after 15 minutes to prevent replay attacks window
            return DateTimeOffset.UtcNow.ToUnixTimeSeconds() - ticketTimestamp <= 900;
        }
        catch
        {
            return false;
        }
    }

    private static string BuildOidcQueryString(OpenIddictRequest request)
    {
        var parts = new List<string>();

        void Add(string key, string? value)
        {
            if (!string.IsNullOrEmpty(value))
                parts.Add($"{Uri.EscapeDataString(key)}={Uri.EscapeDataString(value)}");
        }

        Add("client_id", request.ClientId);
        Add("redirect_uri", request.RedirectUri);
        Add("response_type", request.ResponseType);
        Add("scope", request.Scope);
        Add("state", request.State);
        Add("code_challenge", request.CodeChallenge);
        Add("code_challenge_method", request.CodeChallengeMethod);
        Add("nonce", request.Nonce);
        Add("response_mode", request.ResponseMode);
        Add("prompt", request.Prompt);
        Add("login_hint", request.LoginHint);

        return string.Join("&", parts);
    }

    private static bool IsConsentDenied(IFormCollection form)
    {
        if (
            string.Equals(form["decision"].ToString(), "deny", StringComparison.OrdinalIgnoreCase)
            || string.Equals(
                form["consent_action"].ToString(),
                "deny",
                StringComparison.OrdinalIgnoreCase
            )
        )
        {
            return true;
        }

        var denyFlag = form["deny"].ToString();
        if (
            string.Equals(denyFlag, "true", StringComparison.OrdinalIgnoreCase)
            || string.Equals(denyFlag, "1", StringComparison.Ordinal)
        )
        {
            return true;
        }

        return form.ContainsKey("submit.Deny");
    }
}
