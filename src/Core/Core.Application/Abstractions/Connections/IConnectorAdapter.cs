namespace Core.Application.Abstractions.Connections;

/// <summary>
/// Versioned typed capability contract implemented by external connector adapters.
/// Callers check <see cref="ProviderKey"/>, <see cref="ContractVersion"/>, and
/// <see cref="Supports(string)"/> before fetching credentials or dispatching any operation.
/// </summary>
public interface IConnectorAdapter
{
    /// <summary>Canonical provider identifier (e.g. "stripe", "paypal", "oidc").</summary>
    string ProviderKey { get; }

    /// <summary>Semantic contract version implemented by this adapter (Major.Minor.Patch).</summary>
    string ContractVersion { get; }

    /// <summary>Explicit set of capabilities implemented by this adapter contract.</summary>
    IReadOnlySet<string> SupportedCapabilities { get; }

    /// <summary>Returns <see langword="true"/> when the adapter supports <paramref name="capability"/>.</summary>
    bool Supports(string capability);
}

/// <summary>
/// SemVer compatibility parser for <see cref="IConnectorAdapter.ContractVersion"/> checks.
/// Two versions are compatible when they share the same Major version and the adapter version
/// satisfies the minimum required Minor.Patch version.
/// </summary>
public static class ConnectorContractVersion
{
    /// <summary>
    /// Attempts to parse a strict <c>Major.Minor.Patch</c> semantic version string.
    /// </summary>
    public static bool TryParse(string? version, out Version? parsed)
    {
        parsed = null;
        if (string.IsNullOrWhiteSpace(version))
            return false;

        var parts = version.Trim().Split('.');
        if (parts.Length != 3)
            return false;

        if (
            !int.TryParse(parts[0], out var major)
            || !int.TryParse(parts[1], out var minor)
            || !int.TryParse(parts[2], out var patch)
        )
            return false;

        if (major < 0 || minor < 0 || patch < 0)
            return false;

        parsed = new Version(major, minor, patch);
        return true;
    }

    /// <summary>
    /// Returns <see langword="true"/> when <paramref name="adapterVersion"/> is a valid semver
    /// sharing the same major version and greater than or equal to <paramref name="requiredVersion"/>.
    /// </summary>
    public static bool IsCompatible(string? adapterVersion, string? requiredVersion)
    {
        if (
            !TryParse(adapterVersion, out var actual)
            || !TryParse(requiredVersion, out var required)
            || actual is null
            || required is null
        )
            return false;

        return actual.Major == required.Major && actual >= required;
    }
}
