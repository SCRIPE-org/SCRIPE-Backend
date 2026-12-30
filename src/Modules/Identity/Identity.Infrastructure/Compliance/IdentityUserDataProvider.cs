using Core.Application.Abstractions.Compliance;
using Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Compliance;

/// <summary>
/// Exports Identity module PII data for DSR export requests.
/// Covers: User and CustomerAccount profile data, login history, external logins, OTP records.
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

        if (subjectType == SubjectType.User)
        {
            var operationalUser = await context
                .Users.AsNoTracking()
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

            if (operationalUser is not null)
            {
                data["profile"] = operationalUser;

                var refreshTokens = await context
                    .RefreshTokens.AsNoTracking()
                    .IgnoreQueryFilters()
                    .Where(t =>
                        t.UserId == subjectId
                        && (
                            !tenantId.HasValue
                            || (t.User != null && t.User.TenantId == tenantId.Value)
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
                        e.UserId == subjectId
                        && (
                            !tenantId.HasValue
                            || (e.User != null && e.User.TenantId == tenantId.Value)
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
            var customerAccount = await context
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

            if (customerAccount is not null)
                data["profile"] = customerAccount;
        }

        return new UserDataExportSection(ModuleName, data);
    }
}
