using Core.Application.Abstractions;
using Core.Application.DataExchange;
using Core.Domain.Enums;
using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.DataExchange;

/// <summary>
/// Batch chunk import orchestration and invitation dispatch routines for <see cref="CustomerAccountDataExchangeProvider"/>.
/// </summary>
public sealed partial class CustomerAccountDataExchangeProvider
{
    private sealed record CollidingCustomerAccountProjection(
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
        var pendingInviteEmails =
            new List<(Guid CustomerAccountId, string Email, string Username, string RawToken)>();
        var createdCount = 0;

        var tenant = await db
            .Tenants.AsNoTracking()
            .FirstOrDefaultAsync(
                t => !t.IsDeleted && t.Id == context.TenantId,
                context.CancellationToken
            );

        var (collidingCustomerAccounts, byId, byUsername, byEmail) = await LoadImportLookupsAsync(
            rows,
            context
        );

        foreach (var row in rows)
        {
            var outcome = await ProcessImportRowAsync(
                row,
                context,
                collidingCustomerAccounts,
                byId,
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

        await DispatchPendingInviteEmailsAsync(
            tenant,
            pendingInviteEmails,
            context.CancellationToken
        );

        return new DataExchangeChunkResult(
            outcomes,
            createdCount,
            credentials.Count > 0 ? credentials : null
        );
    }

    private async Task<(
        List<CollidingCustomerAccountProjection> CollidingCustomerAccounts,
        Dictionary<Guid, CustomerAccount> ById,
        Dictionary<string, CustomerAccount> ByUsername,
        Dictionary<string, CustomerAccount> ByEmail
    )> LoadImportLookupsAsync(
        IReadOnlyList<DataExchangeRowPayload> rows,
        DataExchangeExecutionContext context
    )
    {
        var loweredUsernames = rows.Select(r =>
                IdentityDataExchangeHelpers.GetValue(r.Values, "Username")?.ToLowerInvariant()
            )
            .Where(u => !string.IsNullOrWhiteSpace(u))
            .Select(u => u!)
            .Distinct()
            .ToList();

        var loweredEmails = rows.Select(r =>
                IdentityDataExchangeHelpers.NormalizeEmail(
                    IdentityDataExchangeHelpers.GetValue(r.Values, "Email")
                )
            )
            .Where(e => !string.IsNullOrWhiteSpace(e))
            .Select(e => e!)
            .Distinct()
            .ToList();

        var targetIds = rows.Select(IdentityDataExchangeHelpers.TryResolveTargetId)
            .Where(id => id.HasValue)
            .Select(id => id!.Value)
            .Distinct()
            .ToList();

        // Check globally (IgnoreQueryFilters) because Username and Email unique indexes on CustomerAccounts are global.
        var collidingCustomerAccounts = new List<CollidingCustomerAccountProjection>();
        foreach (var userBatch in loweredUsernames.Chunk(200))
        {
            var batch = await db
                .CustomerAccounts.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(u => userBatch.Contains(u.Username.ToLower()))
                .Select(u => new CollidingCustomerAccountProjection(
                    u.Id,
                    u.TenantId,
                    u.IsDeleted,
                    u.Username.ToLower(),
                    u.Email != null ? u.Email.ToLower() : null
                ))
                .ToListAsync(context.CancellationToken);
            collidingCustomerAccounts.AddRange(batch);
        }

        foreach (var emailBatch in loweredEmails.Chunk(200))
        {
            var batch = await db
                .CustomerAccounts.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(u => u.Email != null && emailBatch.Contains(u.Email.ToLower()))
                .Select(u => new CollidingCustomerAccountProjection(
                    u.Id,
                    u.TenantId,
                    u.IsDeleted,
                    u.Username.ToLower(),
                    u.Email != null ? u.Email.ToLower() : null
                ))
                .ToListAsync(context.CancellationToken);
            collidingCustomerAccounts.AddRange(batch);
        }

        collidingCustomerAccounts = collidingCustomerAccounts.DistinctBy(c => c.Id).ToList();

        var tenantCustomerAccountIds = collidingCustomerAccounts
            .Where(c => !c.IsDeleted && c.TenantId == context.TenantId)
            .Select(c => c.Id)
            .Concat(targetIds)
            .Distinct()
            .ToList();

        var tenantCustomerAccounts = new List<CustomerAccount>();
        foreach (var idBatch in tenantCustomerAccountIds.Chunk(200))
        {
            var batch = await db
                .CustomerAccounts.Where(u =>
                    !u.IsDeleted && u.TenantId == context.TenantId && idBatch.Contains(u.Id)
                )
                .ToListAsync(context.CancellationToken);
            tenantCustomerAccounts.AddRange(batch);
        }

        var byId = tenantCustomerAccounts.ToDictionary(u => u.Id);

        var byUsername = tenantCustomerAccounts
            .GroupBy(u => u.Username.ToLowerInvariant())
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        var byEmail = tenantCustomerAccounts
            .Where(u => !string.IsNullOrWhiteSpace(u.Email))
            .GroupBy(u => u.Email!.ToLowerInvariant())
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        return (collidingCustomerAccounts, byId, byUsername, byEmail);
    }

    private async Task DispatchPendingInviteEmailsAsync(
        Tenant? tenant,
        IReadOnlyList<(
            Guid CustomerAccountId,
            string Email,
            string Username,
            string RawToken
        )> pendingInviteEmails,
        CancellationToken ct
    )
    {
        if (pendingInviteEmails.Count == 0)
            return;

        foreach (var invite in pendingInviteEmails)
        {
            try
            {
                var setupPath = $"setup-account?token={Uri.EscapeDataString(invite.RawToken)}";
                var setupUrl = tenant is not null
                    ? await urlResolver.GetTenantUrlAsync(tenant.Id, tenant.Code, setupPath, ct)
                    : urlResolver.GetPlatformUrl(setupPath);
                var templateData = new Dictionary<string, string>
                {
                    ["TenantName"] = tenant?.Name ?? "SCRIPE Platform",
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
                logger.LogWarning(
                    ex,
                    "Failed dispatching DataExchange activation email for CustomerAccount {CustomerAccountId}",
                    invite.CustomerAccountId
                );
            }
        }
    }
}
