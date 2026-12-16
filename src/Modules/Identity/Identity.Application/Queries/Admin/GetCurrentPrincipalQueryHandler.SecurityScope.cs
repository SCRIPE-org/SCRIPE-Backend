using System.Security.Cryptography;
using System.Text;

namespace Identity.Application.Queries.Admin;

public sealed partial class GetCurrentPrincipalQueryHandler
{
    private string ComputePrincipalContextFingerprint()
    {
        if (!_currentUser.IsPersonalAccessToken && !_currentUser.IsMembershipContext)
        {
            return string.Empty;
        }

        var builder = new StringBuilder();

        if (_currentUser.IsMembershipContext && _currentUser.Roles is { } rawRoles)
        {
            foreach (
                var role in rawRoles
                    .Where(r => !string.IsNullOrWhiteSpace(r))
                    .Select(r => r.Trim().ToUpperInvariant())
                    .Distinct(StringComparer.Ordinal)
                    .OrderBy(r => r, StringComparer.Ordinal)
            )
            {
                builder.Append("r:").Append(role).Append('\n');
            }
        }

        if (_currentUser.Permissions is { } rawPermissions)
        {
            foreach (
                var perm in rawPermissions
                    .Where(p => !string.IsNullOrWhiteSpace(p))
                    .Select(p => p.Trim().ToLowerInvariant())
                    .Distinct(StringComparer.Ordinal)
                    .OrderBy(p => p, StringComparer.Ordinal)
            )
            {
                builder.Append("p:").Append(perm).Append('\n');
            }
        }

        if (
            _currentUser.IsMembershipContext
            && _currentUser.RestrictedFields is { Count: > 0 } restricted
        )
        {
            foreach (
                var entry in restricted.OrderBy(kv => kv.Key, StringComparer.OrdinalIgnoreCase)
            )
            {
                builder.Append("f:").Append(entry.Key.Trim().ToLowerInvariant()).Append(':');
                if (entry.Value is { Count: > 0 } fields)
                {
                    var sorted = fields
                        .Where(f => !string.IsNullOrWhiteSpace(f))
                        .Select(f => f.Trim().ToLowerInvariant())
                        .Distinct(StringComparer.Ordinal)
                        .OrderBy(f => f, StringComparer.Ordinal);
                    builder.Append(string.Join(',', sorted));
                }

                builder.Append('\n');
            }
        }

        var digest = SHA256.HashData(Encoding.UTF8.GetBytes(builder.ToString()));
        return $":sec:{Convert.ToHexString(digest, 0, 8).ToLowerInvariant()}";
    }
}
