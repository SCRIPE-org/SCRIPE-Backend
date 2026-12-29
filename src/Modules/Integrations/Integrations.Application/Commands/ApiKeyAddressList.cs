using System.Buffers;
using System.Globalization;
using System.Net;
using System.Net.Sockets;

namespace Integrations.Application.Commands;

/// <summary>Validates the comma-separated addresses used by API key requests.</summary>
internal static class ApiKeyAddressList
{
    private static readonly SearchValues<char> AddressCharacters =
        SearchValues.Create("0123456789abcdefABCDEF:.");

    internal const string InvalidMessage =
        "Enter distinct IPv4 or IPv6 addresses or CIDR ranges separated by commas.";

    internal static bool IsValid(string? value)
    {
        // Null omits the patch. An explicit empty value retains its existing clear semantics.
        if (string.IsNullOrWhiteSpace(value))
            return true;

        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var entry in value.Split(',', StringSplitOptions.TrimEntries))
        {
            if (!seen.Add(entry) || !IsValidEntry(entry))
                return false;
        }

        return true;
    }

    private static bool IsValidEntry(ReadOnlySpan<char> entry)
    {
        var slash = entry.IndexOf('/');
        var host = slash < 0 ? entry : entry[..slash];
        if (
            host.ContainsAnyExcept(AddressCharacters)
            || !IPAddress.TryParse(host, out var address)
        )
            return false;

        // IPAddress also accepts shorthand and octal IPv4. Require the same dotted
        // decimal spelling as the editor, including IPv4 embedded in IPv6.
        if (address.AddressFamily == AddressFamily.InterNetwork)
        {
            if (!host.SequenceEqual(address.ToString()))
                return false;
        }
        else if (host.Contains('.'))
        {
            var tail = host[(host.LastIndexOf(':') + 1)..];
            if (!IPAddress.TryParse(tail, out var ipv4) || !tail.SequenceEqual(ipv4.ToString()))
                return false;
        }

        if (slash < 0)
            return true;

        var prefix = entry[(slash + 1)..];
        var maxBits = address.AddressFamily == AddressFamily.InterNetwork ? 32 : 128;
        return byte.TryParse(prefix, NumberStyles.None, CultureInfo.InvariantCulture, out var bits)
            && bits <= maxBits
            && prefix.SequenceEqual(bits.ToString(CultureInfo.InvariantCulture));
    }
}
