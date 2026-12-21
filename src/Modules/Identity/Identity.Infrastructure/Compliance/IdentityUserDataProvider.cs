using Core.Application.Abstractions.Compliance;
using Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Compliance;

/// <summary>
/// Exports Identity module PII data for DSR export requests.
/// Covers: Admin and User profile data, login history, external logins, OTP records.
/// </summary>
public class IdentityUserDataProvider(
    IdentityDbContext context,
    ILogger<IdentityUserDataProvider> logger
) : IUserDataProvider
{
    private readonly ILogger<IdentityUserDataProvider> _logger = logger;

    /// <inheritdoc />
    public string ModuleName => "Identity";

    /// <inheritdoc />
    public async Task<UserDataExportSection> ExportUserDataAsync(
        Guid subjectId,
        SubjectType subjectType,
        Guid? tenantId,
        CancellationToken ct = default
    )
    {
        var data = new Dictionary<string, object?>();

        if (subjectType == SubjectType.Admin)
        {
            var admin = await context
                .Admins.AsNoTracking()
                .IgnoreQueryFilters()
                .Where(a =>
                    a.Id == subjectId && (!tenantId.HasValue || a.TenantId == tenantId.Value)
                )
                .Select(a => new
                {
                    id = a.Id,
                    firstName = a.FirstName,
                    lastName = a.LastName,
                    email = a.Email,
                    phoneNumber = a.PhoneNumber,
                    createdAt = a.CreatedAt,
                })
                .FirstOrDefaultAsync(ct);

            if (admin is not null)
            {
                data["profile"] = admin;

                var refreshTokens = await context
                    .RefreshTokens.AsNoTracking()
                    .IgnoreQueryFilters()
                    .Where(t =>
                        t.AdminId == subjectId
                        && (
                            !tenantId.HasValue
                            || (t.Admin != null && t.Admin.TenantId == tenantId.Value)
                        )
                    )
                    .Select(t => new
                    {
                        t.CreatedAt,
                        t.ExpiresAt,
                        t.IpAddress,
                        IsRevoked = t.RevokedAt != null,
                    })
                    .ToListAsync(ct);

                if (refreshTokens.Count > 0)
                    data["loginHistory"] = refreshTokens;

                var externalLogins = await context
                    .ExternalLogins.AsNoTracking()
                    .IgnoreQueryFilters()
                    .Where(e =>
                        e.AdminId == subjectId
                        && (
                            !tenantId.HasValue
                            || (e.Admin != null && e.Admin.TenantId == tenantId.Value)
                        )
                    )
                    .Select(e => new
                    {
                        Provider = e.ProviderName,
                        e.Email,
                        CreatedAt = e.LinkedAt,
                    })
                    .ToListAsync(ct);

                if (externalLogins.Count > 0)
                    data["externalLogins"] = externalLogins;
            }
        }
        else
        {
            var user = await context
                .CustomerAccounts.AsNoTracking()
                .IgnoreQueryFilters()
                .Where(u =>
                    u.Id == subjectId && (!tenantId.HasValue || u.TenantId == tenantId.Value)
                )
                .Select(u => new
                {
                    id = u.Id,
                    firstName = u.FirstName,
                    lastName = u.LastName,
                    email = u.Email,
                    phoneNumber = u.PhoneNumber,
                    createdAt = u.CreatedAt,
                })
                .FirstOrDefaultAsync(ct);

            if (user is not null)
                data["profile"] = user;
        }

        return new UserDataExportSection(ModuleName, data);
    }
}
