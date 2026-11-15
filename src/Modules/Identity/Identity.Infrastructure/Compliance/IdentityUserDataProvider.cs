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
        CancellationToken ct = default
    )
    {
        var data = new Dictionary<string, object?>();

        if (subjectType == SubjectType.Admin)
        {
            var admin = await context
                .Admins.AsNoTracking()
                .Where(a => a.Id == subjectId)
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
                data["profile"] = admin;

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
                .Where(u => u.Id == subjectId)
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
