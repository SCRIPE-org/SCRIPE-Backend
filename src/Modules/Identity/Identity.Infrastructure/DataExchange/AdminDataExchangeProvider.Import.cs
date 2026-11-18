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
    private sealed record CollidingAdminProjection(
        Guid Id,
        Guid? TenantId,
        bool IsDeleted,
        string Username,
        string Email
    );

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

        var (collidingAdmins, byId, byEmail, byUsername, rolesByCode, groupsByCode) =
            await LoadImportLookupsAsync(rows, tenant.Code, context);

        var actorProxy = currentUser.Id == context.ActorUserId
            ? currentUser
            : new ActorCurrentUserProxy(currentUser, context.ActorUserId, context.TenantId);

        var preloadedAssignability = await PreloadChunkAssignabilityAsync(
            actorProxy,
            rolesByCode,
            groupsByCode,
            context
        );

        foreach (var row in rows)
        {
            var outcome = await ProcessImportRowAsync(
                row,
                tenant.Code,
                context,
                preloadedAssignability,
                collidingAdmins,
                byId,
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
        List<CollidingAdminProjection> CollidingAdmins,
        Dictionary<Guid, Admin> ById,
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
            .Select(e => e!)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var prefixedUsernames = rows
            .Select(r => IdentityDataExchangeHelpers.GetValue(r.Values, "Username"))
            .Where(u => !string.IsNullOrWhiteSpace(u))
            .Select(u => IdentityDataExchangeHelpers.BuildPrefixedAdminUsername(tenantCode, u!).ToLowerInvariant())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var targetIds = rows
            .Select(IdentityDataExchangeHelpers.TryResolveTargetId)
            .Where(id => id.HasValue)
            .Select(id => id!.Value)
            .Distinct()
            .ToList();

        // Load ALL colliding rows ignoring soft-delete and tenant filters so soft-deleted or global username
        // unique index collisions are caught per-row instead of crashing SaveChangesAsync.
        var collidingAdmins = new List<CollidingAdminProjection>();
        foreach (var emailBatch in rawEmails.Chunk(200))
        {
            var batch = await db.Admins
                .IgnoreQueryFilters()
                .AsNoTracking()
                .Where(a => a.TenantId == context.TenantId && emailBatch.Contains(a.Email.ToLower()))
                .Select(a => new CollidingAdminProjection(a.Id, a.TenantId, a.IsDeleted, a.Username.ToLower(), a.Email.ToLower()))
                .ToListAsync(context.CancellationToken);
            collidingAdmins.AddRange(batch);
        }

        foreach (var userBatch in prefixedUsernames.Chunk(200))
        {
            var batch = await db.Admins
                .IgnoreQueryFilters()
                .AsNoTracking()
                .Where(a => userBatch.Contains(a.Username.ToLower()))
                .Select(a => new CollidingAdminProjection(a.Id, a.TenantId, a.IsDeleted, a.Username.ToLower(), a.Email.ToLower()))
                .ToListAsync(context.CancellationToken);
            collidingAdmins.AddRange(batch);
        }

        collidingAdmins = collidingAdmins.DistinctBy(c => c.Id).ToList();

        var candidateAdminIds = collidingAdmins
            .Where(c => !c.IsDeleted)
            .Select(c => c.Id)
            .Concat(targetIds)
            .Distinct()
            .ToList();

        var existingAdmins = new List<Admin>();
        foreach (var idBatch in candidateAdminIds.Chunk(200))
        {
            var batch = await db.Admins
                .IgnoreQueryFilters()
                .Include(a => a.AdminRoles)
                .Include(a => a.AdminUserGroups)
                .Where(a => !a.IsDeleted && idBatch.Contains(a.Id))
                .ToListAsync(context.CancellationToken);
            existingAdmins.AddRange(batch);
        }

        var byId = existingAdmins.ToDictionary(a => a.Id);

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

        var availableRoles = new List<Role>();
        foreach (var codeBatch in requestedRoleCodes.Chunk(200))
        {
            var batch = await db.Roles.AsNoTracking()
                .Include(r => r.RolePermissions)
                .ThenInclude(rp => rp.Permission)
                .Where(r => !r.IsDeleted && (r.TenantId == null || r.TenantId == context.TenantId) && codeBatch.Contains(r.Code.ToLower()))
                .ToListAsync(context.CancellationToken);
            availableRoles.AddRange(batch);
        }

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

        var availableGroups = new List<UserGroup>();
        foreach (var codeBatch in requestedGroupCodes.Chunk(200))
        {
            var batch = await db.UserGroups.AsNoTracking()
                .Include(ug => ug.UserGroupRoles)
                .ThenInclude(ugr => ugr.Role)
                .ThenInclude(r => r.RolePermissions)
                .ThenInclude(rp => rp.Permission)
                .Where(ug => !ug.IsDeleted && ug.IsActive && (ug.TenantId == null || ug.TenantId == context.TenantId) && codeBatch.Contains(ug.Code.ToLower()))
                .ToListAsync(context.CancellationToken);
            availableGroups.AddRange(batch);
        }

        var groupsByCode = availableGroups
            .GroupBy(ug => ug.Code.ToLowerInvariant())
            .ToDictionary(
                g => g.Key,
                g => g.OrderByDescending(ug => ug.TenantId == context.TenantId).First(),
                StringComparer.OrdinalIgnoreCase
            );

        return (collidingAdmins, byId, byEmail, byUsername, rolesByCode, groupsByCode);
    }

    private async Task DispatchPendingInviteEmailsAsync(
        Tenant tenant,
        IReadOnlyList<(Guid AdminId, string Email, string Username, string RawToken)> pendingInviteEmails,
        CancellationToken ct
    )
    {
        if (pendingInviteEmails.Count == 0)
            return;

        // Enqueue activation emails post-commit without in-chunk Task.Delay stalling
        foreach (var invite in pendingInviteEmails)
        {
            try
            {
                var setupPath = $"setup-account?token={Uri.EscapeDataString(invite.RawToken)}";
                var setupUrl = await urlResolver.GetTenantUrlAsync(tenant.Id, tenant.Code, setupPath, ct);
                var templateData = new Dictionary<string, string>
                {
                    ["TenantName"] = tenant.Name,
                    ["Username"] = invite.Username,
                    ["SetupUrl"] = setupUrl,
                    ["ExpiryHours"] = "24",
                };

                if (emailQueue is not null)
                {
                    await emailQueue.QueueEmailAsync(
                        new EmailMessage(
                            To: invite.Email,
                            Subject: "Account Setup",
                            Body: string.Empty,
                            IsHtml: true,
                            TemplateName: "AccountSetup",
                            TemplateData: templateData,
                            SenderRole: EmailSenderRole.Support
                        ),
                        ct
                    );
                }
                else
                {
                    await emailSender
                        .ForRole(EmailSenderRole.Support)
                        .SendTemplatedEmailAsync(invite.Email, "AccountSetup", templateData, ct);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Failed dispatching DataExchange activation email for Admin {AdminId}", invite.AdminId);
            }
        }
    }
}
