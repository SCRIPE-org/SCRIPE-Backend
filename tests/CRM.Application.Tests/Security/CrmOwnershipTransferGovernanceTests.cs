using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using Core.Domain.Enums;
using CRM.Application.Abstractions;
using CRM.Application.Commands.Leads;
using CRM.Application.Commands.Opportunities;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;
using NSubstitute;

namespace CRM.Application.Tests.Security;

/// <summary>
/// Adversarial verification of CRM ownership transfer danger-action governance:
/// - Displacing another user's active ownership requires a mandatory audit reason (>= 5 chars).
/// - Self-handoff or claiming an unassigned record does not require a danger-action reason.
/// - Immutable <see cref="CrmSalesActivity"/> ownership audit entries are persisted inside the transaction.
/// - Bilingual <see cref="INotificationService"/> alerts (Warning to displaced owner, Info to new owner)
///   are dispatched with direct navigation URLs and deterministic idempotency keys.
/// </summary>
public sealed class CrmOwnershipTransferGovernanceTests
{
    private static ICurrentUser BuildManager(Guid tenantId, Guid userId, string username)
    {
        var user = Substitute.For<ICurrentUser>();
        user.IsAuthenticated.Returns(true);
        user.Id.Returns(userId);
        user.TenantId.Returns(tenantId);
        user.ContextTenantId.Returns(tenantId);
        user.EffectiveTenantId.Returns(tenantId);
        user.Username.Returns(username);
        user.IsSystemProtectedAdmin.Returns(false);
        user.HasPermission(Arg.Any<string>())
            .Returns(ci =>
                ci.Arg<string>()
                    is "crm.records.assign"
                        or "crm.opportunities.update"
                        or "crm.leads.update"
            );
        return user;
    }

    private static IIdEncryptionService BuildEncryptor()
    {
        var enc = Substitute.For<IIdEncryptionService>();
        enc.Encrypt(Arg.Any<Guid>()).Returns(ci => $"enc_{ci.Arg<Guid>():N}");
        enc.TryDecrypt(Arg.Any<string>())
            .Returns(ci =>
            {
                var raw = ci.Arg<string>();
                if (
                    raw.StartsWith("enc_", StringComparison.Ordinal)
                    && Guid.TryParse(raw[4..], out var g)
                )
                    return g;
                return null;
            });
        return enc;
    }

    [Fact]
    public async Task AssignOpportunityOwner_CrossOwnerTakeover_RequiresReason_LogsActivity_AndNotifiesBothUsers()
    {
        var tenantId = Guid.NewGuid();
        var managerId = Guid.NewGuid();
        var originalOwnerId = Guid.NewGuid();
        var newOwnerId = Guid.NewGuid();
        var oppId = Guid.NewGuid();
        var rowVersion = Guid.NewGuid().ToByteArray();

        var opp = new CrmOpportunity
        {
            Id = oppId,
            TenantId = tenantId,
            Title = "National Broadcast Rights",
            OwnerUserId = originalOwnerId,
            RowVersion = rowVersion,
        };

        var oppRepo = Substitute.For<ICrmOpportunityRepository>();
        oppRepo.GetByIdWithTrackingAsync(oppId, Arg.Any<CancellationToken>()).Returns(opp);
        var uow = Substitute.For<ICRMUnitOfWork>();
        var idemp = Substitute.For<ICrmIdempotencyStore>();
        var fls = Substitute.For<IRestrictedFieldsResolver>();
        fls.GetRestrictedFieldsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>());
        var vis = Substitute.For<ICrmRecordVisibilityPolicy>();
        vis.CanViewRecordAsync(
                opp,
                tenantId,
                managerId,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<DateTime>(),
                CrmGrantEntityType.Opportunity,
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        var customerAccountReader = Substitute.For<ICrmTenantUserLookupReader>();
        customerAccountReader
            .IsActiveUserInTenantAsync(tenantId, newOwnerId, Arg.Any<CancellationToken>())
            .Returns(true);
        customerAccountReader
            .GetUserDisplayNamesAsync(
                tenantId,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new Dictionary<Guid, string> { [newOwnerId] = "Tariq Mansour" });

        var activityRepo = Substitute.For<ICrmSalesActivityRepository>();
        var notifier = Substitute.For<INotificationService>();
        var enc = BuildEncryptor();

        var handler = new AssignOpportunityOwnerCommandHandler(
            oppRepo,
            uow,
            idemp,
            BuildManager(tenantId, managerId, "sales.manager@club.org"),
            vis,
            enc,
            fls,
            customerAccountReader,
            null,
            activityRepo,
            notifier
        );

        // 1. Missing reason MUST be blocked
        var blocked = await handler.Handle(
            new AssignOpportunityOwnerCommand(
                enc.Encrypt(oppId),
                enc.Encrypt(newOwnerId),
                AssignmentReason: "   ",
                ExpectedRowVersion: Convert.ToBase64String(rowVersion),
                IdempotencyKey: "transfer-blocked-001"
            ),
            CancellationToken.None
        );
        blocked.IsFailure.Should().BeTrue();
        blocked.Error.Code.Should().Be("CRM_REASSIGNMENT_REASON_REQUIRED");
        await activityRepo
            .DidNotReceive()
            .AddAsync(Arg.Any<CrmSalesActivity>(), Arg.Any<CancellationToken>());

        // 2. Valid audit reason succeeds, writes immutable activity, and notifies BOTH displaced owner & new owner
        var ok = await handler.Handle(
            new AssignOpportunityOwnerCommand(
                enc.Encrypt(oppId),
                enc.Encrypt(newOwnerId),
                AssignmentReason: "Territory realignment for Q4 enterprise renewals",
                ExpectedRowVersion: Convert.ToBase64String(rowVersion),
                IdempotencyKey: "transfer-approved-002"
            ),
            CancellationToken.None
        );
        ok.IsSuccess.Should().BeTrue();
        opp.OwnerUserId.Should().Be(newOwnerId);

        await activityRepo
            .Received(1)
            .AddAsync(
                Arg.Is<CrmSalesActivity>(a =>
                    a.OpportunityId == oppId
                    && a.MetadataJson != null
                    && a.MetadataJson.Contains("ownership_transfer")
                    && a.MetadataJson.Contains("Territory realignment")
                ),
                Arg.Any<CancellationToken>()
            );

        var expectedDisplacedUrl = "/crm/opportunities";
        var expectedOppUrl = $"/crm/opportunities/{enc.Encrypt(oppId)}";
        // Warning to displaced original owner (linked safely to collection route without leaking raw reason)
        await notifier
            .Received(1)
            .SendAsync(
                Arg.Any<string>(),
                Arg.Is<string>(b =>
                    !b.Contains("Territory realignment", StringComparison.OrdinalIgnoreCase)
                ),
                NotificationType.Warning,
                NotificationTarget.User,
                originalOwnerId,
                tenantId,
                NotificationCategory.General,
                expectedDisplacedUrl,
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>(),
                Arg.Is<string?>(k => k != null && k.EndsWith(":displaced")),
                Arg.Any<string?>(),
                Arg.Is<string?>(ar => !string.IsNullOrWhiteSpace(ar)),
                Arg.Is<string?>(b =>
                    b != null
                    && !b.Contains("Territory realignment", StringComparison.OrdinalIgnoreCase)
                ),
                Arg.Is<string?>(ar =>
                    !string.IsNullOrWhiteSpace(ar)
                    && !ar.Contains("Territory realignment", StringComparison.OrdinalIgnoreCase)
                )
            );

        // Info to new owner
        await notifier
            .Received(1)
            .SendAsync(
                Arg.Any<string>(),
                Arg.Is<string>(b =>
                    !b.Contains("Territory realignment", StringComparison.OrdinalIgnoreCase)
                ),
                NotificationType.Info,
                NotificationTarget.User,
                newOwnerId,
                tenantId,
                NotificationCategory.General,
                expectedOppUrl,
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>(),
                Arg.Is<string?>(k => k != null && k.EndsWith(":assigned")),
                Arg.Any<string?>(),
                Arg.Is<string?>(ar => !string.IsNullOrWhiteSpace(ar)),
                Arg.Is<string?>(b =>
                    b != null
                    && !b.Contains("Territory realignment", StringComparison.OrdinalIgnoreCase)
                ),
                Arg.Is<string?>(ar =>
                    !string.IsNullOrWhiteSpace(ar)
                    && !ar.Contains("Territory realignment", StringComparison.OrdinalIgnoreCase)
                )
            );
    }

    [Fact]
    public async Task AssignLeadOwner_CrossOwnerTakeover_RequiresReason_AndNotifiesPreviousOwner()
    {
        var tenantId = Guid.NewGuid();
        var managerId = Guid.NewGuid();
        var originalOwnerId = Guid.NewGuid();
        var newOwnerId = Guid.NewGuid();
        var leadId = Guid.NewGuid();
        var rowVersion = Guid.NewGuid().ToByteArray();

        var lead = new CrmLead
        {
            Id = leadId,
            TenantId = tenantId,
            Title = "VIP Hospitality Inquiry",
            FirstName = "Omar",
            LastName = "Hassan",
            OwnerUserId = originalOwnerId,
            RowVersion = rowVersion,
        };

        var leadRepo = Substitute.For<ICrmLeadRepository>();
        leadRepo.GetByIdAsync(leadId, Arg.Any<CancellationToken>()).Returns(lead);
        var uow = Substitute.For<ICRMUnitOfWork>();
        var fls = Substitute.For<IRestrictedFieldsResolver>();
        fls.GetRestrictedFieldsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>());
        var vis = Substitute.For<ICrmRecordVisibilityPolicy>();
        vis.CanViewRecordAsync(
                lead,
                tenantId,
                managerId,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<DateTime>(),
                CrmGrantEntityType.Lead,
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        var activityRepo = Substitute.For<ICrmSalesActivityRepository>();
        var notifier = Substitute.For<INotificationService>();
        var enc = BuildEncryptor();

        var handler = new AssignLeadOwnerCommandHandler(
            leadRepo,
            uow,
            BuildManager(tenantId, managerId, "sales.manager@club.org"),
            vis,
            enc,
            fls,
            activityRepository: activityRepo,
            notificationService: notifier
        );

        var blocked = await handler.Handle(
            new AssignLeadOwnerCommand(
                enc.Encrypt(leadId),
                enc.Encrypt(newOwnerId),
                AssignmentReason: "bad", // < 5 chars
                ExpectedRowVersion: Convert.ToBase64String(rowVersion)
            ),
            CancellationToken.None
        );
        blocked.IsFailure.Should().BeTrue();
        blocked.Error.Code.Should().Be("CRM_REASSIGNMENT_REASON_REQUIRED");

        var ok = await handler.Handle(
            new AssignLeadOwnerCommand(
                enc.Encrypt(leadId),
                enc.Encrypt(newOwnerId),
                AssignmentReason: "Original owner on annual leave",
                ExpectedRowVersion: Convert.ToBase64String(rowVersion)
            ),
            CancellationToken.None
        );
        ok.IsSuccess.Should().BeTrue();
        lead.OwnerUserId.Should().Be(newOwnerId);

        await activityRepo
            .Received(1)
            .AddAsync(
                Arg.Is<CrmSalesActivity>(a =>
                    a.LeadId == leadId && a.MetadataJson!.Contains("ownership_transfer")
                ),
                Arg.Any<CancellationToken>()
            );
        var expectedDisplacedLeadUrl = "/crm/leads";
        await notifier
            .Received(1)
            .SendAsync(
                Arg.Any<string>(),
                Arg.Is<string>(b =>
                    !b.Contains(
                        "Original owner on annual leave",
                        StringComparison.OrdinalIgnoreCase
                    )
                ),
                NotificationType.Warning,
                NotificationTarget.User,
                originalOwnerId,
                tenantId,
                NotificationCategory.General,
                expectedDisplacedLeadUrl,
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Is<string?>(b =>
                    b != null
                    && !b.Contains(
                        "Original owner on annual leave",
                        StringComparison.OrdinalIgnoreCase
                    )
                ),
                Arg.Is<string?>(b =>
                    b != null
                    && !b.Contains(
                        "Original owner on annual leave",
                        StringComparison.OrdinalIgnoreCase
                    )
                )
            );
    }
}
