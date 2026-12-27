using System.Text.Json;

namespace Identity.Application.Tests;

internal static class CustomerAccountAuditDetails
{
    public static bool Identifies(string? details, Guid customerAccountId)
    {
        if (details is null)
            return false;

        using var document = JsonDocument.Parse(details);
        var metadata = document.RootElement;
        return metadata.TryGetProperty("CustomerAccountId", out var id)
            && id.GetGuid() == customerAccountId
            && !metadata.TryGetProperty("UserId", out _);
    }
}
