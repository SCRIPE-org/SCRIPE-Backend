using System.Linq.Expressions;
using System.Text.Json;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using Core.Application.Common;
using Core.Application.DataExchange;
using Core.Application.Localization;
using Core.Infrastructure.Database;
using CRM.Application.Abstractions;
using CRM.Application.Authorization;
using CRM.Application.Commands.Accounts;
using CRM.Application.Commands.Leads;
using CRM.Application.Commands.Opportunities;
using CRM.Application.Commands.Settings;
using CRM.Application.DTOs.Accounts;
using CRM.Application.Queries.Accounts;
using CRM.Application.Services;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;
using CRM.Infrastructure.DataExchange;
using CRM.Infrastructure.Persistence;
using CRM.Infrastructure.Persistence.Repositories;
using CRM.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using NSubstitute;

namespace CRM.Application.Tests.Security;

/// <summary>
/// Regression tests verifying authorization, workflow, visibility, FLS, and containment invariants
/// across Opportunity transitions, Lead terminal transitions, Tenant Settings, Data Exchange, and Accounts.
/// </summary>
public sealed class CrmSecurityContainmentRegressionTests
{
    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _otherTenantId = Guid.NewGuid();
    private readonly Guid _callerUserId = Guid.NewGuid();
    private readonly Guid _colleagueUserId = Guid.NewGuid();

    private static PostgreSqlCRMDbContext CreateCrmDb(Guid tenantId, ICurrentUser? user = null)
    {
        var dbUser = user ?? Substitute.For<ICurrentUser>();
        if (user is null)
        {
            dbUser.TenantId.Returns(tenantId);
            dbUser.ContextTenantId.Returns(tenantId);
            dbUser.EffectiveTenantId.Returns(tenantId);
            dbUser.IsAuthenticated.Returns(true);
            dbUser.IsSuperAdmin.Returns(true);
        }

        var options = new DbContextOptionsBuilder<PostgreSqlCRMDbContext>()
            .UseInMemoryDatabase("crm-containment-" + Guid.NewGuid().ToString("N"))
            .Options;

        return new PostgreSqlCRMDbContext(
            options,
            new DatabaseOptions { Mode = "Single", Provider = "PostgreSql" },
            dbUser
        );
    }

    private static ICurrentUser BuildUser(
        Guid tenantId,
        Guid userId,
        bool isSystemProtectedAdmin = false,
        Guid? claimTenantId = null,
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
        user.ClaimTenantId.Returns(claimTenantId);
        user.IsSystemProtectedAdmin.Returns(isSystemProtectedAdmin);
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
        enc.Encrypt(Arg.Any<Guid>()).Returns(ci => $"enc_{ci.Arg<Guid>():N}");
        enc.TryDecrypt(Arg.Any<string>())
            .Returns(ci =>
            {
                var raw = ci.Arg<string>();
                if (string.IsNullOrWhiteSpace(raw))
                    return (Guid?)null;
                var body = raw.StartsWith("enc_", StringComparison.Ordinal) ? raw[4..] : raw;
                return Guid.TryParse(body, out var g) ? g : (Guid?)null;
            });
        return enc;
    }

    private static IRestrictedFieldsResolver CreateEmptyFls()
    {
        var fls = Substitute.For<IRestrictedFieldsResolver>();
        fls.GetRestrictedFieldsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult(new HashSet<string>(StringComparer.OrdinalIgnoreCase)));
        return fls;
    }

    private static DataExchangeExecutionContext CreateImportContext(
        Guid tenantId,
        Guid actorUserId,
        DataExchangeImportMode mode,
        params string[] mappedFields
    ) =>
        new(
            TenantId: tenantId,
            ActorUserId: actorUserId,
            JobId: Guid.NewGuid(),
            Mode: mode,
            MappedFields: mappedFields.ToHashSet(StringComparer.OrdinalIgnoreCase),
            OnboardingMode: DataExchangeIdentityOnboardingMode.StagedPendingInvite,
            AllowCreateMissingLookups: false,
            TimeZoneId: null,
            CancellationToken: CancellationToken.None
        );

    [Fact]
    public async Task MoveOpportunityStage_RejectsSelfAttestedApprovalAndCustomFieldsSpoofing_WhileHonoringServerOverride()
    {
        var enc = CreateEncryptor();
        var fls = CreateEmptyFls();
        var pipelineId = Guid.NewGuid();
        var stage1 = new CrmPipelineStage
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            PipelineId = pipelineId,
            StageKey = "default.discovery",
            LabelEn = "Discovery",
            SortOrder = 1,
        };
        var stage2 = new CrmPipelineStage
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            PipelineId = pipelineId,
            StageKey = "default.proposal",
            LabelEn = "Proposal",
            SortOrder = 2,
        };
        var stage3 = new CrmPipelineStage
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            PipelineId = pipelineId,
            StageKey = "default.negotiation",
            LabelEn = "Negotiation",
            SortOrder = 3,
        };
        var transitionsJson = """
            [
              {
                "id": "tr-disc-prop",
                "fromStageKeys": ["default.discovery"],
                "toStageKey": "default.proposal",
                "catalogRules": [
                  {
                    "category": "Restrict",
                    "ruleTypeKey": "restrict.approval_required",
                    "config": { "principals": "role:sales_manager" }
                  }
                ]
              },
              {
                "id": "tr-prop-neg",
                "fromStageKeys": ["default.proposal"],
                "toStageKey": "default.negotiation",
                "catalogRules": [
                  {
                    "category": "ValidateDetails",
                    "ruleTypeKey": "validate.active_quote",
                    "config": {}
                  }
                ]
              }
            ]
            """;
        var pipeline = new CrmPipeline
        {
            Id = pipelineId,
            TenantId = _tenantId,
            Key = "default",
            NameEn = "Default",
            IsDefault = true,
            IsActive = true,
            Version = 1,
            TransitionsJson = transitionsJson,
            Stages = [stage1, stage2, stage3],
        };

        var opp = new CrmOpportunity
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            PartyId = Guid.NewGuid(),
            Title = "Enterprise Deal",
            PipelineId = pipelineId,
            StageId = stage1.Id,
            StageKey = stage1.StageKey,
            StageLabelEnSnapshot = stage1.LabelEn,
            Status = OpportunityStatus.Open,
            EstimatedAmount = 250_000m,
            ApprovalEvidenceRef = "forged_self_attestation_token",
            OwnerUserId = _callerUserId,
            RowVersion = Guid.NewGuid().ToByteArray(),
        };

        var oppRepo = Substitute.For<ICrmOpportunityRepository>();
        var pipeRepo = Substitute.For<ICrmPipelineRepository>();
        var uow = Substitute.For<ICRMUnitOfWork>();
        var idemp = Substitute.For<ICrmIdempotencyStore>();
        var vis = Substitute.For<ICrmRecordVisibilityPolicy>();
        oppRepo.GetByIdWithTrackingAsync(opp.Id, Arg.Any<CancellationToken>()).Returns(opp);
        oppRepo
            .GetContactRolesAsync(opp.Id, Arg.Any<CancellationToken>())
            .Returns(Array.Empty<CrmDealContactRole>());
        oppRepo
            .GetStageHistoryAsync(opp.Id, Arg.Any<CancellationToken>())
            .Returns(Array.Empty<CrmOpportunityStageHistory>());
        pipeRepo.GetByIdWithStagesAsync(pipelineId, Arg.Any<CancellationToken>()).Returns(pipeline);
        vis.CanViewRecordAsync(
                opp,
                _tenantId,
                _callerUserId,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<DateTime>(),
                CrmGrantEntityType.Opportunity,
                Arg.Any<CancellationToken>()
            )
            .Returns(true);

        var repUser = BuildUser(
            _tenantId,
            _callerUserId,
            false,
            _tenantId,
            ["sales_manager"],
            "crm.opportunities.stage"
        );
        var repHandler = new MoveOpportunityStageCommandHandler(
            oppRepo,
            pipeRepo,
            uow,
            idemp,
            repUser,
            vis,
            enc,
            fls,
            workflowEngine: new UniversalWorkflowEngine()
        );

        var forgedApprovalResult = await repHandler.Handle(
            new MoveOpportunityStageCommand(
                OpportunityId: enc.Encrypt(opp.Id),
                TargetStageKey: stage2.StageKey,
                ExpectedRowVersion: Convert.ToBase64String(opp.RowVersion),
                IdempotencyKey: "stage-forged-approval",
                CustomFields: new Dictionary<string, string>
                {
                    ["approvedByRoles"] = "sales_manager",
                    ["userRoles"] = "sales_manager",
                    ["hasManagerApproval"] = "true",
                }
            ),
            CancellationToken.None
        );

        forgedApprovalResult.IsFailure.Should().BeTrue();
        forgedApprovalResult.Error.Code.Should().Be("CRM_APPROVAL_REQUIRED");

        // Now move to Proposal with a real server-authorized override + required role,
        // then test validate.active_quote cannot be bypassed by forged CustomFields.
        var managerUser = BuildUser(
            _tenantId,
            _callerUserId,
            false,
            _tenantId,
            ["sales_manager"],
            "crm.opportunities.stage",
            "crm.opportunities.stage.override"
        );
        var managerHandler = new MoveOpportunityStageCommandHandler(
            oppRepo,
            pipeRepo,
            uow,
            idemp,
            managerUser,
            vis,
            enc,
            fls,
            workflowEngine: new UniversalWorkflowEngine()
        );

        var authorizedApprovalResult = await managerHandler.Handle(
            new MoveOpportunityStageCommand(
                OpportunityId: enc.Encrypt(opp.Id),
                TargetStageKey: stage2.StageKey,
                ExpectedRowVersion: Convert.ToBase64String(opp.RowVersion),
                IdempotencyKey: "stage-authorized-approval"
            ),
            CancellationToken.None
        );
        authorizedApprovalResult.IsSuccess.Should().BeTrue();
        opp.StageKey.Should().Be(stage2.StageKey);

        var forgedQuoteResult = await managerHandler.Handle(
            new MoveOpportunityStageCommand(
                OpportunityId: enc.Encrypt(opp.Id),
                TargetStageKey: stage3.StageKey,
                ExpectedRowVersion: Convert.ToBase64String(opp.RowVersion),
                IdempotencyKey: "stage-forged-quote",
                CustomFields: new Dictionary<string, string>
                {
                    ["hasActiveQuote"] = "true",
                    ["quoteId"] = "QT-FORGED-999",
                    ["custom:quoteId"] = "QT-FORGED-999",
                }
            ),
            CancellationToken.None
        );
        forgedQuoteResult.IsFailure.Should().BeTrue();
        forgedQuoteResult.Error.Code.Should().Be("CRM_ACTIVE_QUOTE_REQUIRED");
    }

    [Fact]
    public async Task UpdateLead_EnforcesRevertAndReopenPermissions_WhilePermittingAuthorizedDisqualifiedReopen()
    {
        var enc = CreateEncryptor();
        var fls = CreateEmptyFls();
        var leadRepo = Substitute.For<ICrmLeadRepository>();
        var oppRepo = Substitute.For<ICrmOpportunityRepository>();
        var pipeRepo = Substitute.For<ICrmPipelineRepository>();
        var uow = Substitute.For<ICRMUnitOfWork>();
        var idemp = Substitute.For<ICrmIdempotencyStore>();
        var vis = Substitute.For<ICrmRecordVisibilityPolicy>();
        vis.ResolveActiveGrantsAsync(
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<DateTime>(),
                Arg.Any<CrmGrantEntityType?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(CrmActiveGrants.Empty);
        vis.CanViewRecordAsync(
                Arg.Any<CrmLead>(),
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<DateTime>(),
                CrmGrantEntityType.Lead,
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        vis.IsVisible(
                Arg.Any<CrmLead>(),
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CrmActiveGrants>()
            )
            .Returns(true);

        var convertedVersion = Guid.NewGuid().ToByteArray();
        var convertedLead = new CrmLead
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            Title = "Converted Lead",
            Status = LeadStatus.Converted,
            ConvertedOpportunityId = Guid.NewGuid(),
            OwnerUserId = _callerUserId,
            RowVersion = convertedVersion,
        };
        leadRepo
            .GetByIdWithTrackingAsync(convertedLead.Id, Arg.Any<CancellationToken>())
            .Returns(convertedLead);

        var repWithQualifyOnly = BuildUser(
            _tenantId,
            _callerUserId,
            false,
            _tenantId,
            null,
            "crm.leads.update",
            "crm.leads.qualify"
        );
        var revertHandler = new UpdateLeadCommandHandler(
            leadRepo,
            uow,
            repWithQualifyOnly,
            vis,
            enc,
            fls,
            idemp,
            oppRepo,
            pipeRepo
        );

        var unauthorizedRevert = await revertHandler.Handle(
            new UpdateLeadCommand(
                LeadId: enc.Encrypt(convertedLead.Id),
                TargetStatus: LeadStatus.Qualified,
                ExpectedRowVersion: Convert.ToBase64String(convertedVersion),
                IdempotencyKey: "lead-revert-unauth"
            ),
            CancellationToken.None
        );
        unauthorizedRevert.IsFailure.Should().BeTrue();
        unauthorizedRevert.Error.Code.Should().Be("CRM_FORBIDDEN");
        convertedLead.Status.Should().Be(LeadStatus.Converted);

        var disqVersion = Guid.NewGuid().ToByteArray();
        var disqLead = new CrmLead
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            Title = "Disqualified Lead",
            Status = LeadStatus.Disqualified,
            OwnerUserId = _callerUserId,
            RowVersion = disqVersion,
        };
        leadRepo
            .GetByIdWithTrackingAsync(disqLead.Id, Arg.Any<CancellationToken>())
            .Returns(disqLead);

        var repWithUpdateOnly = BuildUser(
            _tenantId,
            _callerUserId,
            false,
            _tenantId,
            null,
            "crm.leads.update"
        );
        var reopenUnauthHandler = new UpdateLeadCommandHandler(
            leadRepo,
            uow,
            repWithUpdateOnly,
            vis,
            enc,
            fls,
            idemp,
            oppRepo,
            pipeRepo
        );

        var unauthorizedReopen = await reopenUnauthHandler.Handle(
            new UpdateLeadCommand(
                LeadId: enc.Encrypt(disqLead.Id),
                TargetStatus: LeadStatus.Working,
                ExpectedRowVersion: Convert.ToBase64String(disqVersion),
                IdempotencyKey: "lead-reopen-unauth"
            ),
            CancellationToken.None
        );
        unauthorizedReopen.IsFailure.Should().BeTrue();
        unauthorizedReopen.Error.Code.Should().Be("CRM_FORBIDDEN");
        disqLead.Status.Should().Be(LeadStatus.Disqualified);

        var authorizedReopen = await revertHandler.Handle(
            new UpdateLeadCommand(
                LeadId: enc.Encrypt(disqLead.Id),
                TargetStatus: LeadStatus.Working,
                ExpectedRowVersion: Convert.ToBase64String(disqVersion),
                IdempotencyKey: "lead-reopen-auth"
            ),
            CancellationToken.None
        );
        authorizedReopen.IsSuccess.Should().BeTrue();
        disqLead.Status.Should().Be(LeadStatus.Working);
    }

    [Fact]
    public async Task CloseOpportunity_DeniesHqFulfillmentOutcome_WhenClaimTenantIsNullWithoutFulfillmentPermission()
    {
        var enc = CreateEncryptor();
        var fls = CreateEmptyFls();
        var oppRepo = Substitute.For<ICrmOpportunityRepository>();
        var uow = Substitute.For<ICRMUnitOfWork>();
        var idemp = Substitute.For<ICrmIdempotencyStore>();
        var vis = Substitute.For<ICrmRecordVisibilityPolicy>();
        var rowVersion = Guid.NewGuid().ToByteArray();

        var opp = new CrmOpportunity
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            PartyId = Guid.NewGuid(),
            Title = "Fulfillment Probe",
            StageKey = "default.negotiation",
            Status = OpportunityStatus.Open,
            OwnerUserId = _callerUserId,
            RowVersion = rowVersion,
        };
        oppRepo.GetByIdWithTrackingAsync(opp.Id, Arg.Any<CancellationToken>()).Returns(opp);
        vis.CanViewRecordAsync(
                opp,
                _tenantId,
                _callerUserId,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<DateTime>(),
                CrmGrantEntityType.Opportunity,
                Arg.Any<CancellationToken>()
            )
            .Returns(true);

        var unprivilegedNullClaimUser = BuildUser(
            _tenantId,
            _callerUserId,
            isSystemProtectedAdmin: false,
            claimTenantId: null,
            roles: null,
            "crm.opportunities.close"
        );

        var handler = new CloseOpportunityCommandHandler(
            oppRepo,
            uow,
            idemp,
            unprivilegedNullClaimUser,
            vis,
            enc,
            fls
        );

        var result = await handler.Handle(
            new CloseOpportunityCommand(
                OpportunityId: enc.Encrypt(opp.Id),
                Outcome: OpportunityStatus.Won,
                HqOutcomeKind: HqOutcomeKind.NewSaaS,
                ApprovalEvidenceRef: "contract_123",
                CloseNotes: "Close",
                ExpectedRowVersion: Convert.ToBase64String(rowVersion),
                IdempotencyKey: "close-fulfillment-unauth"
            ),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("CRM_VALIDATION_FAILED");
        opp.Status.Should().Be(OpportunityStatus.Open);
        await uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpdateCrmTenantSettings_PreservesWorkflowRolesWhenOmitted_AndBlocksExplicitTamperingWithoutPermission()
    {
        var repo = Substitute.For<ICrmSettingsRepository>();
        var existingSettings = new CrmTenantSettings
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            BaseCurrencyCode = "SAR",
            DefaultDealCurrencyCode = "SAR",
            CustomFieldsConfigJson =
                """{"fields":[],"crmRoles":[{"key":"vp_sales","label":"VP Sales"}]}""",
        };
        var initialVersion = existingSettings.RowVersion;
        repo.GetOrCreateTenantSettingsAsync(_tenantId, Arg.Any<CancellationToken>())
            .Returns(existingSettings);
        repo.GetOrCreateUserPreferencesAsync(_tenantId, _callerUserId, Arg.Any<CancellationToken>())
            .Returns(
                new CrmUserPreferenceSettings
                {
                    Id = Guid.NewGuid(),
                    TenantId = _tenantId,
                    UserId = _callerUserId,
                }
            );

        var settingsAdmin = BuildUser(
            _tenantId,
            _callerUserId,
            isSystemProtectedAdmin: false,
            claimTenantId: _tenantId,
            roles: null,
            "crm.overview.read",
            "crm.settings.manage"
        );
        var handler = new UpdateCrmTenantSettingsCommandHandler(repo, settingsAdmin);

        var omittedRolesUpdate = await handler.Handle(
            new UpdateCrmTenantSettingsCommand(
                BaseCurrencyCode: "SAR",
                DefaultDealCurrencyCode: "SAR",
                AutoConvertAmountsToBase: false,
                ShowDualCurrencyBadges: false,
                StageGateStrictness: "strict",
                RequireVerifiedPartyOnProposal: true,
                RequireCloseNotesOnWin: true,
                DefaultLeadSource: "Direct",
                SlaLeadResponseHours: 8,
                StalledDealThresholdDays: 14,
                CustomFieldsConfigJson: """{"fields":[{"key":"contract_ref"}]}""",
                ExpectedRowVersion: initialVersion != null
                    ? Convert.ToBase64String(initialVersion)
                    : null
            ),
            CancellationToken.None
        );

        omittedRolesUpdate.IsSuccess.Should().BeTrue();
        using (var doc = JsonDocument.Parse(existingSettings.CustomFieldsConfigJson!))
        {
            doc.RootElement.TryGetProperty("crmRoles", out var preservedRoles).Should().BeTrue();
            preservedRoles.GetArrayLength().Should().Be(1);
            preservedRoles[0].GetProperty("key").GetString().Should().Be("vp_sales");
            doc.RootElement.GetProperty("fields").GetArrayLength().Should().Be(1);
        }

        var tamperedResult = await handler.Handle(
            new UpdateCrmTenantSettingsCommand(
                BaseCurrencyCode: "SAR",
                DefaultDealCurrencyCode: "SAR",
                AutoConvertAmountsToBase: false,
                ShowDualCurrencyBadges: false,
                StageGateStrictness: "strict",
                RequireVerifiedPartyOnProposal: true,
                RequireCloseNotesOnWin: true,
                DefaultLeadSource: "Direct",
                SlaLeadResponseHours: 8,
                StalledDealThresholdDays: 14,
                CustomFieldsConfigJson: """{"fields":[],"crmRoles":[{"key":"rogue_admin"}]}""",
                ExpectedRowVersion: existingSettings.RowVersion != null
                    ? Convert.ToBase64String(existingSettings.RowVersion)
                    : null
            ),
            CancellationToken.None
        );

        tamperedResult.IsFailure.Should().BeTrue();
        tamperedResult.Error.Code.Should().Be("CRM_WORKFLOW_ROLES_MANAGE_FORBIDDEN");

        var malformedResult = await handler.Handle(
            new UpdateCrmTenantSettingsCommand(
                BaseCurrencyCode: "SAR",
                DefaultDealCurrencyCode: "SAR",
                AutoConvertAmountsToBase: false,
                ShowDualCurrencyBadges: false,
                StageGateStrictness: "strict",
                RequireVerifiedPartyOnProposal: true,
                RequireCloseNotesOnWin: true,
                DefaultLeadSource: "Direct",
                SlaLeadResponseHours: 8,
                StalledDealThresholdDays: 14,
                CustomFieldsConfigJson: "{not-json",
                ExpectedRowVersion: existingSettings.RowVersion != null
                    ? Convert.ToBase64String(existingSettings.RowVersion)
                    : null
            ),
            CancellationToken.None
        );
        malformedResult.IsFailure.Should().BeTrue();
        malformedResult.Error.Code.Should().Be("CRM_VALIDATION_FAILED");
    }

    [Fact]
    public async Task EntityLookupProvider_EnforcesVisibilityAndFlsAcrossSearchResolveAndNaturalKeyBatch()
    {
        var caller = BuildUser(_tenantId, _callerUserId, false, _tenantId, null, "crm.leads.read");
        await using var db = CreateCrmDb(_tenantId, caller);

        var ownAccPartyId = Guid.NewGuid();
        var otherAccPartyId = Guid.NewGuid();
        var ownConPartyId = Guid.NewGuid();
        var otherConPartyId = Guid.NewGuid();

        var ownLead = new CrmLead
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            Title = "Visible Sponsor Lead",
            Email = "visible@club.test",
            CompanyName = "Visible Holding",
            OwnerUserId = _callerUserId,
        };
        var colleagueLead = new CrmLead
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            Title = "Hidden Colleague Lead",
            Email = "hidden@club.test",
            CompanyName = "Hidden Holding",
            OwnerUserId = _colleagueUserId,
        };
        var foreignLead = new CrmLead
        {
            Id = Guid.NewGuid(),
            TenantId = _otherTenantId,
            Title = "Foreign Tenant Lead",
            Email = "foreign@club.test",
            OwnerUserId = _callerUserId,
        };
        var ownOpp = new CrmOpportunity
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            Title = "Visible Broadcast Deal",
            StageKey = "default.proposal",
            StageLabelEnSnapshot = "Proposal",
            OwnerUserId = _callerUserId,
        };
        var colleagueOpp = new CrmOpportunity
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            Title = "Hidden Broadcast Deal",
            StageKey = "default.proposal",
            StageLabelEnSnapshot = "Proposal",
            OwnerUserId = _colleagueUserId,
        };
        var ownAcc = new CrmAccountPartyRef
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            PartyId = ownAccPartyId,
            CommercialTierCode = "Enterprise",
            OwnerUserId = _callerUserId,
        };
        var colleagueAcc = new CrmAccountPartyRef
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            PartyId = otherAccPartyId,
            CommercialTierCode = "Platinum",
            OwnerUserId = _colleagueUserId,
        };
        var ownContact = new CrmContactPartyRef
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            PersonPartyId = ownConPartyId,
            JobTitleSnapshot = "Commercial VP",
            OwnerUserId = _callerUserId,
        };
        var colleagueContact = new CrmContactPartyRef
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            PersonPartyId = otherConPartyId,
            JobTitleSnapshot = "Hidden CFO",
            OwnerUserId = _colleagueUserId,
        };
        var ownAct = new CrmSalesActivity
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            LeadId = ownLead.Id,
            ActivityKind = SalesActivityKind.CallLog,
            Summary = "Visible Call",
            ActorUserId = _callerUserId,
            ActorDisplaySnapshot = "Caller Rep",
            OccurredAtUtc = DateTime.UtcNow,
        };
        var colleagueAct = new CrmSalesActivity
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            LeadId = colleagueLead.Id,
            ActivityKind = SalesActivityKind.Note,
            Summary = "Hidden Note",
            ActorUserId = _colleagueUserId,
            ActorDisplaySnapshot = "Colleague Rep",
            OccurredAtUtc = DateTime.UtcNow,
        };

        db.Leads.AddRange(ownLead, colleagueLead, foreignLead);
        db.Opportunities.AddRange(ownOpp, colleagueOpp);
        db.AccountPartyRefs.AddRange(ownAcc, colleagueAcc);
        db.ContactPartyRefs.AddRange(ownContact, colleagueContact);
        db.SalesActivities.AddRange(ownAct, colleagueAct);
        await db.SaveChangesAsync();

        var partyRead = Substitute.For<ICrmContactDirectoryReadService>();
        partyRead
            .GetContactSummaryAsync(ownAccPartyId, Arg.Any<CancellationToken>())
            .Returns(
                new CrmContactMaskedSummaryDto(
                    ownAccPartyId,
                    "Visible Org",
                    null,
                    "Organization",
                    true
                )
            );
        partyRead
            .GetContactSummaryAsync(otherAccPartyId, Arg.Any<CancellationToken>())
            .Returns(
                new CrmContactMaskedSummaryDto(
                    otherAccPartyId,
                    "Hidden Org",
                    null,
                    "Organization",
                    true
                )
            );
        partyRead
            .GetContactSummaryAsync(ownConPartyId, Arg.Any<CancellationToken>())
            .Returns(
                new CrmContactMaskedSummaryDto(ownConPartyId, "Visible Person", null, "Person", true)
            );
        partyRead
            .GetContactSummariesBatchAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new Dictionary<Guid, CrmContactMaskedSummaryDto>
                {
                    [ownAccPartyId] = new(ownAccPartyId, "Visible Org", null, "Organization", true),
                    [otherAccPartyId] = new(
                        otherAccPartyId,
                        "Hidden Org",
                        null,
                        "Organization",
                        true
                    ),
                    [ownConPartyId] = new(ownConPartyId, "Visible Person", null, "Person", true),
                    [otherConPartyId] = new(otherConPartyId, "Hidden Person", null, "Person", true),
                }
            );
        partyRead
            .ResolveContactIdsBatchAsync(
                "Organization",
                Arg.Any<IReadOnlyCollection<string>>(),
                Arg.Any<IReadOnlyCollection<string>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new CrmContactBatchMatchResult(
                    new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase)
                    {
                        ["Visible Org"] = ownAccPartyId,
                        ["Hidden Org"] = otherAccPartyId,
                    },
                    new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase)
                )
            );
        partyRead
            .ResolveContactIdsBatchAsync(
                "Person",
                Arg.Any<IReadOnlyCollection<string>>(),
                Arg.Any<IReadOnlyCollection<string>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new CrmContactBatchMatchResult(
                    new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase)
                    {
                        ["Visible Person"] = ownConPartyId,
                        ["Hidden Person"] = otherConPartyId,
                    },
                    new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase)
                )
            );

        var fls = Substitute.For<IRestrictedFieldsResolver>();
        fls.GetRestrictedFieldsAsync("crm.leads", Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "CompanyName" });
        fls.GetRestrictedFieldsAsync("crm.opportunities", Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "StageKey" });
        fls.GetRestrictedFieldsAsync("crm.accounts", Arg.Any<CancellationToken>())
            .Returns(
                new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "CommercialTierCode" }
            );
        fls.GetRestrictedFieldsAsync("crm.contacts", Arg.Any<CancellationToken>())
            .Returns(
                new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                {
                    "FullNameEn",
                    "JobTitleSnapshot",
                }
            );
        fls.GetRestrictedFieldsAsync("crm.activities", Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Kind" });

        var visibility = new CrmRecordVisibilityPolicy(db);
        var provider = new CrmEntityLookupProvider(db, partyRead, fls, caller, visibility);
        var scope = EntityLookupScope.ForTenants([_tenantId]);

        (
            await provider.SearchAsync(
                new EntityLookupRequest("crm.lead", null, 1, 20),
                scope,
                CancellationToken.None
            )
        )
            .Items.Select(i => i.Item.Id)
            .Should()
            .BeEquivalentTo([ownLead.Id]);
        (
            await provider.SearchAsync(
                new EntityLookupRequest("crm.opportunity", null, 1, 20),
                scope,
                CancellationToken.None
            )
        )
            .Items.Select(i => i.Item.Id)
            .Should()
            .BeEquivalentTo([ownOpp.Id]);
        (
            await provider.SearchAsync(
                new EntityLookupRequest("crm.account", null, 1, 20),
                scope,
                CancellationToken.None
            )
        )
            .Items.Select(i => i.Item.Id)
            .Should()
            .BeEquivalentTo([ownAcc.Id]);
        (
            await provider.SearchAsync(
                new EntityLookupRequest("crm.activity", null, 1, 20),
                scope,
                CancellationToken.None
            )
        )
            .Items.Select(i => i.Item.Id)
            .Should()
            .BeEquivalentTo([ownAct.Id]);

        (await provider.ResolveAsync("crm.lead", colleagueLead.Id, scope, CancellationToken.None))
            .Should()
            .BeNull();
        (await provider.ResolveAsync("crm.lead", foreignLead.Id, scope, CancellationToken.None))
            .Should()
            .BeNull();
        (
            await provider.ResolveAsync(
                "crm.opportunity",
                colleagueOpp.Id,
                scope,
                CancellationToken.None
            )
        )
            .Should()
            .BeNull();
        (await provider.ResolveAsync("crm.account", colleagueAcc.Id, scope, CancellationToken.None))
            .Should()
            .BeNull();
        (
            await provider.ResolveAsync(
                "crm.contact",
                colleagueContact.Id,
                scope,
                CancellationToken.None
            )
        )
            .Should()
            .BeNull();
        (
            await provider.ResolveAsync(
                "crm.activity",
                colleagueAct.Id,
                scope,
                CancellationToken.None
            )
        )
            .Should()
            .BeNull();

        var resolvedOwnLead = await provider.ResolveAsync(
            "crm.lead",
            ownLead.Id,
            scope,
            CancellationToken.None
        );
        resolvedOwnLead.Should().NotBeNull();
        resolvedOwnLead!.Item.Secondary.Should().BeNull();

        var resolvedOwnOpp = await provider.ResolveAsync(
            "crm.opportunity",
            ownOpp.Id,
            scope,
            CancellationToken.None
        );
        resolvedOwnOpp!.Item.Secondary.Should().BeNull();

        var resolvedOwnAccount = await provider.ResolveAsync(
            "crm.account",
            ownAcc.Id,
            scope,
            CancellationToken.None
        );
        resolvedOwnAccount!.Item.Secondary.Should().BeNull();

        var resolvedOwnContact = await provider.ResolveAsync(
            "crm.contact",
            ownContact.Id,
            scope,
            CancellationToken.None
        );
        resolvedOwnContact!.Item.DisplayName.Should().Be(ownContact.Id.ToString());
        resolvedOwnContact.Item.Secondary.Should().BeNull();

        var resolvedOwnActivity = await provider.ResolveAsync(
            "crm.activity",
            ownAct.Id,
            scope,
            CancellationToken.None
        );
        resolvedOwnActivity!.Item.Secondary.Should().BeNull();

        var leadBatch = await provider.ResolveByNaturalKeysBatchAsync(
            "crm.lead",
            ["visible@club.test", "hidden@club.test"],
            scope,
            CancellationToken.None
        );
        leadBatch.Should().ContainKey("visible@club.test");
        leadBatch.Should().NotContainKey("hidden@club.test");

        var oppBatch = await provider.ResolveByNaturalKeysBatchAsync(
            "crm.opportunity",
            ["Visible Broadcast Deal", "Hidden Broadcast Deal"],
            scope,
            CancellationToken.None
        );
        oppBatch.Should().ContainKey("Visible Broadcast Deal");
        oppBatch.Should().NotContainKey("Hidden Broadcast Deal");

        var accBatch = await provider.ResolveByNaturalKeysBatchAsync(
            "crm.account",
            ["Visible Org", "Hidden Org"],
            scope,
            CancellationToken.None
        );
        accBatch.Should().ContainKey("Visible Org");
        accBatch.Should().NotContainKey("Hidden Org");
    }

    [Fact]
    public async Task DataExchangeBulkImport_EnforcesVisibilityTenantIsolationTerminalStateAndWriteFls()
    {
        var caller = BuildUser(
            _tenantId,
            _callerUserId,
            false,
            _tenantId,
            null,
            "crm.leads.update"
        );
        await using var db = CreateCrmDb(_tenantId, caller);

        var pipelineId = Guid.NewGuid();
        var defaultPipeline = new CrmPipeline
        {
            Id = pipelineId,
            TenantId = _tenantId,
            Key = "default",
            NameEn = "Default",
            IsDefault = true,
            IsActive = true,
            Stages =
            [
                new CrmPipelineStage
                {
                    Id = Guid.NewGuid(),
                    TenantId = _tenantId,
                    PipelineId = pipelineId,
                    StageKey = "default.discovery",
                    LabelEn = "Discovery",
                    SortOrder = 1,
                },
            ],
        };
        db.Pipelines.Add(defaultPipeline);

        var colleagueLead = new CrmLead
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            Title = "Colleague Lead",
            Email = "colleague-lead@club.test",
            Source = "Referral",
            Status = LeadStatus.New,
            OwnerUserId = _colleagueUserId,
        };
        var convertedOwnLead = new CrmLead
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            Title = "Own Converted Lead",
            Email = "converted-own@club.test",
            Source = "Website",
            Status = LeadStatus.Converted,
            OwnerUserId = _callerUserId,
        };
        var ownLead = new CrmLead
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            Title = "Own Open Lead",
            Email = "own-open@club.test",
            Source = "Website",
            Status = LeadStatus.New,
            OwnerUserId = _callerUserId,
        };
        var colleagueAccount = new CrmAccountPartyRef
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            PartyId = Guid.NewGuid(),
            OwnerUserId = _colleagueUserId,
        };
        var ownAccount = new CrmAccountPartyRef
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            PartyId = Guid.NewGuid(),
            OwnerUserId = _callerUserId,
        };
        var colleagueOpp = new CrmOpportunity
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            Title = "Colleague Deal",
            PipelineId = pipelineId,
            StageId = defaultPipeline.Stages.First().Id,
            StageKey = "default.discovery",
            StageLabelEnSnapshot = "Discovery",
            Status = OpportunityStatus.Open,
            EstimatedAmount = 10_000m,
            OwnerUserId = _colleagueUserId,
        };
        var ownOpp = new CrmOpportunity
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            Title = "Own Open Deal",
            PipelineId = pipelineId,
            StageId = defaultPipeline.Stages.First().Id,
            StageKey = "default.discovery",
            StageLabelEnSnapshot = "Discovery",
            Status = OpportunityStatus.Open,
            EstimatedAmount = 10_000m,
            OwnerUserId = _callerUserId,
        };

        db.Leads.AddRange(colleagueLead, convertedOwnLead, ownLead);
        db.AccountPartyRefs.AddRange(colleagueAccount, ownAccount);
        db.Opportunities.AddRange(colleagueOpp, ownOpp);
        await db.SaveChangesAsync();

        var fls = Substitute.For<IRestrictedFieldsResolver>();
        fls.GetRestrictedFieldsAsync("crm.leads", Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "EstimatedValue" });
        fls.GetRestrictedFieldsAsync("crm.opportunities", Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "EstimatedAmount" });
        fls.GetRestrictedFieldsAsync("crm.activities", Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "BodyText" });

        var visibility = new CrmRecordVisibilityPolicy(db);
        var leadProvider = new CrmLeadDataExchangeProvider(db, caller, visibility, fls);

        var leadCtx = CreateImportContext(
            _tenantId,
            _callerUserId,
            DataExchangeImportMode.Upsert,
            "Email",
            "Title",
            "EstimatedValue"
        );
        var leadResult = await leadProvider.ExecuteChunkAsync(
            [
                new DataExchangeRowPayload(
                    "Leads",
                    2,
                    null,
                    new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
                    {
                        ["Email"] = "colleague-lead@club.test",
                        ["Title"] = "Hijacked",
                    },
                    new()
                ),
                new DataExchangeRowPayload(
                    "Leads",
                    3,
                    null,
                    new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
                    {
                        ["Email"] = "converted-own@club.test",
                        ["Title"] = "Mutated Converted Title",
                    },
                    new()
                ),
                new DataExchangeRowPayload(
                    "Leads",
                    4,
                    null,
                    new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
                    {
                        ["Email"] = "own-open@club.test",
                        ["EstimatedValue"] = "999999",
                    },
                    new()
                ),
                new DataExchangeRowPayload(
                    "Leads",
                    5,
                    null,
                    new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
                    {
                        ["Email"] = "brand-new@club.test",
                        ["Title"] = "Clean New Lead",
                    },
                    new()
                ),
            ],
            leadCtx
        );

        leadResult.Outcomes[0].Success.Should().BeFalse();
        leadResult.Outcomes[0].ErrorCode.Should().Be("ACCESS_DENIED");
        leadResult.Outcomes[1].Success.Should().BeFalse();
        leadResult.Outcomes[1].ErrorCode.Should().Be("TERMINAL_STATUS_NOT_ALLOWED");
        leadResult.Outcomes[2].Success.Should().BeFalse();
        leadResult.Outcomes[2].ErrorCode.Should().Be(ErrorCodes.FieldRestricted);
        leadResult.Outcomes[3].Success.Should().BeTrue();
        (await db.Leads.CountAsync(l => l.Email == "colleague-lead@club.test")).Should().Be(1);
        (await db.Leads.SingleAsync(l => l.Id == colleagueLead.Id))
            .Title.Should()
            .Be("Colleague Lead");
        (await db.Leads.SingleAsync(l => l.Id == convertedOwnLead.Id))
            .Title.Should()
            .Be("Own Converted Lead");

        var pipeRepo = Substitute.For<ICrmPipelineRepository>();
        pipeRepo.EnsureDefaultPipelineAsync(Arg.Any<CancellationToken>()).Returns(defaultPipeline);
        var oppProvider = new CrmOpportunityDataExchangeProvider(
            db,
            pipeRepo,
            Substitute.For<ICrmContactDirectoryReadService>(),
            null,
            caller,
            visibility,
            fls
        );
        var oppCtx = CreateImportContext(
            _tenantId,
            _callerUserId,
            DataExchangeImportMode.Upsert,
            "Title",
            "Account",
            "EstimatedAmount"
        );
        var oppResult = await oppProvider.ExecuteChunkAsync(
            [
                new DataExchangeRowPayload(
                    "Opps",
                    2,
                    null,
                    new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
                    {
                        ["Title"] = "Colleague Deal",
                    },
                    new()
                ),
                new DataExchangeRowPayload(
                    "Opps",
                    3,
                    null,
                    new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
                    {
                        ["Title"] = "New Deal On Hidden Account",
                        ["Account"] = "Hidden",
                    },
                    new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase)
                    {
                        ["Account"] = colleagueAccount.Id,
                    }
                ),
                new DataExchangeRowPayload(
                    "Opps",
                    4,
                    null,
                    new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
                    {
                        ["Title"] = "Own Open Deal",
                        ["EstimatedAmount"] = "500000",
                    },
                    new()
                ),
                new DataExchangeRowPayload(
                    "Opps",
                    5,
                    null,
                    new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
                    {
                        ["Title"] = "Allowed New Deal",
                        ["Account"] = "Own",
                    },
                    new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase)
                    {
                        ["Account"] = ownAccount.Id,
                    }
                ),
            ],
            oppCtx
        );

        oppResult.Outcomes[0].Success.Should().BeFalse();
        oppResult.Outcomes[0].ErrorCode.Should().Be("ACCESS_DENIED");
        oppResult.Outcomes[1].Success.Should().BeFalse();
        oppResult.Outcomes[1].ErrorCode.Should().Be("ACCESS_DENIED");
        oppResult.Outcomes[2].Success.Should().BeFalse();
        oppResult.Outcomes[2].ErrorCode.Should().Be(ErrorCodes.FieldRestricted);
        oppResult.Outcomes[3].Success.Should().BeTrue();

        // Cross-tenant import context fails closed
        var foreignCtx = CreateImportContext(
            _otherTenantId,
            _callerUserId,
            DataExchangeImportMode.Insert,
            "Email",
            "Title"
        );
        var forbiddenResult = await leadProvider.ExecuteChunkAsync(
            [
                new DataExchangeRowPayload(
                    "Leads",
                    2,
                    null,
                    new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
                    {
                        ["Email"] = "x@y.com",
                        ["Title"] = "X",
                    },
                    new()
                ),
            ],
            foreignCtx
        );
        forbiddenResult.Outcomes[0].Success.Should().BeFalse();
        forbiddenResult.Outcomes[0].ErrorCode.Should().Be("CRM_FORBIDDEN");

        // Activity bulk import enforces parent record visibility and Write FLS
        var actProvider = new CrmActivityDataExchangeProvider(
            db,
            Substitute.For<ICrmContactDirectoryReadService>(),
            null,
            caller,
            visibility,
            fls
        );
        var actCtx = CreateImportContext(
            _tenantId,
            _callerUserId,
            DataExchangeImportMode.Insert,
            "ActivityKind",
            "Summary",
            "Lead",
            "BodyText"
        );
        var actResult = await actProvider.ExecuteChunkAsync(
            [
                new DataExchangeRowPayload(
                    "Activities",
                    2,
                    null,
                    new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
                    {
                        ["ActivityKind"] = "Note",
                        ["Summary"] = "Cross-owner parent note",
                        ["Lead"] = "Colleague Lead",
                    },
                    new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase)
                    {
                        ["Lead"] = colleagueLead.Id,
                    }
                ),
                new DataExchangeRowPayload(
                    "Activities",
                    3,
                    null,
                    new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
                    {
                        ["ActivityKind"] = "Note",
                        ["Summary"] = "Restricted field write",
                        ["Lead"] = "Own Open Lead",
                        ["BodyText"] = "Restricted detail",
                    },
                    new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase)
                    {
                        ["Lead"] = ownLead.Id,
                    }
                ),
                new DataExchangeRowPayload(
                    "Activities",
                    4,
                    null,
                    new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
                    {
                        ["ActivityKind"] = "Note",
                        ["Summary"] = "Allowed activity",
                        ["Lead"] = "Own Open Lead",
                    },
                    new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase)
                    {
                        ["Lead"] = ownLead.Id,
                    }
                ),
            ],
            actCtx
        );
        actResult.Outcomes[0].Success.Should().BeFalse();
        actResult.Outcomes[0].ErrorCode.Should().Be("ACCESS_DENIED");
        actResult.Outcomes[1].Success.Should().BeFalse();
        actResult.Outcomes[1].ErrorCode.Should().Be(ErrorCodes.FieldRestricted);
        actResult.Outcomes[2].Success.Should().BeTrue();
    }

    [Fact]
    public async Task AccountsListAndDetailQueries_MaskRestrictedFieldsAndSuppressSearchFilterAndSortOracles()
    {
        var caller = BuildUser(
            _tenantId,
            _callerUserId,
            false,
            _tenantId,
            null,
            "crm.accounts.read",
            "crm.accounts.update"
        );
        await using var db = CreateCrmDb(_tenantId, caller);

        var partyId = Guid.NewGuid();
        var account = new CrmAccountPartyRef
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            PartyId = partyId,
            CommercialTierCode = "VIP",
            PreferredCurrencyCode = "EUR",
            CommercialNotes = "Confidential executive discount terms",
            OwnerUserId = _callerUserId,
        };
        db.AccountPartyRefs.Add(account);
        await db.SaveChangesAsync();

        var accountRepo = new CrmAccountPartyRefRepository(db);
        var contactRepo = Substitute.For<ICrmContactPartyRefRepository>();
        var oppRepo = Substitute.For<ICrmOpportunityRepository>();
        var visibility = new CrmRecordVisibilityPolicy(db);
        var enc = CreateEncryptor();

        contactRepo
            .GetPagedAsync(
                1,
                100,
                Arg.Any<Expression<Func<CrmContactPartyRef, bool>>>(),
                ct: Arg.Any<CancellationToken>()
            )
            .Returns((Array.Empty<CrmContactPartyRef>(), 0));
        oppRepo
            .GetPagedAsync(
                1,
                100,
                Arg.Any<Expression<Func<CrmOpportunity, bool>>>(),
                ct: Arg.Any<CancellationToken>()
            )
            .Returns((Array.Empty<CrmOpportunity>(), 0));

        var partyRead = Substitute.For<ICrmContactDirectoryReadService>();
        partyRead
            .GetContactSummaryAsync(partyId, Arg.Any<CancellationToken>())
            .Returns(
                new CrmContactMaskedSummaryDto(
                    partyId,
                    "Top Secret Org",
                    "شركة سرية",
                    "Organization",
                    true
                )
            );
        partyRead
            .GetContactSummariesBatchAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new Dictionary<Guid, CrmContactMaskedSummaryDto>
                {
                    [partyId] = new(partyId, "Top Secret Org", "شركة سرية", "Organization", true),
                }
            );

        var fls = Substitute.For<IRestrictedFieldsResolver>();
        fls.GetRestrictedFieldsAsync("crm.accounts", Arg.Any<CancellationToken>())
            .Returns(
                new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                {
                    "commercialNotes",
                    "commercialTierCode",
                    "preferredCurrencyCode",
                    "organizationNameEn",
                    "organizationNameAr",
                    "email",
                    "phone",
                }
            );
        fls.GetRestrictedFieldsAsync("crm.contacts", Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>());
        fls.GetRestrictedFieldsAsync("crm.opportunities", Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>());

        var listHandler = new GetAccountsQueryHandler(
            accountRepo,
            contactRepo,
            oppRepo,
            visibility,
            caller,
            enc,
            partyRead,
            fls
        );

        // 1. Direct list masks all restricted fields
        var listResult = await listHandler.Handle(
            new GetAccountsQuery(1, 20),
            CancellationToken.None
        );
        listResult.IsSuccess.Should().BeTrue();
        listResult.Value.Items.Should().HaveCount(1);
        var listed = listResult.Value.Items[0];
        listed.PartyLegalNameEn.Should().NotContain("Top Secret");
        listed.PartyLegalNameAr.Should().BeNull();
        listed.CommercialTierCode.Should().BeNull();
        listed.PreferredCurrencyCode.Should().BeNull();
        listed.CommercialNotes.Should().BeNull();

        // 2. Search on restricted notes/tier/name/email returns empty & never sends restricted search flags to PartyKernel
        var searchOracle = await listHandler.Handle(
            new GetAccountsQuery(1, 20, Search: "Confidential"),
            CancellationToken.None
        );
        searchOracle.IsSuccess.Should().BeTrue();
        searchOracle.Value.Items.Should().BeEmpty();
        await partyRead
            .DidNotReceive()
            .SearchContactIdsAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Is(true),
                Arg.Any<bool>(),
                Arg.Any<bool>(),
                Arg.Any<int>(),
                Arg.Any<CancellationToken>()
            );

        // 3. Tier filter oracle returns empty when commercialTierCode is restricted
        var tierOracle = await listHandler.Handle(
            new GetAccountsQuery(1, 20, TierCode: "VIP"),
            CancellationToken.None
        );
        tierOracle.IsSuccess.Should().BeTrue();
        tierOracle.Value.Items.Should().BeEmpty();

        // 4. 360 Detail endpoint masks restricted Account fields
        var detailHandler = new GetAccountByIdQueryHandler(
            accountRepo,
            contactRepo,
            oppRepo,
            visibility,
            caller,
            enc,
            partyRead,
            fls
        );
        var detailResult = await detailHandler.Handle(
            new GetAccountByIdQuery(enc.Encrypt(account.Id)),
            CancellationToken.None
        );
        detailResult.IsSuccess.Should().BeTrue();
        detailResult.Value.PartyLegalNameEn.Should().NotContain("Top Secret");
        detailResult.Value.PartyLegalNameAr.Should().BeNull();
        detailResult.Value.CommercialTierCode.Should().BeNull();
        detailResult.Value.PreferredCurrencyCode.Should().BeNull();
        detailResult.Value.CommercialNotes.Should().BeNull();
    }

    [Fact]
    public async Task AccountsListQuery_SuppressesRestrictedNotesSearchOracleWhenSortedByPartyName_AndAppliesOrdinalIgnoreCaseMasking()
    {
        var caller = BuildUser(
            _tenantId,
            _callerUserId,
            false,
            _tenantId,
            null,
            "crm.accounts.read"
        );
        await using var db = CreateCrmDb(_tenantId, caller);

        var partyId = Guid.NewGuid();
        var account = new CrmAccountPartyRef
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            PartyId = partyId,
            CommercialTierCode = "VIP",
            PreferredCurrencyCode = "EUR",
            CommercialNotes = "Confidential merger negotiation discount",
            IsActive = true,
            OwnerUserId = _callerUserId,
        };
        db.AccountPartyRefs.Add(account);
        await db.SaveChangesAsync();

        var accountRepo = new CrmAccountPartyRefRepository(db);
        var contactRepo = Substitute.For<ICrmContactPartyRefRepository>();
        var oppRepo = Substitute.For<ICrmOpportunityRepository>();
        var visibility = new CrmRecordVisibilityPolicy(db);
        var enc = CreateEncryptor();

        contactRepo
            .GetPagedAsync(
                1,
                100,
                Arg.Any<Expression<Func<CrmContactPartyRef, bool>>>(),
                ct: Arg.Any<CancellationToken>()
            )
            .Returns((Array.Empty<CrmContactPartyRef>(), 0));
        oppRepo
            .GetPagedAsync(
                1,
                100,
                Arg.Any<Expression<Func<CrmOpportunity, bool>>>(),
                ct: Arg.Any<CancellationToken>()
            )
            .Returns((Array.Empty<CrmOpportunity>(), 0));

        var partyRead = Substitute.For<ICrmContactDirectoryReadService>();
        partyRead
            .GetContactSummariesBatchAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new Dictionary<Guid, CrmContactMaskedSummaryDto>
                {
                    [partyId] = new(partyId, "Ahly Sports Co", "الأهلي", "Organization", true),
                }
            );
        partyRead
            .SearchContactIdsAsync(
                "Organization",
                Arg.Any<string>(),
                Arg.Any<bool>(),
                Arg.Any<bool>(),
                Arg.Any<bool>(),
                Arg.Any<int>(),
                Arg.Any<CancellationToken>()
            )
            .Returns([]);

        // Case-sensitive HashSet with PascalCase key verifies ContainsAny OrdinalIgnoreCase behavior
        var fls = Substitute.For<IRestrictedFieldsResolver>();
        fls.GetRestrictedFieldsAsync("crm.accounts", Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>(StringComparer.Ordinal) { "CommercialNotes" });
        fls.GetRestrictedFieldsAsync("crm.contacts", Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>());
        fls.GetRestrictedFieldsAsync("crm.opportunities", Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>());

        var listHandler = new GetAccountsQueryHandler(
            accountRepo,
            contactRepo,
            oppRepo,
            visibility,
            caller,
            enc,
            partyRead,
            fls
        );

        // Sorting by partyLegalNameEn must NOT bypass restricted commercialNotes search exclusion
        var oracleSearch = await listHandler.Handle(
            new GetAccountsQuery(1, 20, Search: "merger", SortBy: "partyLegalNameEn"),
            CancellationToken.None
        );
        oracleSearch.IsSuccess.Should().BeTrue();
        oracleSearch.Value.Items.Should().BeEmpty();

        // Normal sorted listing returns the record with CommercialNotes masked despite PascalCase FLS key
        var sortedList = await listHandler.Handle(
            new GetAccountsQuery(1, 20, SortBy: "partyLegalNameEn"),
            CancellationToken.None
        );
        sortedList.IsSuccess.Should().BeTrue();
        sortedList.Value.Items.Should().HaveCount(1);
        sortedList.Value.Items[0].CommercialNotes.Should().BeNull();
        sortedList.Value.Items[0].CommercialTierCode.Should().Be("VIP");
    }

    [Fact]
    public async Task DataExchangeLookupImportAndExport_FailClosedWhenSecurityDependenciesAreNull()
    {
        await using var db = CreateCrmDb(_tenantId);
        var caller = BuildUser(_tenantId, _callerUserId, false, _tenantId, null);
        var visibility = new CrmRecordVisibilityPolicy(db);
        var fls = Substitute.For<IRestrictedFieldsResolver>();
        fls.GetRestrictedFieldsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult(new HashSet<string>(StringComparer.OrdinalIgnoreCase)));

        var lead = new CrmLead
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            Title = "Confidential Stadium Lead",
            Email = "secret@stadium.test",
            OwnerUserId = _callerUserId,
        };
        db.Leads.Add(lead);
        await db.SaveChangesAsync();

        var scope = EntityLookupScope.ForTenants([_tenantId]);
        var nullSecLookup = new CrmEntityLookupProvider(
            db,
            Substitute.For<ICrmContactDirectoryReadService>(),
            fls
        );
        var searchResult = await nullSecLookup.SearchAsync(
            new EntityLookupRequest("crm.lead", "Confidential", 1, 10),
            scope,
            CancellationToken.None
        );
        searchResult.TotalCount.Should().Be(0);
        searchResult.Items.Should().BeEmpty();

        var resolved = await nullSecLookup.ResolveByNaturalKeysBatchAsync(
            "crm.lead",
            ["Confidential Stadium Lead"],
            scope,
            CancellationToken.None
        );
        resolved.Should().BeEmpty();

        var importRow = new DataExchangeRowPayload(
            "Leads",
            2,
            null,
            new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
            {
                ["Title"] = "Unauthorized Inject",
                ["Email"] = "inject@club.test",
            },
            new()
        );
        var importCtx = CreateImportContext(
            _tenantId,
            _callerUserId,
            DataExchangeImportMode.Insert,
            "Title",
            "Email"
        );

        var nullAllLeadProvider = new CrmLeadDataExchangeProvider(db);
        var nullAllResult = await nullAllLeadProvider.ExecuteChunkAsync([importRow], importCtx);
        nullAllResult.Outcomes.Single().Success.Should().BeFalse();
        nullAllResult.Outcomes.Single().ErrorCode.Should().Be("CRM_FORBIDDEN");
        (await db.Leads.CountAsync()).Should().Be(1);

        var nullFlsLeadProvider = new CrmLeadDataExchangeProvider(
            db,
            caller,
            visibility,
            restrictedFieldsResolver: null
        );
        var nullFlsResult = await nullFlsLeadProvider.ExecuteChunkAsync([importRow], importCtx);
        nullFlsResult.Outcomes.Single().Success.Should().BeFalse();
        nullFlsResult.Outcomes.Single().ErrorCode.Should().Be("CRM_FORBIDDEN");
        (await db.Leads.CountAsync()).Should().Be(1);

        var exported = new List<IReadOnlyDictionary<string, string?>>();
        await foreach (
            var row in nullAllLeadProvider.ExportRowsAsync(
                new DataExchangeExportQuery(
                    _tenantId,
                    null,
                    ["Id", "Title"],
                    null,
                    new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                )
            )
        )
        {
            exported.Add(row);
        }
        exported.Should().BeEmpty();

        var nullOppProvider = new CrmOpportunityDataExchangeProvider(
            db,
            Substitute.For<ICrmPipelineRepository>(),
            Substitute.For<ICrmContactDirectoryReadService>()
        );
        var oppResult = await nullOppProvider.ExecuteChunkAsync(
            [
                new DataExchangeRowPayload(
                    "Opps",
                    2,
                    null,
                    new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
                    {
                        ["Title"] = "Blocked Opportunity",
                    },
                    new()
                ),
            ],
            CreateImportContext(_tenantId, _callerUserId, DataExchangeImportMode.Insert, "Title")
        );
        oppResult.Outcomes.Single().Success.Should().BeFalse();
        oppResult.Outcomes.Single().ErrorCode.Should().Be("CRM_FORBIDDEN");
        (await db.Opportunities.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task UpdateCrmTenantSettings_HandlesPrettyPrintedCrmRolesWithoutFalseForbidden_AndRejectsInvalidJsonEvenWhenNoExistingRoles()
    {
        var repo = Substitute.For<ICrmSettingsRepository>();
        var existingSettings = new CrmTenantSettings
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            BaseCurrencyCode = "SAR",
            DefaultDealCurrencyCode = "SAR",
            CustomFieldsConfigJson =
                "{\n  \"fields\": [],\n  \"crmRoles\": [\n    {\n      \"key\": \"vp_sales\",\n      \"label\": \"VP Sales\"\n    }\n  ]\n}",
        };
        repo.GetOrCreateTenantSettingsAsync(_tenantId, Arg.Any<CancellationToken>())
            .Returns(existingSettings);
        repo.GetOrCreateUserPreferencesAsync(_tenantId, _callerUserId, Arg.Any<CancellationToken>())
            .Returns(
                new CrmUserPreferenceSettings
                {
                    Id = Guid.NewGuid(),
                    TenantId = _tenantId,
                    UserId = _callerUserId,
                }
            );

        var settingsAdmin = BuildUser(
            _tenantId,
            _callerUserId,
            isSystemProtectedAdmin: false,
            claimTenantId: _tenantId,
            roles: null,
            "crm.overview.read",
            "crm.settings.manage"
        );
        var handler = new UpdateCrmTenantSettingsCommandHandler(repo, settingsAdmin);

        var omittedRolesUpdate = await handler.Handle(
            new UpdateCrmTenantSettingsCommand(
                BaseCurrencyCode: "SAR",
                DefaultDealCurrencyCode: "SAR",
                AutoConvertAmountsToBase: false,
                ShowDualCurrencyBadges: false,
                StageGateStrictness: "strict",
                RequireVerifiedPartyOnProposal: true,
                RequireCloseNotesOnWin: true,
                DefaultLeadSource: "Direct",
                SlaLeadResponseHours: 8,
                StalledDealThresholdDays: 14,
                CustomFieldsConfigJson: """{"fields":[{"key":"tier"}]}"""
            ),
            CancellationToken.None
        );
        omittedRolesUpdate.IsSuccess.Should().BeTrue();
        using (var doc = JsonDocument.Parse(existingSettings.CustomFieldsConfigJson!))
        {
            doc.RootElement.TryGetProperty("crmRoles", out var roles).Should().BeTrue();
            roles.GetArrayLength().Should().Be(1);
            roles[0].GetProperty("key").GetString().Should().Be("vp_sales");
        }

        // Semantically equivalent crmRoles with reordered object properties must not trigger false 403
        var reformattedRolesUpdate = await handler.Handle(
            new UpdateCrmTenantSettingsCommand(
                BaseCurrencyCode: "SAR",
                DefaultDealCurrencyCode: "SAR",
                AutoConvertAmountsToBase: false,
                ShowDualCurrencyBadges: false,
                StageGateStrictness: "strict",
                RequireVerifiedPartyOnProposal: true,
                RequireCloseNotesOnWin: true,
                DefaultLeadSource: "Direct",
                SlaLeadResponseHours: 8,
                StalledDealThresholdDays: 14,
                CustomFieldsConfigJson: """{"fields":[{"key":"tier"}],"crmRoles":[{"label":"VP Sales","key":"vp_sales"}]}"""
            ),
            CancellationToken.None
        );
        reformattedRolesUpdate.IsSuccess.Should().BeTrue();

        // When currentJson has no crmRoles, invalid JSON and non-object JSON must still fail validation
        existingSettings.CustomFieldsConfigJson = null;

        var invalidJsonResult = await handler.Handle(
            new UpdateCrmTenantSettingsCommand(
                BaseCurrencyCode: "SAR",
                DefaultDealCurrencyCode: "SAR",
                AutoConvertAmountsToBase: false,
                ShowDualCurrencyBadges: false,
                StageGateStrictness: "strict",
                RequireVerifiedPartyOnProposal: true,
                RequireCloseNotesOnWin: true,
                DefaultLeadSource: "Direct",
                SlaLeadResponseHours: 8,
                StalledDealThresholdDays: 14,
                CustomFieldsConfigJson: "{not-valid-json"
            ),
            CancellationToken.None
        );
        invalidJsonResult.IsFailure.Should().BeTrue();
        invalidJsonResult.Error.Code.Should().Be("CRM_VALIDATION_FAILED");

        var nonObjectJsonResult = await handler.Handle(
            new UpdateCrmTenantSettingsCommand(
                BaseCurrencyCode: "SAR",
                DefaultDealCurrencyCode: "SAR",
                AutoConvertAmountsToBase: false,
                ShowDualCurrencyBadges: false,
                StageGateStrictness: "strict",
                RequireVerifiedPartyOnProposal: true,
                RequireCloseNotesOnWin: true,
                DefaultLeadSource: "Direct",
                SlaLeadResponseHours: 8,
                StalledDealThresholdDays: 14,
                CustomFieldsConfigJson: """["not-an-object"]"""
            ),
            CancellationToken.None
        );
        nonObjectJsonResult.IsFailure.Should().BeTrue();
        nonObjectJsonResult.Error.Code.Should().Be("CRM_VALIDATION_FAILED");
    }
}
