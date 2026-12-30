using System.Linq.Expressions;
using System.Text.Json;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using Core.Application.Common;
using CRM.Application.Abstractions;
using CRM.Application.Authorization;
using CRM.Application.Commands.Leads;
using CRM.Application.Commands.Opportunities;
using CRM.Application.Queries.Accounts;
using CRM.Application.Queries.Contacts;
using CRM.Application.Services;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;
using NSubstitute;
using Xunit;

namespace CRM.Application.Tests;

public sealed class CrmLinkSearchAndWorkflowParityTests
{
    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _userId = Guid.NewGuid();
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver;
    private readonly ICrmRecordVisibilityPolicy _visibilityPolicy;

    public CrmLinkSearchAndWorkflowParityTests()
    {
        _currentUser = Substitute.For<ICurrentUser>();
        _currentUser.Id.Returns(_userId);
        _currentUser.EffectiveTenantId.Returns(_tenantId);
        _currentUser.TenantId.Returns(_tenantId);
        _currentUser.IsAuthenticated.Returns(true);
        _currentUser.IsSystemProtectedUser.Returns(true);
        _currentUser.HasPermission(Arg.Any<string>()).Returns(true);

        _idEncryption = Substitute.For<IIdEncryptionService>();
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns(call => $"enc_{call.Arg<Guid>():N}");
        _idEncryption
            .TryDecrypt(Arg.Any<string>())
            .Returns(call =>
            {
                var raw = call.Arg<string>();
                if (
                    string.IsNullOrWhiteSpace(raw)
                    || !raw.StartsWith("enc_", StringComparison.Ordinal)
                )
                    return (Guid?)null;
                return Guid.TryParseExact(raw[4..], "N", out var g) ? g : null;
            });

        _restrictedFieldsResolver = Substitute.For<IRestrictedFieldsResolver>();
        _restrictedFieldsResolver
            .GetRestrictedFieldsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>());

        _visibilityPolicy = Substitute.For<ICrmRecordVisibilityPolicy>();
        _visibilityPolicy
            .ResolveActiveGrantsAsync(
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<DateTime>(),
                Arg.Any<CrmGrantEntityType?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(CrmActiveGrants.Empty);
        _visibilityPolicy
            .CanViewRecordAsync(
                Arg.Any<CrmLead>(),
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<DateTime>(),
                Arg.Any<CrmGrantEntityType?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        _visibilityPolicy
            .CanViewRecordAsync(
                Arg.Any<CrmOpportunity>(),
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<DateTime>(),
                Arg.Any<CrmGrantEntityType?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
    }

    [Fact]
    public async Task LinkContactToLead_WhenAutoCreatingOrgAndPerson_AttachesEmailAndPhoneToPersonContactFirst()
    {
        var leadId = Guid.NewGuid();
        var orgContactId = Guid.NewGuid();
        var personContactId = Guid.NewGuid();

        var lead = new CrmLead
        {
            Id = leadId,
            TenantId = _tenantId,
            Title = "Al-Nassr Deal Lead",
            CompanyName = "Al-Nassr Commercial",
            FirstName = "Sami",
            LastName = "Al-Jaber",
            Email = "sami@alnassr.example",
            Phone = "+966500000001",
            Status = LeadStatus.New,
            RowVersion = new byte[] { 1, 2, 3 },
        };

        var leadRepo = Substitute.For<ICrmLeadRepository>();
        leadRepo.GetByIdWithTrackingAsync(leadId, Arg.Any<CancellationToken>()).Returns(lead);

        var accRepo = Substitute.For<ICrmAccountContactRefRepository>();
        var contactRepo = Substitute.For<ICrmPersonContactRefRepository>();
        var corrRepo = Substitute.For<ICrmContactOperationCorrelationRepository>();
        var uow = Substitute.For<ICRMUnitOfWork>();
        var idem = Substitute.For<ICrmIdempotencyStore>();
        var contactRead = Substitute.For<ICrmContactDirectoryReadService>();
        var contactWrite = Substitute.For<ICrmContactDirectoryWriteFacade>();

        contactWrite
            .EnsureOrganizationContactAsync(
                Arg.Any<string>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(orgContactId);
        contactWrite
            .EnsurePersonContactAsync(
                Arg.Any<string>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(personContactId);

        var handler = new LinkContactToLeadCommandHandler(
            leadRepo,
            accRepo,
            contactRepo,
            corrRepo,
            uow,
            idem,
            _currentUser,
            _visibilityPolicy,
            _idEncryption,
            _restrictedFieldsResolver,
            contactRead,
            contactWrite
        );

        var cmd = new LinkContactToLeadCommand(
            LeadId: $"enc_{leadId:N}",
            OrganizationContactId: null,
            PersonContactId: null,
            AccountId: null,
            CreateMissingContacts: true,
            ExpectedRowVersion: "",
            IdempotencyKey: Guid.NewGuid().ToString()
        );

        var result = await handler.Handle(cmd, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        await contactWrite
            .Received(1)
            .EnsureContactPointAsync(
                personContactId,
                "Email",
                "sami@alnassr.example",
                true,
                Arg.Any<CancellationToken>()
            );
        await contactWrite
            .Received(1)
            .EnsureContactPointAsync(
                personContactId,
                "Phone",
                "+966500000001",
                false,
                Arg.Any<CancellationToken>()
            );
        await contactWrite
            .DidNotReceive()
            .EnsureContactPointAsync(
                orgContactId,
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<bool>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task LinkContactToLead_WhenRelinkingAlreadyLinkedLead_UpdatesAccountIdAndConvertedContactId()
    {
        var leadId = Guid.NewGuid();
        var oldAccountId = Guid.NewGuid();
        var oldContactId = Guid.NewGuid();
        var newOrgContactId = Guid.NewGuid();
        var newPersonContactId = Guid.NewGuid();
        var newAccountRefId = Guid.NewGuid();
        var newContactRefId = Guid.NewGuid();

        var lead = new CrmLead
        {
            Id = leadId,
            TenantId = _tenantId,
            Title = "Relink Lead",
            AccountId = oldAccountId,
            ConvertedContactId = oldContactId,
            OrganizationContactId = Guid.NewGuid(),
            PersonContactId = Guid.NewGuid(),
            Status = LeadStatus.Working,
            RowVersion = new byte[] { 1, 2, 3 },
        };

        var leadRepo = Substitute.For<ICrmLeadRepository>();
        leadRepo.GetByIdWithTrackingAsync(leadId, Arg.Any<CancellationToken>()).Returns(lead);

        var accRepo = Substitute.For<ICrmAccountContactRefRepository>();
        accRepo
            .GetByContactIdAsync(newOrgContactId, Arg.Any<CancellationToken>())
            .Returns(
                new CrmAccountContactRef
                {
                    Id = newAccountRefId,
                    TenantId = _tenantId,
                    CanonicalContactId = newOrgContactId,
                }
            );

        var contactRepo = Substitute.For<ICrmPersonContactRefRepository>();
        contactRepo
            .GetByPersonContactIdAsync(newPersonContactId, Arg.Any<CancellationToken>())
            .Returns(
                new CrmPersonContactRef
                {
                    Id = newContactRefId,
                    TenantId = _tenantId,
                    PersonContactId = newPersonContactId,
                }
            );

        var contactRead = Substitute.For<ICrmContactDirectoryReadService>();
        contactRead
            .GetContactSummaryAsync(newOrgContactId, Arg.Any<CancellationToken>())
            .Returns(
                new CrmContactMaskedSummaryDto(newOrgContactId, "New Org", null, "Organization", true)
            );
        contactRead
            .GetContactSummaryAsync(newPersonContactId, Arg.Any<CancellationToken>())
            .Returns(
                new CrmContactMaskedSummaryDto(newPersonContactId, "New Person", null, "Person", true)
            );

        var handler = new LinkContactToLeadCommandHandler(
            leadRepo,
            accRepo,
            contactRepo,
            Substitute.For<ICrmContactOperationCorrelationRepository>(),
            Substitute.For<ICRMUnitOfWork>(),
            Substitute.For<ICrmIdempotencyStore>(),
            _currentUser,
            _visibilityPolicy,
            _idEncryption,
            _restrictedFieldsResolver,
            contactRead,
            Substitute.For<ICrmContactDirectoryWriteFacade>()
        );

        var cmd = new LinkContactToLeadCommand(
            LeadId: $"enc_{leadId:N}",
            OrganizationContactId: $"enc_{newOrgContactId:N}",
            PersonContactId: $"enc_{newPersonContactId:N}",
            AccountId: null,
            CreateMissingContacts: false,
            ExpectedRowVersion: "",
            IdempotencyKey: Guid.NewGuid().ToString()
        );

        var result = await handler.Handle(cmd, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        lead.AccountId.Should().Be(newAccountRefId);
        lead.ConvertedContactId.Should().Be(newContactRefId);
        lead.OrganizationContactId.Should().Be(newOrgContactId);
        lead.PersonContactId.Should().Be(newPersonContactId);
    }

    [Fact]
    public async Task GetContactsAndGetAccounts_WhenSearchProvided_QueriesContactReadServiceAndUsesMatchedIds()
    {
        var personContactId = Guid.NewGuid();
        var orgContactId = Guid.NewGuid();
        var contactId = Guid.NewGuid();
        var accountId = Guid.NewGuid();

        _visibilityPolicy
            .BuildVisibilityPredicate<CrmPersonContactRef>(
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CrmActiveGrants>()
            )
            .Returns(_ => true);
        _visibilityPolicy
            .BuildVisibilityPredicate<CrmAccountContactRef>(
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CrmActiveGrants>()
            )
            .Returns(_ => true);
        _visibilityPolicy
            .BuildVisibilityPredicate<CrmOpportunity>(
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CrmActiveGrants>()
            )
            .Returns(_ => true);

        var contactRead = Substitute.For<ICrmContactDirectoryReadService>();
        contactRead
            .SearchContactIdsAsync(
                "Sami",
                "Person",
                true,
                true,
                true,
                500,
                Arg.Any<CancellationToken>()
            )
            .Returns(new[] { personContactId });
        contactRead
            .SearchContactIdsAsync(
                "Nassr",
                "Organization",
                true,
                true,
                true,
                500,
                Arg.Any<CancellationToken>()
            )
            .Returns(new[] { orgContactId });
        contactRead
            .GetContactSummariesAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new Dictionary<Guid, CrmContactMaskedSummaryDto>
                {
                    [personContactId] = new(personContactId, "Sami Al-Jaber", null, "Person", true),
                    [orgContactId] = new(
                        orgContactId,
                        "Al-Nassr Commercial",
                        null,
                        "Organization",
                        true
                    ),
                }
            );

        var contactRepo = Substitute.For<ICrmPersonContactRefRepository>();
        var contactItem = new CrmPersonContactRef
        {
            Id = contactId,
            TenantId = _tenantId,
            PersonContactId = personContactId,
            JobTitleSnapshot = "CEO",
        };
        contactRepo
            .GetPagedMatchingContactIdsAsync(
                1,
                20,
                Arg.Any<Expression<Func<CrmPersonContactRef, bool>>?>(),
                "Sami",
                null,
                Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Contains(personContactId)),
                Arg.Any<CancellationToken>()
            )
            .Returns((new[] { contactItem }, 1));

        var accRepo = Substitute.For<ICrmAccountContactRefRepository>();
        var accItem = new CrmAccountContactRef
        {
            Id = accountId,
            TenantId = _tenantId,
            CanonicalContactId = orgContactId,
            CommercialTierCode = "VIP",
        };
        accRepo
            .GetPagedMatchingContactIdsAsync(
                1,
                20,
                Arg.Any<Expression<Func<CrmAccountContactRef, bool>>?>(),
                "Nassr",
                null,
                Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Contains(orgContactId)),
                Arg.Any<CancellationToken>()
            )
            .Returns((new[] { accItem }, 1));

        var oppRepo = Substitute.For<ICrmOpportunityRepository>();
        contactRepo
            .CountByAccountIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<Expression<Func<CrmPersonContactRef, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new Dictionary<Guid, int>());
        oppRepo
            .CountByAccountIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<Expression<Func<CrmOpportunity, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new Dictionary<Guid, int>());

        var contactsHandler = new GetContactsQueryHandler(
            contactRepo,
            accRepo,
            _visibilityPolicy,
            _currentUser,
            _idEncryption,
            contactRead,
            _restrictedFieldsResolver
        );
        var contactsRes = await contactsHandler.Handle(
            new GetContactsQuery(Search: "Sami"),
            CancellationToken.None
        );

        contactsRes.IsSuccess.Should().BeTrue();
        contactsRes.Value.Items.Should().ContainSingle(c => c.PersonLegalNameEn == "Sami Al-Jaber");

        var accountsHandler = new GetAccountsQueryHandler(
            accRepo,
            contactRepo,
            oppRepo,
            _visibilityPolicy,
            _currentUser,
            _idEncryption,
            contactRead
        );
        var accountsRes = await accountsHandler.Handle(
            new GetAccountsQuery(Search: "Nassr"),
            CancellationToken.None
        );

        accountsRes.IsSuccess.Should().BeTrue();
        accountsRes
            .Value.Items.Should()
            .ContainSingle(a => a.ContactLegalNameEn == "Al-Nassr Commercial");
    }

    [Fact]
    public async Task MoveLeadStage_WithPostActionsAndRequiredReason_EnforcesReasonAndExecutesLeadActions()
    {
        var pipelineId = Guid.NewGuid();
        var leadId = Guid.NewGuid();
        var stageNewId = Guid.NewGuid();
        var stageWorkId = Guid.NewGuid();

        var pipeline = new CrmPipeline
        {
            Id = pipelineId,
            TenantId = _tenantId,
            Key = "lead.custom",
            EntityType = "lead",
            NameEn = "Lead Workflow",
            Stages = new List<CrmPipelineStage>
            {
                new()
                {
                    Id = stageNewId,
                    TenantId = _tenantId,
                    PipelineId = pipelineId,
                    StageKey = "lead.new",
                    SortOrder = 1,
                    LabelEn = "New",
                    StatusCategory = "todo",
                },
                new()
                {
                    Id = stageWorkId,
                    TenantId = _tenantId,
                    PipelineId = pipelineId,
                    StageKey = "lead.working",
                    SortOrder = 2,
                    LabelEn = "Working",
                    StatusCategory = "in_progress",
                },
            },
            TransitionsJson = JsonSerializer.Serialize(
                new[]
                {
                    new
                    {
                        id = "tr-lead-work",
                        nameEn = "Start Working",
                        fromStageKeys = new[] { "lead.new" },
                        toStageKey = "lead.working",
                        catalogRules = new object[]
                        {
                            new
                            {
                                ruleTypeKey = "input.require_reason_and_note",
                                category = "input",
                            },
                            new
                            {
                                ruleTypeKey = "action.create_followup_task",
                                category = "actions",
                                config = new Dictionary<string, string>
                                {
                                    ["taskSubject"] = "Call Lead SLA",
                                    ["dueInDays"] = "1",
                                },
                            },
                            new
                            {
                                ruleTypeKey = "action.update_field",
                                category = "actions",
                                config = new Dictionary<string, string>
                                {
                                    ["fieldKey"] = "estimatedValue",
                                    ["value"] = "75000",
                                },
                            },
                        },
                        rules = new { allowRollback = true, promptForComment = true },
                    },
                }
            ),
        };

        var lead = new CrmLead
        {
            Id = leadId,
            TenantId = _tenantId,
            PipelineId = pipelineId,
            StageKey = "lead.new",
            Status = LeadStatus.New,
            Title = "VIP Inbound Lead",
            RowVersion = new byte[] { 1, 2, 3 },
        };

        var leadRepo = Substitute.For<ICrmLeadRepository>();
        leadRepo.GetByIdAsync(leadId, Arg.Any<CancellationToken>()).Returns(lead);
        var pipelineRepo = Substitute.For<ICrmPipelineRepository>();
        pipelineRepo
            .GetByIdWithStagesAsync(pipelineId, Arg.Any<CancellationToken>())
            .Returns(pipeline);
        var activityRepo = Substitute.For<ICrmSalesActivityRepository>();
        activityRepo
            .GetActivitiesByParentAsync(leadId, null, null, Arg.Any<CancellationToken>())
            .Returns(Array.Empty<CrmSalesActivity>());

        var handler = new MoveLeadStageCommandHandler(
            leadRepo,
            pipelineRepo,
            Substitute.For<ICRMUnitOfWork>(),
            _currentUser,
            _idEncryption,
            _restrictedFieldsResolver,
            activityRepository: activityRepo
        );

        // Omitting reason should fail even though API request had no reason (no Kanban fallback bypass!)
        var missingReasonRes = await handler.Handle(
            new MoveLeadStageCommand($"enc_{leadId:N}", "lead.working"),
            CancellationToken.None
        );
        missingReasonRes.IsSuccess.Should().BeFalse();
        missingReasonRes.Error.Code.Should().Be("CRM_OVERRIDE_REASON_REQUIRED");

        // Providing valid reason executes follow-up task and updates field on Lead
        var validRes = await handler.Handle(
            new MoveLeadStageCommand(
                $"enc_{leadId:N}",
                "lead.working",
                Reason: "Qualified initial outreach call"
            ),
            CancellationToken.None
        );
        validRes.IsSuccess.Should().BeTrue();
        lead.EstimatedValue.Should().Be(75000m);
        await activityRepo
            .Received(1)
            .AddAsync(
                Arg.Is<CrmSalesActivity>(a =>
                    a.LeadId == leadId
                    && a.Summary == "Call Lead SLA"
                    && a.ActivityKind == SalesActivityKind.FollowUpLinked
                ),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task MoveOpportunityStage_ValidateActiveQuote_NotFalselySatisfiedBySolutionFitConfirmed()
    {
        var pipelineId = Guid.NewGuid();
        var oppId = Guid.NewGuid();
        var canonicalContactId = Guid.NewGuid();

        var pipeline = new CrmPipeline
        {
            Id = pipelineId,
            TenantId = _tenantId,
            Key = "deal.quote_gate",
            EntityType = "deal",
            NameEn = "Quote Gate Pipeline",
            Stages = new List<CrmPipelineStage>
            {
                new()
                {
                    Id = Guid.NewGuid(),
                    TenantId = _tenantId,
                    PipelineId = pipelineId,
                    StageKey = "default.proposal",
                    SortOrder = 4,
                    LabelEn = "Proposal",
                    StatusCategory = "in_progress",
                },
                new()
                {
                    Id = Guid.NewGuid(),
                    TenantId = _tenantId,
                    PipelineId = pipelineId,
                    StageKey = "default.negotiation",
                    SortOrder = 5,
                    LabelEn = "Negotiation",
                    StatusCategory = "in_progress",
                },
            },
            TransitionsJson = JsonSerializer.Serialize(
                new[]
                {
                    new
                    {
                        id = "tr-prop-neg",
                        nameEn = "Enter Negotiation",
                        fromStageKeys = new[] { "default.proposal" },
                        toStageKey = "default.negotiation",
                        catalogRules = new object[]
                        {
                            new { ruleTypeKey = "validate.active_quote", category = "validate" },
                        },
                        rules = new { allowRollback = true, promptForComment = false },
                    },
                }
            ),
        };

        var opp = new CrmOpportunity
        {
            Id = oppId,
            TenantId = _tenantId,
            PipelineId = pipelineId,
            StageKey = "default.proposal",
            Title = "Quote Gate Deal",
            CanonicalContactId = canonicalContactId,
            SolutionFitConfirmed = true, // Should NOT satisfy validate.active_quote!
            EstimatedAmount = 150000m,
            Status = OpportunityStatus.Open,
            RowVersion = new byte[] { 1, 2, 3 },
        };

        var oppRepo = Substitute.For<ICrmOpportunityRepository>();
        oppRepo.GetByIdWithTrackingAsync(oppId, Arg.Any<CancellationToken>()).Returns(opp);
        oppRepo
            .GetContactRolesAsync(oppId, Arg.Any<CancellationToken>())
            .Returns(Array.Empty<CrmDealContactRole>());
        oppRepo
            .GetStageHistoryAsync(oppId, Arg.Any<CancellationToken>())
            .Returns(Array.Empty<CrmOpportunityStageHistory>());

        var pipelineRepo = Substitute.For<ICrmPipelineRepository>();
        pipelineRepo
            .GetByIdWithStagesAsync(pipelineId, Arg.Any<CancellationToken>())
            .Returns(pipeline);

        var handler = new MoveOpportunityStageCommandHandler(
            oppRepo,
            pipelineRepo,
            Substitute.For<ICRMUnitOfWork>(),
            Substitute.For<ICrmIdempotencyStore>(),
            _currentUser,
            _visibilityPolicy,
            _idEncryption,
            _restrictedFieldsResolver
        );

        var res = await handler.Handle(
            new MoveOpportunityStageCommand(
                OpportunityId: $"enc_{oppId:N}",
                TargetStageKey: "default.negotiation",
                ExpectedRowVersion: Convert.ToBase64String(opp.RowVersion),
                IdempotencyKey: Guid.NewGuid().ToString()
            ),
            CancellationToken.None
        );

        res.IsSuccess.Should().BeFalse();
        res.Error.Code.Should().Be("CRM_ACTIVE_QUOTE_REQUIRED");
    }
}
