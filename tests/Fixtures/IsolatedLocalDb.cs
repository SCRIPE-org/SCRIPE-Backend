using Microsoft.Data.SqlClient;

namespace TestCommon.Persistence;

/// <summary>Only the per-run LocalDB instance and catalog with the same random suffix form a test target.</summary>
internal static class IsolatedLocalDb
{
    public static bool IsMatch(SqlConnectionStringBuilder connection, string module)
    {
        var prefix = $@"(localdb)\Scripe{module}_";
        if (!connection.DataSource.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            return false;

        var suffix = connection.DataSource[prefix.Length..];
        return Guid.TryParseExact(suffix, "N", out var id)
            && id != Guid.Empty
            && id.ToString("N") == suffix
            && connection.InitialCatalog
                == $"SCRIPE_SHARED_SF_{module.ToUpperInvariant()}_SQLSERVER_TEST_{suffix}"
            && UsesLocalAuthentication(connection);
    }

    public static bool UsesLocalAuthentication(SqlConnectionStringBuilder connection) =>
        connection.IntegratedSecurity
        && connection.Authentication == SqlAuthenticationMethod.NotSpecified
        && connection.UserID.Length == 0
        && connection.Password.Length == 0
        && connection.FailoverPartner.Length == 0
        && connection.AttachDBFilename.Length == 0;
}
