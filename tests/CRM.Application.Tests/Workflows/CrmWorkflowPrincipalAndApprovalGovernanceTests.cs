using System.Text.Json;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Domain.Enums;
using CRM.Application.Abstractions;
using CRM.Application.Commands.Opportunities;
using CRM.Application.Services;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;
using NSubstitute;

namespace CRM.Application.Tests.Workflows;

/// <summary>
/// Adversarial verification of CRM pipeline workflow role resolution (<c>pipe_role:*</c>),
/// HRMS/OrganizationCore principal resolution (<c>owner_manager</c>, <c>team_lead</c>),
/// anti-spoofing approval authority, monetary approval threshold enforcement, and
/// SHA-256 payload-bound <see cref="CrmApprovalDecision"/> tamper invalidation.
/// </summary>
public sealed class CrmWorkflowPrincipalAndApprovalGovernanceTests
{
    private static readonly string SampleRolesJson = JsonSerializer.Serialize(
        new
        {
            crmRoles = new object[]
            {
                new
                {
                    id = "pipe-role-deal-desk",
                    key = "pipe_role:deal_desk",
                    nameEn = "Deal Desk Approver",
                    nameAr = "معتمد مكتب الصفقات",
                    memberNames = new[] { "dealdesk@club.org" },
                    maxApprovalThresholdAmount = 100000m,
                    backupRoleKey = "pipe_role:commercial_director",
                    permissions = new[] { "crm.opportunities.read", "crm.opportunities.stage" },
                },
                new
                {
                    id = "pipe-role-commercial-director",
                    key = "pipe_role:commercial_director",
                    nameEn = "Commercial Director",
                    nameAr = "المدير التجاري",
                    memberNames = new[] { "director@club.org" },
                    maxApprovalThresholdAmount = 1000000m,
                    backupRoleKey = (string?)null,
                    permissions = new[] { "crm.opportunities.read", "crm.opportunities.stage" },
                },
            },
        }
    );

    private static ICurrentUser BuildUser(
        Guid tenantId,
        Guid userId,
        string username,
        IReadOnlyList<string>? roles = null,
        params string[] permissions
    )
    {
        var user = Substitute.For<ICurrentUser>();
        user.IsAuthenticated.Returns(true);
        user.Id.Returns(userId);
        user.TenantId.Returns(tenantId);
        user.ContextTenantId.Returns(tenantId);
        user.EffectiveTenantId.Returns(tenantId);
        user.Username.Returns(username);
        user.GetClaim("email").Returns(username);
        user.IsSystemProtectedAdmin.Returns(false);
        user.IsSuperAdmin.Returns(false);
        user.Roles.Returns(roles ?? Array.Empty<string>());
        user.HasPermission(Arg.Any<string>())
            .Returns(ci =>
                permissions.Contains(ci.Arg<string>(), StringComparer.OrdinalIgnoreCase)
            );
        return user;
    }

    private static IIdEncryptionService CreateEncryptor()
    {
        var enc = Substitute.For<IIdEncryptionService>();
        enc.Encrypt(Arg.Any<Guid>()).Returns(ci => ci.Arg<Guid>().ToString("D"));
        enc.TryDecrypt(Arg.Any<string>())
            .Returns(ci => Guid.TryParse(ci.Arg<string>(), out var g) ? g : null);
        return enc;
    }

    [Fact]
    public async Task PersistedApproval_UnlocksStageMove_AndAmountTamperingInvalidatesStaleApproval()
    {
        var tenantId = Guid.NewGuid();
        var oppId = Guid.NewGuid();
        var approvalRepo = Substitute.For<ICrmApprovalDecisionRepository>();

        var opp = new CrmOpportunity
        {
            Id = oppId,
            TenantId = tenantId,
            PipelineId = Guid.NewGuid(),
            StageKey = "negotiation",
            EstimatedAmount = 150000m,
            CurrencyCode = "SAR",
            Title = "Enterprise Stadium Deal",
        };

        var validHash = CrmWorkflowPrincipalResolver.ComputeApprovalPayloadHash(
            tenantId,
            oppId,
            "negotiation",
            "decision",
            "pipe_role:deal_desk",
            150000m,
            "SAR"
        );

        approvalRepo
            .GetByOpportunityAsync(tenantId, oppId, Arg.Any<CancellationToken>())
            .Returns(
                new List<CrmApprovalDecision>
                {
                    new()
                    {
                        Id = Guid.NewGuid(),
                        TenantId = tenantId,
                        OpportunityId = oppId,
                        FromStageKey = "negotiation",
                        ToStageKey = "decision",
                        RoleKey = "pipe_role:deal_desk",
                        ApproverUserId = Guid.NewGuid(),
                        Status = CrmApprovalDecisionStatus.Approved,
                        AmountSnapshot = 150000m,
                        CurrencyCode = "SAR",
                        PayloadHash = validHash,
                        DecidedAtUtc = DateTime.UtcNow.AddMinutes(-5),
                    },
                }
            );

        // 1. Exact matching terms -> approval is valid
        var (hasValid, approvedRoles) =
            await CrmWorkflowPrincipalResolver.ResolveValidPersistedApprovalsAsync(
                approvalRepo,
                tenantId,
                opp,
                "negotiation",
                "decision",
                CancellationToken.None
            );
        hasValid.Should().BeTrue();
        approvedRoles.Should().Contain("pipe_role:deal_desk");

        // 2. Rep tampers with EstimatedAmount after approval -> SHA-256 mismatch invalidates approval!
        opp.EstimatedAmount = 275000m;
        var (hasValidAfterTamper, rolesAfterTamper) =
            await CrmWorkflowPrincipalResolver.ResolveValidPersistedApprovalsAsync(
                approvalRepo,
                tenantId,
                opp,
                "negotiation",
                "decision",
                CancellationToken.None
            );
        hasValidAfterTamper.Should().BeFalse();
        rolesAfterTamper.Should().BeEmpty();
    }

    [Fact]
    public async Task RecordOpportunityApproval_RejectsRoleSpoofing_WhenCallerNotMemberOfPipeRole()
    {
        var tenantId = Guid.NewGuid();
        var repId = Guid.NewGuid();
        var oppId = Guid.NewGuid();

        var oppRepo = Substitute.For<ICrmOpportunityRepository>();
        oppRepo
            .GetByIdAsync(oppId, Arg.Any<CancellationToken>())
            .Returns(
                new CrmOpportunity
                {
                    Id = oppId,
                    TenantId = tenantId,
                    PipelineId = Guid.NewGuid(),
                    OwnerUserId = repId,
                    StageKey = "negotiation",
                    EstimatedAmount = 50000m,
                    CurrencyCode = "SAR",
                    Title = "Spoof Attempt Deal",
                }
            );

        var approvalRepo = Substitute.For<ICrmApprovalDecisionRepository>();
        var uow = Substitute.For<ICRMUnitOfWork>();
        var vis = Substitute.For<ICrmRecordVisibilityPolicy>();
        vis.CanViewRecordAsync(
                Arg.Any<CrmOpportunity>(),
                tenantId,
                repId,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<DateTime>(),
                CrmGrantEntityType.Opportunity,
                Arg.Any<CancellationToken>()
            )
            .Returns(true);

        var settingsRepo = Substitute.For<ICrmSettingsRepository>();
        settingsRepo
            .GetOrCreateTenantSettingsAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(
                new CrmTenantSettings
                {
                    TenantId = tenantId,
                    CustomFieldsConfigJson = SampleRolesJson,
                }
            );

        var repUser = BuildUser(tenantId, repId, "rep@club.org", null, "crm.approvals.decide");
        var handler = new RecordOpportunityApprovalCommandHandler(
            oppRepo,
            approvalRepo,
            uow,
            vis,
            repUser,
            CreateEncryptor(),
            governanceDependencies: new CrmStageGovernanceDependencies(
                settingsRepository: settingsRepo
            )
        );

        var result = await handler.Handle(
            new RecordOpportunityApprovalCommand(
                oppId.ToString("D"),
                "decision",
                "pipe_role:deal_desk",
                "Approved",
                null,
                "Self-approving"
            ),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("CRM_APPROVAL_ROLE_FORBIDDEN");
        await approvalRepo
            .DidNotReceive()
            .AddAsync(Arg.Any<CrmApprovalDecision>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RecordOpportunityApproval_EnforcesThreshold_AllowsBackupEscalation_AndNotifiesOwner()
    {
        var tenantId = Guid.NewGuid();
        var dealDeskId = Guid.NewGuid();
        var directorId = Guid.NewGuid();
        var ownerId = Guid.NewGuid();
        var oppId = Guid.NewGuid();

        var opp = new CrmOpportunity
        {
            Id = oppId,
            TenantId = tenantId,
            PipelineId = Guid.NewGuid(),
            OwnerUserId = ownerId,
            StageKey = "negotiation",
            EstimatedAmount = 250000m, // > 100k deal_desk cap, <= 1M commercial_director backup cap
            CurrencyCode = "SAR",
            Title = "High-Value Sponsorship",
        };

        var oppRepo = Substitute.For<ICrmOpportunityRepository>();
        oppRepo.GetByIdAsync(oppId, Arg.Any<CancellationToken>()).Returns(opp);

        var approvalRepo = Substitute.For<ICrmApprovalDecisionRepository>();
        var uow = Substitute.For<ICRMUnitOfWork>();
        var activityRepo = Substitute.For<ICrmSalesActivityRepository>();
        var notifier = Substitute.For<INotificationService>();
        var vis = Substitute.For<ICrmRecordVisibilityPolicy>();
        vis.CanViewRecordAsync(
                Arg.Any<CrmOpportunity>(),
                tenantId,
                Arg.Any<Guid>(),
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<DateTime>(),
                CrmGrantEntityType.Opportunity,
                Arg.Any<CancellationToken>()
            )
            .Returns(true);

        var settingsRepo = Substitute.For<ICrmSettingsRepository>();
        settingsRepo
            .GetOrCreateTenantSettingsAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(
                new CrmTenantSettings
                {
                    TenantId = tenantId,
                    CustomFieldsConfigJson = SampleRolesJson,
                }
            );

        var deps = new CrmStageGovernanceDependencies(
            settingsRepository: settingsRepo,
            notificationService: notifier
        );

        // 1. Deal Desk user is capped at 100k -> blocked with threshold exceeded error
        var dealDeskUser = BuildUser(
            tenantId,
            dealDeskId,
            "dealdesk@club.org",
            null,
            "crm.approvals.decide"
        );
        var dealDeskHandler = new RecordOpportunityApprovalCommandHandler(
            oppRepo,
            approvalRepo,
            uow,
            vis,
            dealDeskUser,
            CreateEncryptor(),
            activityRepo,
            deps
        );

        var cappedResult = await dealDeskHandler.Handle(
            new RecordOpportunityApprovalCommand(
                oppId.ToString("D"),
                "decision",
                "pipe_role:deal_desk",
                "Approved",
                null,
                "Attempting over-limit approval"
            ),
            CancellationToken.None
        );
        cappedResult.IsFailure.Should().BeTrue();
        cappedResult.Error.Code.Should().Be("CRM_APPROVAL_THRESHOLD_EXCEEDED");

        // 2. Commercial Director (backupRoleKey with 1M cap) approves cleanly -> logs activity & notifies owner
        var directorUser = BuildUser(
            tenantId,
            directorId,
            "director@club.org",
            null,
            "crm.approvals.decide"
        );
        var directorHandler = new RecordOpportunityApprovalCommandHandler(
            oppRepo,
            approvalRepo,
            uow,
            vis,
            directorUser,
            CreateEncryptor(),
            activityRepo,
            deps
        );

        var okResult = await directorHandler.Handle(
            new RecordOpportunityApprovalCommand(
                oppId.ToString("D"),
                "decision",
                "pipe_role:deal_desk",
                "Approved",
                null,
                "Director escalation sign-off"
            ),
            CancellationToken.None
        );

        okResult.IsSuccess.Should().BeTrue();
        await approvalRepo
            .Received(1)
            .AddAsync(Arg.Any<CrmApprovalDecision>(), Arg.Any<CancellationToken>());
        await activityRepo
            .Received(1)
            .AddAsync(Arg.Any<CrmSalesActivity>(), Arg.Any<CancellationToken>());
        await notifier
            .Received(1)
            .SendAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                NotificationType.Success,
                NotificationTarget.User,
                ownerId,
                tenantId,
                NotificationCategory.General,
                Arg.Is<string?>(u => u != null && u.Contains(oppId.ToString("D"))),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>()
            );
    }

    [Fact]
    public async Task OrgPrincipals_OwnerManagerAndTeamLead_ResolveFromHrmsAndOrgCore()
    {
        var tenantId = Guid.NewGuid();
        var ownerId = Guid.NewGuid();
        var teamId = Guid.NewGuid();
        var managerId = Guid.NewGuid();
        var teamLeadId = Guid.NewGuid();

        var staffReader = Substitute.For<IStaffReader>();
        staffReader
            .GetManagerUserIdForUserAsync(tenantId, ownerId, Arg.Any<CancellationToken>())
            .Returns(managerId);

        var teamReader = Substitute.For<ITeamMembershipReader>();
        teamReader
            .GetTeamLeadAdminIdAsync(tenantId, teamId, Arg.Any<CancellationToken>())
            .Returns(teamLeadId);

        var (resolvedManager, resolvedLead) =
            await CrmWorkflowPrincipalResolver.ResolveOrgPrincipalsAsync(
                tenantId,
                ownerId,
                teamId,
                staffReader,
                teamReader,
                CancellationToken.None
            );

        resolvedManager.Should().Be(managerId);
        resolvedLead.Should().Be(teamLeadId);
    }

    [Fact]
    public void WorkflowEngine_ApprovalRequired_MatchesPipeRolePrefixAgainstBareAndRoleTokens()
    {
        var engine = new UniversalWorkflowEngine();
        var spec = new CRM.Application.DTOs.Workflows.WorkflowDefinitionSpec(
            Id: Guid.NewGuid().ToString("D"),
            Code: "enterprise_pipe",
            EntityType: "deal",
            NameEn: "Enterprise Pipeline",
            NameAr: "مسار الشركات",
            Version: 1,
            Stages:
            [
                new("proposal", 1, "in_progress", "Proposal"),
                new("negotiation", 2, "in_progress", "Negotiation"),
            ],
            Transitions:
            [
                new(
                    Id: "tr-prop-neg",
                    NameEn: "Advance to Negotiation",
                    NameAr: "الانتقال إلى التفاوض",
                    FromStageKeys: ["proposal"],
                    ToStageKey: "negotiation",
                    Rules:
                    [
                        new(
                            "Restrict",
                            "restrict.approval_required",
                            new Dictionary<string, string>
                            {
                                ["principals"] = "pipe_role:deal_desk",
                                ["quorum"] = "any",
                            }
                        ),
                    ]
                ),
            ]
        );

        var bareApprovedCtx = new CRM.Application.DTOs.Workflows.WorkflowEvaluationContext(
            CurrentStageKey: "proposal",
            TargetStageKey: "negotiation",
            ActorUserId: Guid.NewGuid(),
            LastTransitionActorUserId: null,
            UserPermissions: new HashSet<string>(StringComparer.OrdinalIgnoreCase),
            UserRoles: new HashSet<string>(StringComparer.OrdinalIgnoreCase),
            VisitedStageKeys: new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "proposal" },
            HasVerifiedParty: true,
            EstimatedAmount: 10000m,
            TargetCloseDate: DateTime.UtcNow.AddDays(10),
            BuyingCommitteeRoles: Array.Empty<string>(),
            AllActivitiesCompleted: true,
            HasManagerApproval: true,
            HasActiveQuote: false,
            IsSystemOrApiTrigger: false,
            ApprovedByRoles: new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "deal_desk" }
        );

        engine.EvaluateTransition(spec, bareApprovedCtx).IsAllowed.Should().BeTrue();
    }

    [Fact]
    public async Task RoleActionExecutor_AssignsActivityAndNotifiesMembers_WithoutReassignUnlessEnabled()
    {
        var tenantId = Guid.NewGuid();
        var oppId = Guid.NewGuid();
        var repId = Guid.NewGuid();
        var directorId = Guid.NewGuid();

        var opp = new CrmOpportunity
        {
            Id = oppId,
            TenantId = tenantId,
            PipelineId = Guid.NewGuid(),
            OwnerUserId = repId,
            StageKey = "negotiation",
            Title = "Global Club Rollout",
        };
        var targetStage = new CrmPipelineStage
        {
            Id = Guid.NewGuid(),
            StageKey = "legal_review",
            LabelEn = "Legal Review",
            LabelAr = "مراجعة قانونية",
        };
        var rule = new CRM.Application.DTOs.Workflows.WorkflowRuleSpec(
            "PerformAction",
            "action.assign_role_action",
            new Dictionary<string, string>
            {
                ["targetRoleKey"] = "pipe_role:commercial_director",
                ["actionTitle"] = "Review enterprise MSA clauses",
                ["dueInDays"] = "3",
                ["reassignOwner"] = "false",
            }
        );

        var settingsRepo = Substitute.For<ICrmSettingsRepository>();
        settingsRepo
            .GetOrCreateTenantSettingsAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(
                new CrmTenantSettings
                {
                    TenantId = tenantId,
                    CustomFieldsConfigJson = SampleRolesJson,
                }
            );

        var lookup = Substitute.For<Core.Application.Abstractions.Crm.ICrmTenantUserLookupReader>();
        lookup
            .SearchActiveUsersAsync(tenantId, "director@club.org", 5, Arg.Any<CancellationToken>())
            .Returns(
                new List<Core.Application.Abstractions.Crm.CrmAssigneeCandidateDto>
                {
                    new(
                        directorId,
                        "User",
                        "Commercial Director",
                        "Commercial",
                        "director@club.org"
                    ),
                }
            );

        var activityRepo = Substitute.For<ICrmSalesActivityRepository>();
        var notifier = Substitute.For<INotificationService>();
        var repUser = BuildUser(tenantId, repId, "rep@club.org");
        var enc = CreateEncryptor();

        await CrmWorkflowRoleActionExecutor.ExecuteOpportunityRoleActionAsync(
            opp,
            targetStage,
            null,
            rule,
            tenantId,
            repId,
            repUser,
            enc,
            activityRepo,
            settingsRepo,
            null,
            null,
            lookup,
            notifier,
            CancellationToken.None
        );

        opp.OwnerUserId.Should().Be(repId);
        await activityRepo
            .Received(1)
            .AddAsync(
                Arg.Is<CrmSalesActivity>(a =>
                    a.Summary == "Review enterprise MSA clauses"
                    && a.ActivityKind == SalesActivityKind.FollowUpLinked
                    && a.MetadataJson != null
                    && a.MetadataJson.Contains("assign_role_action")
                ),
                Arg.Any<CancellationToken>()
            );
        var expectedUrl = $"/crm/opportunities/{oppId:D}";
        await notifier
            .Received(1)
            .SendAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                NotificationType.Info,
                NotificationTarget.User,
                directorId,
                tenantId,
                NotificationCategory.General,
                expectedUrl,
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>()
            );

        // Now verify reassignOwner=true triggered by another actor transfers ownership and alerts displaced rep with Warning
        var managerId = Guid.NewGuid();
        var managerUser = BuildUser(tenantId, managerId, "manager@club.org");
        var handoffRule = new CRM.Application.DTOs.Workflows.WorkflowRuleSpec(
            "PerformAction",
            "action.assign_role_action",
            new Dictionary<string, string>
            {
                ["targetRoleKey"] = "pipe_role:commercial_director",
                ["actionTitle"] = "Executive Takeover",
                ["reassignOwner"] = "true",
            }
        );

        await CrmWorkflowRoleActionExecutor.ExecuteOpportunityRoleActionAsync(
            opp,
            targetStage,
            null,
            handoffRule,
            tenantId,
            managerId,
            managerUser,
            enc,
            activityRepo,
            settingsRepo,
            null,
            null,
            lookup,
            notifier,
            CancellationToken.None
        );

        var expectedDisplacedUrl = "/crm/opportunities";
        opp.OwnerUserId.Should().Be(directorId);
        await notifier
            .Received(1)
            .SendAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                NotificationType.Warning,
                NotificationTarget.User,
                repId,
                tenantId,
                NotificationCategory.General,
                expectedDisplacedUrl,
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>()
            );
    }
}
