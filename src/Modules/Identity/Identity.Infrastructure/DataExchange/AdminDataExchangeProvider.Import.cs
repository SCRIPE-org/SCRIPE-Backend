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
        var pendingInviteEmails =
            new List<(Guid AdminId, string Email, string Username, string RawToken)>();
        var createdCount = 0;

        var tenant = await db
            .Tenants.AsNoTracking()
            .FirstOrDefaultAsync(
                t => !t.IsDeleted && t.Id == context.TenantId,
                context.CancellationToken
            );

        if (tenant is null)
        {
            foreach (var row in rows)
                outcomes.Add(
                    new DataExchangeRowOutcome(
                        row.RowNumber,
                        false,
                        null,
                        false,
                        row.ExternalKey,
                        "TENANT_NOT_FOUND",
                        "Username",
                        "Target tenant could not be resolved."
                    )
                );
            return new DataExchangeChunkResult(outcomes, 0);
        }

        var (collidingAdmins, byId, byEmail, byUsername, rolesByCode, groupsByCode) =
            await LoadImportLookupsAsync(rows, tenant.Code, context);

        var actorProxy =
            currentUser.Id == context.ActorUserId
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

    private async Task DispatchPendingInviteEmailsAsync(
        Tenant tenant,
        IReadOnlyList<(
            Guid AdminId,
            string Email,
            string Username,
            string RawToken
        )> pendingInviteEmails,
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
                var setupUrl = await urlResolver.GetTenantUrlAsync(
                    tenant.Id,
                    tenant.Code,
                    setupPath,
                    ct
                );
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
                logger.LogWarning(
                    ex,
                    "Failed dispatching DataExchange activation email for Admin {AdminId}",
                    invite.AdminId
                );
            }
        }
    }
}
