using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.DTOs.Account;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Account;

/// <summary>
/// Query handler for <see cref="GetAccountSessionsQuery"/>.
/// </summary>
public sealed class GetAccountSessionsQueryHandler
    : IRequestHandler<GetAccountSessionsQuery, Result<AccountSessionsDto>>
{
    private readonly ICurrentUser _currentUser;
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of <see cref="GetAccountSessionsQueryHandler"/>.
    /// </summary>
    public GetAccountSessionsQueryHandler(
        ICurrentUser currentUser,
        IRefreshTokenRepository refreshTokenRepository,
        IIdEncryptionService idEncryption,
        ILocalizer localizer
    )
    {
        _currentUser = currentUser;
        _refreshTokenRepository = refreshTokenRepository;
        _idEncryption = idEncryption;
        _l = localizer;
    }

    /// <summary>
    /// Lists active sessions and refresh token workstation nodes for the current administrator.
    /// </summary>
    public async Task<Result<AccountSessionsDto>> Handle(
        GetAccountSessionsQuery request,
        CancellationToken ct
    )
    {
        if (_currentUser.Id is not Guid adminId)
            return Error.Unauthorized(ErrorCodes.Unauthorized, _l["auth.notAuthenticated"]);

        var tokens = (await _refreshTokenRepository.GetActiveByAdminIdAsync(adminId, ct)) ?? [];
        var nodes = new List<AccountSessionNodeDto>();

        var currentSidClaim = _currentUser.GetClaim("sid");
        var hasExplicitSid = Guid.TryParse(currentSidClaim, out var currentSidGuid);

        var ordered = tokens.OrderByDescending(t => t.CreatedAt).ToList();
        for (var i = 0; i < ordered.Count; i++)
        {
            var t = ordered[i];
            var isCurrent = hasExplicitSid ? t.Id == currentSidGuid : i == 0;
            var ip = !string.IsNullOrWhiteSpace(t.IpAddress)
                ? t.IpAddress
                : (_currentUser.IpAddress ?? "unknown");

            var (deviceLabel, browser, os) = ParseDeviceMetadata(t.DeviceInfo, isCurrent);
            var riskLevel = string.IsNullOrWhiteSpace(t.IpAddress) ? "Review" : "Verified";

            nodes.Add(
                new AccountSessionNodeDto(
                    _idEncryption.Encrypt(t.Id),
                    deviceLabel,
                    browser,
                    os,
                    ip,
                    null,
                    null,
                    t.CreatedAt,
                    t.ExpiresAt,
                    isCurrent,
                    riskLevel
                )
            );
        }

        var currentNodeId =
            nodes.FirstOrDefault(static n => n.IsCurrentSession)?.SessionId ?? string.Empty;
        return new AccountSessionsDto(nodes.Count, currentNodeId, nodes);
    }

    private static (string DeviceLabel, string BrowserFamily, string OsFamily) ParseDeviceMetadata(
        string? rawDeviceInfo,
        bool isCurrent
    )
    {
        var fallbackLabel = isCurrent
            ? "Current Administrator Session"
            : "Active Administrator Session";
        if (string.IsNullOrWhiteSpace(rawDeviceInfo))
        {
            return (fallbackLabel, "Unknown", "Unknown");
        }

        var trimmed = rawDeviceInfo.Trim();
        var ua = trimmed;
        string? explicitDevice = null;

        if (trimmed.StartsWith('{'))
        {
            try
            {
                using var doc = JsonDocument.Parse(trimmed);
                var root = doc.RootElement;
                if (root.TryGetProperty("device", out var d) && d.ValueKind == JsonValueKind.String)
                    explicitDevice = d.GetString();
                if (
                    root.TryGetProperty("userAgent", out var u)
                    && u.ValueKind == JsonValueKind.String
                )
                    ua = u.GetString() ?? trimmed;
                else if (
                    root.TryGetProperty("browser", out var b)
                    && b.ValueKind == JsonValueKind.String
                )
                    ua = b.GetString() ?? trimmed;
            }
            catch (JsonException)
            {
                // Fall back to User-Agent inspection on raw string.
            }
        }

        var browser = DetectBrowser(ua);
        var os = DetectOs(ua);
        var label = !string.IsNullOrWhiteSpace(explicitDevice)
            ? explicitDevice!
            : (browser != "Unknown" && os != "Unknown" ? $"{browser} on {os}" : fallbackLabel);

        return (label, browser, os);
    }

    private static string DetectBrowser(string ua)
    {
        if (
            ua.Contains("Edg/", StringComparison.OrdinalIgnoreCase)
            || ua.Contains("Edge", StringComparison.OrdinalIgnoreCase)
        )
            return "Microsoft Edge";
        if (ua.Contains("Firefox/", StringComparison.OrdinalIgnoreCase))
            return "Mozilla Firefox";
        if (
            ua.Contains("Chrome/", StringComparison.OrdinalIgnoreCase)
            && !ua.Contains("Edg/", StringComparison.OrdinalIgnoreCase)
        )
            return "Google Chrome";
        if (
            ua.Contains("Safari/", StringComparison.OrdinalIgnoreCase)
            && !ua.Contains("Chrome/", StringComparison.OrdinalIgnoreCase)
        )
            return "Apple Safari";
        if (
            ua.Contains("curl", StringComparison.OrdinalIgnoreCase)
            || ua.Contains("Postman", StringComparison.OrdinalIgnoreCase)
        )
            return "API / CLI Client";
        return "Unknown";
    }

    private static string DetectOs(string ua)
    {
        if (ua.Contains("Windows", StringComparison.OrdinalIgnoreCase))
            return "Windows";
        if (
            ua.Contains("Mac OS X", StringComparison.OrdinalIgnoreCase)
            || ua.Contains("Macintosh", StringComparison.OrdinalIgnoreCase)
        )
            return "macOS";
        if (ua.Contains("Android", StringComparison.OrdinalIgnoreCase))
            return "Android";
        if (
            ua.Contains("iPhone", StringComparison.OrdinalIgnoreCase)
            || ua.Contains("iPad", StringComparison.OrdinalIgnoreCase)
        )
            return "iOS";
        if (ua.Contains("Linux", StringComparison.OrdinalIgnoreCase))
            return "Linux";
        return "Unknown";
    }
}
