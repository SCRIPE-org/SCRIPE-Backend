using Core.Application.DataExchange;
using Core.Domain.Enums;
using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.DataExchange;

/// <summary>
/// Batch chunk import orchestration and invitation dispatch routines for <see cref="UserDataExchangeProvider"/>.
/// </summary>
public sealed partial class UserDataExchangeProvider
{
    private sealed record CollidingUserProjection(
        Guid Id,
        Guid? TenantId,
        bool IsDeleted,
        string Username,
        string? Email
    );

    /// <inheritdoc />
    public async ValueTask<DataExchangeChunkResult> ExecuteChunkAsync(
        IReadOnlyList<DataExchangeRowPayload> rows,
        DataExchangeExecutionContext context
    )
    {
        var outcomes = new List<DataExchangeRowOutcome>(rows.Count);
        var credentials = new List<DataExchangeGeneratedCredential>();
        var pendingInviteEmails = new List<(Guid UserId, string Email, string Username, string RawToken)>();
        var createdCount = 0;

        var tenant = await db.Tenants.AsNoTracking()
            .FirstOrDefaultAsync(t => !t.IsDeleted && t.Id == context.TenantId, context.CancellationToken);

        var (collidingUsers, byUsername, byEmail) = await LoadImportLookupsAsync(rows, context);

        foreach (var row in rows)
        {
            var outcome = await ProcessImportRowAsync(
                row,
                context,
                collidingUsers,
                byUsername,
                byEmail,
                credentials,
                pendingInviteEmails
            );

            if (outcome.WasCreated)
                createdCount++;
            outcomes.Add(outcome);
        }

        await db.SaveChangesAsync(context.CancellationToken);

        await DispatchPendingInviteEmailsAsync(tenant, pendingInviteEmails, context.CancellationToken);

        return new DataExchangeChunkResult(
            outcomes,
            createdCount,
            credentials.Count > 0 ? credentials : null
        );
    }

    private async Task<(
        List<CollidingUserProjection> CollidingUsers,
        Dictionary<string, User> ByUsername,
        Dictionary<string, User> ByEmail
    )> LoadImportLookupsAsync(
        IReadOnlyList<DataExchangeRowPayload> rows,
        DataExchangeExecutionContext context
    )
    {
        var loweredUsernames = rows
            .Select(r => IdentityDataExchangeHelpers.GetValue(r.Values, "Username")?.ToLowerInvariant())
            .Where(u => !string.IsNullOrWhiteSpace(u))
            .Distinct()
            .ToList();

        var loweredEmails = rows
            .Select(r => IdentityDataExchangeHelpers.NormalizeEmail(IdentityDataExchangeHelpers.GetValue(r.Values, "Email")))
            .Where(e => !string.IsNullOrWhiteSpace(e))
            .Distinct()
            .ToList();

        // Check globally (IgnoreQueryFilters) because Username and Email unique indexes on Users are global.
        var collidingUsers = await db.Users
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(u =>
                loweredUsernames.Contains(u.Username.ToLower())
                || (u.Email != null && loweredEmails.Contains(u.Email.ToLower()))
            )
            .Select(u => new CollidingUserProjection(
                u.Id,
                u.TenantId,
                u.IsDeleted,
                u.Username.ToLower(),
                u.Email != null ? u.Email.ToLower() : null
            ))
            .ToListAsync(context.CancellationToken);

        var tenantUsers = await db.Users
            .Where(u =>
                !u.IsDeleted
                && u.TenantId == context.TenantId
                && (
                    loweredUsernames.Contains(u.Username.ToLower())
                    || (u.Email != null && loweredEmails.Contains(u.Email.ToLower()))
                )
            )
            .ToListAsync(context.CancellationToken);

        var byUsername = tenantUsers
            .GroupBy(u => u.Username.ToLowerInvariant())
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        var byEmail = tenantUsers
            .Where(u => !string.IsNullOrWhiteSpace(u.Email))
            .GroupBy(u => u.Email!.ToLowerInvariant())
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        return (collidingUsers, byUsername, byEmail);
    }

    private async Task DispatchPendingInviteEmailsAsync(
        Tenant? tenant,
        IReadOnlyList<(Guid UserId, string Email, string Username, string RawToken)> pendingInviteEmails,
        CancellationToken ct
    )
    {
        foreach (var invite in pendingInviteEmails)
        {
            try
            {
                var setupPath = $"setup-account?token={Uri.EscapeDataString(invite.RawToken)}";
                var setupUrl = tenant is not null
                    ? await urlResolver.GetTenantUrlAsync(tenant.Id, tenant.Code, setupPath, ct)
                    : urlResolver.GetPlatformUrl(setupPath);
                await emailSender
                    .ForRole(EmailSenderRole.Support)
                    .SendTemplatedEmailAsync(
                        invite.Email,
                        "AccountSetup",
                        new Dictionary<string, string>
                        {
                            ["TenantName"] = tenant?.Name ?? "SCRIPE Platform",
                            ["Username"] = invite.Username,
                            ["SetupUrl"] = setupUrl,
                            ["ExpiryHours"] = "24",
                        },
                        ct
                    );
                await Task.Delay(50, ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Failed sending throttled DataExchange activation email for User {UserId}", invite.UserId);
            }
        }
    }
}
