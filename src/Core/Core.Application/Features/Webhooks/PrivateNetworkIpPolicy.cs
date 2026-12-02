using System.Net;
using System.Net.Sockets;

namespace Core.Application.Features.Webhooks;

/// <summary>
/// Canonical classifier for private, loopback, link-local, tunnel/translation, and reserved
/// IPv4/IPv6 network ranges. Shared by structural URL validation, outbound SSRF guards, and
/// connect-time HTTP socket validation so zero range logic is duplicated across layers.
/// </summary>
public static class PrivateNetworkIpPolicy
{
    private static readonly byte[] Ipv6Ipv4CompatiblePrefix = IPAddress.IPv6Any.GetAddressBytes();
    private static readonly byte[] Ipv6Nat64WellKnownPrefix = IPAddress
        .Parse("64:ff9b::")
        .GetAddressBytes();
    private static readonly byte[] Ipv6Nat64LocalUsePrefix = IPAddress
        .Parse("64:ff9b:1::")
        .GetAddressBytes();
    private static readonly byte[] Ipv6TeredoPrefix = IPAddress.Parse("2001::").GetAddressBytes();
    private static readonly byte[] Ipv6BenchmarkingPrefix = IPAddress
        .Parse("2001:2::")
        .GetAddressBytes();
    private static readonly byte[] Ipv6OrchidV1Prefix = IPAddress
        .Parse("2001:10::")
        .GetAddressBytes();
    private static readonly byte[] Ipv6SixToFourPrefix = IPAddress
        .Parse("2002::")
        .GetAddressBytes();
    private static readonly byte[] Ipv6DiscardOnlyPrefix = IPAddress
        .Parse("100::")
        .GetAddressBytes();
    private static readonly byte[] Ipv6DummyPrefix = IPAddress
        .Parse("100:0:0:1::")
        .GetAddressBytes();
    private static readonly byte[] Ipv6DocumentationPrefix = IPAddress
        .Parse("3fff::")
        .GetAddressBytes();
    private static readonly byte[] Ipv6SegmentRoutingPrefix = IPAddress
        .Parse("5f00::")
        .GetAddressBytes();

    /// <summary>
    /// Returns <c>true</c> if <paramref name="ip"/> resolves to a non-public, loopback,
    /// link-local, metadata, tunnel/translation, documentation, or multicast/reserved range.
    /// </summary>
    public static bool IsPrivateOrReservedIp(IPAddress ip)
    {
        if (ip.IsIPv4MappedToIPv6)
            return IsPrivateOrReservedIp(ip.MapToIPv4());

        var bytes = ip.GetAddressBytes();
        if (ip.AddressFamily == AddressFamily.InterNetwork && bytes.Length == 4)
        {
            return IsPrivateOrReservedIpv4(bytes);
        }

        if (ip.AddressFamily == AddressFamily.InterNetworkV6)
        {
            return IsPrivateOrReservedIpv6(ip, bytes);
        }

        return false;
    }

    private static bool IsPrivateOrReservedIpv4(byte[] bytes)
    {
        if (bytes[0] == 10)
            return true; // 10.0.0.0/8
        if (bytes[0] == 100 && bytes[1] >= 64 && bytes[1] <= 127)
            return true; // 100.64.0.0/10 shared space
        if (bytes[0] == 172 && bytes[1] >= 16 && bytes[1] <= 31)
            return true; // 172.16.0.0/12
        if (bytes[0] == 192 && bytes[1] == 168)
            return true; // 192.168.0.0/16
        if (bytes[0] == 192 && bytes[1] == 0 && bytes[2] == 0)
            return true; // 192.0.0.0/24 special purpose
        if (bytes[0] == 192 && bytes[1] == 0 && bytes[2] == 2)
            return true; // 192.0.2.0/24 documentation
        if (bytes[0] == 198 && bytes[1] >= 18 && bytes[1] <= 19)
            return true; // 198.18.0.0/15 benchmarking
        if (bytes[0] == 198 && bytes[1] == 51 && bytes[2] == 100)
            return true; // 198.51.100.0/24 documentation
        if (bytes[0] == 203 && bytes[1] == 0 && bytes[2] == 113)
            return true; // 203.0.113.0/24 documentation
        if (bytes[0] == 127)
            return true; // 127.0.0.0/8
        if (bytes[0] == 169 && bytes[1] == 254)
            return true; // 169.254.0.0/16 (link-local + cloud metadata)
        if (bytes[0] == 0)
            return true; // 0.0.0.0/8
        if (bytes[0] >= 224)
            return true; // multicast, reserved, and limited broadcast

        return false;
    }

    private static bool IsPrivateOrReservedIpv6(IPAddress ip, byte[] bytes)
    {
        if (
            ip.Equals(IPAddress.IPv6Any)
            || IPAddress.IsLoopback(ip)
            || ip.IsIPv6LinkLocal
            || ip.IsIPv6SiteLocal
            || ip.IsIPv6UniqueLocal
            || ip.IsIPv6Multicast
        )
            return true;

        if (
            HasIpv6Prefix(bytes, Ipv6Ipv4CompatiblePrefix, 96)
            || HasIpv6Prefix(bytes, Ipv6Nat64LocalUsePrefix, 48)
            || HasIpv6Prefix(bytes, Ipv6TeredoPrefix, 32)
            || HasIpv6Prefix(bytes, Ipv6BenchmarkingPrefix, 48)
            || HasIpv6Prefix(bytes, Ipv6OrchidV1Prefix, 28)
            || HasIpv6Prefix(bytes, Ipv6SixToFourPrefix, 16)
            || HasIpv6Prefix(bytes, Ipv6DiscardOnlyPrefix, 64)
            || HasIpv6Prefix(bytes, Ipv6DummyPrefix, 64)
            || HasIpv6Prefix(bytes, Ipv6DocumentationPrefix, 20)
            || HasIpv6Prefix(bytes, Ipv6SegmentRoutingPrefix, 16)
        )
            return true;

        if (
            HasIpv6Prefix(bytes, Ipv6Nat64WellKnownPrefix, 96)
            && IsPrivateOrReservedIp(new IPAddress(bytes.AsSpan(12, 4)))
        )
            return true;

        if (bytes[0] == 0x20 && bytes[1] == 0x01 && bytes[2] == 0x0d && bytes[3] == 0xb8)
            return true;

        return false;
    }

    private static bool HasIpv6Prefix(byte[] address, byte[] prefix, int prefixLength)
    {
        var fullBytes = prefixLength / 8;
        if (!address.AsSpan(0, fullBytes).SequenceEqual(prefix.AsSpan(0, fullBytes)))
            return false;

        var remainingBits = prefixLength % 8;
        if (remainingBits == 0)
            return true;

        var mask = (byte)(0xFF << (8 - remainingBits));
        return (address[fullBytes] & mask) == (prefix[fullBytes] & mask);
    }
}
