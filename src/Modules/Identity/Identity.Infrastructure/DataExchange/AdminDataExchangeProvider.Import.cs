using Core.Application.Abstractions;
using Core.Application.DataExchange;
using Core.Domain.Enums;
using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.DataExchange;

/// <summary>
/// Batch chunk import orchestration and invitation dispatch routines for <see cref="AdminDataExchangeProvider"/>.
/// </summary>
public sealed partial class AdminDataExchangeProvider
{
    /// <inheritdoc />
    public async ValueTask<DataExchangeChunkResult> ExecuteChunkAsync(
        IReadOnlyList<DataExchangeRowPayload> rows,
        DataExchangeExecutionContext context
    )
    {
        var outcomes = new List<DataExchangeRowOutcome>(rows.Count);
        var credentials = new List<DataExchangeGeneratedCredential>();
        var pendingInviteEmails = new List<(Guid AdminId, string Email, string Username, string RawToken)>();
        var createdCount = 0;

        var tenant = await db.Tenants.AsNoTracking()
            .FirstOrDefaultAsync(t => !t.IsDeleted && t.Id == context.TenantId, context.CancellationToken);

        if (tenant is null)
        {
            foreach (var row in rows)
                outcomes.Add(new DataExchangeRowOutcome(row.RowNumber, false, null, false, row.ExternalKey, "TENANT_NOT_FOUND", "Username", "Target tenant could not be resolved."));
            return new DataExchangeChunkResult(outcomes, 0);
        }

        var (byEmail, byUsername, rolesByCode, groupsByCode) = await LoadImportLookupsAsync(rows, tenant.Code, context);

        var actorProxy = currentUser.Id == context.ActorUserId
            ? currentUser
            : new ActorCurrentUserProxy(currentUser, context.ActorUserId, context.TenantId);

        foreach (var row in rows)
        {
            var outcome = await ProcessImportRowAsync(
                row,
                tenant.Code,
                context,
                actorProxy,
                byEmail,
                byUsername,
                rolesByCode,
                groupsByCode,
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
        Dictionary<string, Admin> ByEmail,
        Dictionary<string, Admin> ByUsername,
        Dictionary<string, Role> RolesByCode,
        Dictionary<string, UserGroup> GroupsByCode
    )> LoadImportLookupsAsync(
        IReadOnlyList<DataExchangeRowPayload> rows,
        string tenantCode,
        DataExchangeExecutionContext context
    )
    {
        var rawEmails = rows
            .Select(r => IdentityDataExchangeHelpers.NormalizeEmail(IdentityDataExchangeHelpers.GetValue(r.Values, "Email")))
            .Where(e => !string.IsNullOrWhiteSpace(e))
            .Distinct()
            .ToList();

        var prefixedUsernames = rows
            .Select(r => IdentityDataExchangeHelpers.GetValue(r.Values, "Username"))
            .Where(u => !string.IsNullOrWhiteSpace(u))
            .Select(u => IdentityDataExchangeHelpers.BuildPrefixedAdminUsername(tenantCode, u!).ToLowerInvariant())
            .Distinct()
            .ToList();

        var existingAdmins = await db.Admins
            .IgnoreQueryFilters()
            .Include(a => a.AdminRoles)
            .Include(a => a.AdminUserGroups)
            .Where(a =>
                !a.IsDeleted
                && (
                    (a.TenantId == context.TenantId && rawEmails.Contains(a.Email.ToLower()))
                    || prefixedUsernames.Contains(a.Username.ToLower())
                )
            )
            .ToListAsync(context.CancellationToken);

        var byEmail = existingAdmins
            .Where(a => a.TenantId == context.TenantId && !string.IsNullOrWhiteSpace(a.Email))
            .GroupBy(a => a.Email.ToLowerInvariant())
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        var byUsername = existingAdmins
            .GroupBy(a => a.Username.ToLowerInvariant())
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        var requestedRoleCodes = rows
            .SelectMany(r => IdentityDataExchangeHelpers.ParseRoleCodes(IdentityDataExchangeHelpers.GetValue(r.Values, "RoleCodes")))
            .Select(c => c.ToLowerInvariant())
            .Distinct()
            .ToList();

        var availableRoles = requestedRoleCodes.Count > 0
            ? await db.Roles.AsNoTracking()
                .Where(r => !r.IsDeleted && (r.TenantId == null || r.TenantId == context.TenantId) && requestedRoleCodes.Contains(r.Code.ToLower()))
                .ToListAsync(context.CancellationToken)
            : [];

        var rolesByCode = availableRoles
            .GroupBy(r => r.Code.ToLowerInvariant())
            .ToDictionary(
                g => g.Key,
                g => g.OrderByDescending(r => r.TenantId == context.TenantId).First(),
                StringComparer.OrdinalIgnoreCase
            );

        var requestedGroupCodes = rows
            .SelectMany(r => IdentityDataExchangeHelpers.ParseDelimitedCodes(IdentityDataExchangeHelpers.GetValue(r.Values, "UserGroupCodes")))
            .Select(c => c.ToLowerInvariant())
            .Distinct()
            .ToList();

        var availableGroups = requestedGroupCodes.Count > 0
            ? await db.UserGroups.AsNoTracking()
                .Include(ug => ug.UserGroupRoles)
                .ThenInclude(ugr => ugr.Role)
                .Where(ug => !ug.IsDeleted && ug.IsActive && (ug.TenantId == null || ug.TenantId == context.TenantId) && requestedGroupCodes.Contains(ug.Code.ToLower()))
                .ToListAsync(context.CancellationToken)
            : [];

        var groupsByCode = availableGroups
            .GroupBy(ug => ug.Code.ToLowerInvariant())
            .ToDictionary(
                g => g.Key,
                g => g.OrderByDescending(ug => ug.TenantId == context.TenantId).First(),
                StringComparer.OrdinalIgnoreCase
            );

        return (byEmail, byUsername, rolesByCode, groupsByCode);
    }

    private async Task DispatchPendingInviteEmailsAsync(
        Tenant tenant,
        IReadOnlyList<(Guid AdminId, string Email, string Username, string RawToken)> pendingInviteEmails,
        CancellationToken ct
    )
    {
        // Throttled activation emails dispatched strictly post-commit
        foreach (var invite in pendingInviteEmails)
        {
            try
            {
                var setupPath = $"setup-account?token={Uri.EscapeDataString(invite.RawToken)}";
                var setupUrl = await urlResolver.GetTenantUrlAsync(tenant.Id, tenant.Code, setupPath, ct);
                await emailSender
                    .ForRole(EmailSenderRole.Support)
                    .SendTemplatedEmailAsync(
                        invite.Email,
                        "AccountSetup",
                        new Dictionary<string, string>
                        {
                            ["TenantName"] = tenant.Name,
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
                logger.LogWarning(ex, "Failed sending throttled DataExchange activation email for Admin {AdminId}", invite.AdminId);
            }
        }
    }
}
