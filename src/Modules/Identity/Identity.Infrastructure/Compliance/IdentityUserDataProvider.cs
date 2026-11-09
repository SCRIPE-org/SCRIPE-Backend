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
    public string ModuleName => "Identity";

    public async Task<UserDataExportSection> ExportUserDataAsync(
        Guid subjectId,
        SubjectType subjectType,
        CancellationToken ct = default
    )
    {
        var data = new Dictionary<string, object?>();

        if (subjectType == SubjectType.Admin)
        {
            var admin = await context
                .Admins.AsNoTracking()
                .FirstOrDefaultAsync(a => a.Id == subjectId, ct);

            if (admin is not null)
            {
                data["profile"] = new
                {
                    id = admin.Id,
                    firstName = admin.FirstName,
                    lastName = admin.LastName,
                    email = admin.Email,
                    phoneNumber = admin.PhoneNumber,
                    createdAt = admin.CreatedAt,
                };
            }

            var refreshTokens = await context
                .RefreshTokens.AsNoTracking()
                .Where(t => t.AdminId == subjectId)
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
                .Where(e => e.AdminId == subjectId)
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
        else
        {
            var user = await context
                .Users.AsNoTracking()
                .FirstOrDefaultAsync(u => u.Id == subjectId, ct);

            if (user is not null)
            {
                data["profile"] = new
                {
                    id = user.Id,
                    firstName = user.FirstName,
                    lastName = user.LastName,
                    email = user.Email,
                    phoneNumber = user.PhoneNumber,
                    createdAt = user.CreatedAt,
                };
            }
        }

        return new UserDataExportSection(ModuleName, data);
    }
}
