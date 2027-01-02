using System.Buffers;
using System.Globalization;
using System.Net;
using System.Net.Sockets;

namespace Integrations.Application.Commands;

/// <summary>Validates the comma-separated addresses used by API key requests.</summary>
public static class ApiKeyAddressList
{
    private static readonly SearchValues<char> AddressCharacters =
        SearchValues.Create("0123456789abcdefABCDEF:.");

    internal const string InvalidMessage =
        "Enter distinct IPv4 or IPv6 addresses or CIDR ranges separated by commas.";

    internal static bool IsValid(string? value) => TryMatch(value, null, out _);

    /// <summary>Checks a stored allowlist with the same rules used on create and update.</summary>
    public static bool Allows(string? value, IPAddress? caller) =>
        TryMatch(value, caller, out var allowed) && allowed;

    private static bool TryMatch(string? value, IPAddress? caller, out bool allowed)
    {
        // Null omits the patch. An explicit empty value retains its existing clear semantics.
        if (string.IsNullOrWhiteSpace(value))
        {
            allowed = true;
            return true;
        }

        allowed = false;

        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var entry in value.Split(',', StringSplitOptions.TrimEntries))
        {
            // Even after a match, a malformed stored rule must invalidate the whole list.
            if (!seen.Add(entry) || !TryParseEntry(entry, out var network))
                return false;

            if (caller is not null && caller.AddressFamily == network.BaseAddress.AddressFamily)
                allowed |= network.Contains(caller);
        }

        return true;
    }

    private static bool TryParseEntry(ReadOnlySpan<char> entry, out IPNetwork network)
    {
        network = default;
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

        var maxBits = address.AddressFamily == AddressFamily.InterNetwork ? 32 : 128;
        var length = maxBits;
        if (slash >= 0)
        {
            var prefix = entry[(slash + 1)..];
            if (
                !int.TryParse(prefix, NumberStyles.None, CultureInfo.InvariantCulture, out length)
                || length > maxBits
                || !prefix.SequenceEqual(length.ToString(CultureInfo.InvariantCulture))
            )
                return false;
        }

        network = new IPNetwork(address, length);
        return true;
    }
}
