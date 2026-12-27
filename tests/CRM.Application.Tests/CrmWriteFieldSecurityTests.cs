using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.Localization;
using CRM.Application.Abstractions;
using CRM.Application.Authorization;
using CRM.Application.Commands.Accounts;
using CRM.Application.Commands.Activities;
using CRM.Application.Commands.Contacts;
using CRM.Application.Commands.Leads;
using CRM.Application.Commands.Opportunities;
using CRM.Application.DTOs.Accounts;
using CRM.Application.DTOs.Activities;
using CRM.Application.DTOs.Contacts;
using CRM.Application.DTOs.Leads;
using CRM.Application.DTOs.Opportunities;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;
using NSubstitute;
using TestCommon.Helpers;
using Xunit;

namespace CRM.Application.Tests;

/// <summary>
/// Covers write-path field-level security (FLS) across CRM commands (Accounts, Contacts,
/// Activities, Leads, Opportunities), including omitted optional defaults, field aliases,
/// custom-field dictionary keys, direct-handler enforcement, and cross-resource deal conversion.
/// </summary>
public sealed class CrmWriteFieldSecurityTests
{
    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _userId = Guid.NewGuid();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly ICRMUnitOfWork _unitOfWork = Substitute.For<ICRMUnitOfWork>();
    private readonly ICrmContactDirectoryReadService _contactReadService =
        Substitute.For<ICrmContactDirectoryReadService>();
    private readonly ICrmRecordVisibilityPolicy _visibilityPolicy =
        Substitute.For<ICrmRecordVisibilityPolicy>();
    private readonly IRestrictedFieldsResolver _restrictedFields =
        Substitute.For<IRestrictedFieldsResolver>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();

    public CrmWriteFieldSecurityTests()
    {
        _currentUser.EffectiveTenantId.Returns(_tenantId);
        _currentUser.TenantId.Returns(_tenantId);
        _currentUser.Id.Returns(_userId);
        _currentUser.IsAuthenticated.Returns(true);
        _currentUser.IsSystemProtectedUser.Returns(false);
        _currentUser.HasPermission(Arg.Any<string>()).Returns(true);

        _idEncryption
            .TryDecrypt(Arg.Any<string>())
            .Returns(ci => Guid.TryParse(ci.Arg<string>(), out var id) ? id : (Guid?)null);
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns(ci => ci.Arg<Guid>().ToString("D"));

        _restrictedFields
            .GetRestrictedFieldsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>(StringComparer.OrdinalIgnoreCase));

        _localizer[Arg.Any<string>(), Arg.Any<object>()].Returns("Field access restricted");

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
            .IsVisible(
                Arg.Any<CrmAccountContactRef>(),
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<IReadOnlyList<Guid>>(),
                Arg.Any<CrmActiveGrants>()
            )
            .Returns(true);

        _visibilityPolicy
            .IsVisible(
                Arg.Any<CrmPersonContactRef>(),
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<IReadOnlyList<Guid>>(),
                Arg.Any<CrmActiveGrants>()
            )
            .Returns(true);

        _visibilityPolicy
            .CanViewRecordAsync(
                Arg.Any<ICrmScopedRecord>(),
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<IReadOnlyList<Guid>>(),
                Arg.Any<DateTime>(),
                Arg.Any<CrmGrantEntityType>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
    }

    private void RestrictFields(string resource, params string[] fields)
    {
        _restrictedFields
            .GetRestrictedFieldsAsync(resource, Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>(fields, StringComparer.OrdinalIgnoreCase));
    }

    private FieldRestrictionEnforcementBehavior<TReq, Result<TRes>> BehaviorFor<TReq, TRes>()
        where TReq : notnull => new(_restrictedFields, _localizer);

    [Fact]
    public async Task CreateAccount_OmittingRestrictedOptionalDefaults_PassesBehaviorAndDirectHandler()
    {
        RestrictFields("crm.accounts", "commercialTierCode", "preferredCurrencyCode");

        var canonicalContactId = Guid.NewGuid();
        _contactReadService
            .GetContactSummaryAsync(canonicalContactId, Arg.Any<CancellationToken>())
            .Returns(new CrmContactMaskedSummaryDto(canonicalContactId, "Acme", "أكمي", "Organization", true));

        var command = new CreateAccountCommand(CanonicalContactId: canonicalContactId.ToString("D"));
        var nextCalled = false;
        var behaviorResult = await BehaviorFor<CreateAccountCommand, CrmAccountDto>()
            .Handle(
                command,
                () =>
                {
                    nextCalled = true;
                    return Task.FromResult(Result.Success<CrmAccountDto>(null!));
                },
                CancellationToken.None
            );

        behaviorResult.IsSuccess.Should().BeTrue();
        nextCalled.Should().BeTrue();

        var accountRepo = Substitute.For<ICrmAccountContactRefRepository>();
        var handler = new CreateAccountCommandHandler(
            accountRepo,
            _unitOfWork,
            _currentUser,
            _idEncryption,
            _contactReadService,
            restrictedFieldsResolver: _restrictedFields
        );

        var handlerResult = await handler.Handle(command, CancellationToken.None);
        handlerResult.IsSuccess.Should().BeTrue();
        await accountRepo
            .Received(1)
            .AddAsync(Arg.Any<CrmAccountContactRef>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateAccount_SupplyingRestrictedField_RefusesViaBehaviorAndDirectHandler_WithoutLeakingFieldName()
    {
        RestrictFields("crm.accounts", "commercialTierCode");

        var canonicalContactId = Guid.NewGuid();
        var command = new CreateAccountCommand(
            CanonicalContactId: canonicalContactId.ToString("D"),
            CommercialTierCode: "Enterprise"
        );

        var next = Substitute.For<RequestHandlerDelegate<Result<CrmAccountDto>>>();
        var behaviorResult = await BehaviorFor<CreateAccountCommand, CrmAccountDto>()
            .Handle(command, next, CancellationToken.None);

        behaviorResult.IsFailure.Should().BeTrue();
        behaviorResult.Error.Code.Should().Be(ErrorCodes.FieldRestricted);
        await next.DidNotReceive()();

        var accountRepo = Substitute.For<ICrmAccountContactRefRepository>();
        var handler = new CreateAccountCommandHandler(
            accountRepo,
            _unitOfWork,
            _currentUser,
            _idEncryption,
            _contactReadService,
            restrictedFieldsResolver: _restrictedFields
        );

        var handlerResult = await handler.Handle(command, CancellationToken.None);
        handlerResult.IsFailure.Should().BeTrue();
        handlerResult.Error.Code.Should().Be(ErrorCodes.FieldRestricted);
        handlerResult.Error.Message.Should().Contain("crm.accounts");
        handlerResult.Error.Message.Should().NotContain("commercialTierCode");
        await accountRepo.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
    }

    [Fact]
    public async Task UpdateAccount_SupplyingRestrictedField_RefusesViaBehaviorAndDirectHandler()
    {
        RestrictFields("crm.accounts", "commercialNotes");

        var accountId = Guid.NewGuid();
        var accountRepo = Substitute.For<ICrmAccountContactRefRepository>();
        accountRepo
            .GetByIdWithTrackingAsync(accountId, Arg.Any<CancellationToken>())
            .Returns(
                new CrmAccountContactRef
                {
                    Id = accountId,
                    TenantId = _tenantId,
                    CanonicalContactId = Guid.NewGuid(),
                }
            );

        var command = new UpdateAccountCommand(
            Id: accountId.ToString("D"),
            CommercialNotes: "Restricted private note"
        );

        var next = Substitute.For<RequestHandlerDelegate<Result<CrmAccountDto>>>();
        var behaviorResult = await BehaviorFor<UpdateAccountCommand, CrmAccountDto>()
            .Handle(command, next, CancellationToken.None);
        behaviorResult.ShouldBeFailure(ErrorCodes.FieldRestricted);
        await next.DidNotReceive()();

        var handler = new UpdateAccountCommandHandler(
            accountRepo,
            _unitOfWork,
            _visibilityPolicy,
            _currentUser,
            _idEncryption,
            _contactReadService,
            restrictedFieldsResolver: _restrictedFields
        );

        var handlerResult = await handler.Handle(command, CancellationToken.None);
        handlerResult.ShouldBeFailure(ErrorCodes.FieldRestricted);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateContact_And_UpdateContact_SupplyingRestrictedFields_RefuseDirectly()
    {
        RestrictFields("crm.contacts", "jobTitleSnapshot", "departmentName");

        var personId = Guid.NewGuid();
        var contactRepo = Substitute.For<ICrmPersonContactRefRepository>();
        var accountRepo = Substitute.For<ICrmAccountContactRefRepository>();

        var createHandler = new CreateContactCommandHandler(
            contactRepo,
            accountRepo,
            _unitOfWork,
            _currentUser,
            _idEncryption,
            _contactReadService,
            restrictedFieldsResolver: _restrictedFields
        );
        var createResult = await createHandler.Handle(
            new CreateContactCommand(
                PersonContactId: personId.ToString("D"),
                JobTitleSnapshot: "VP Engineering"
            ),
            CancellationToken.None
        );

        createResult.ShouldBeFailure(ErrorCodes.FieldRestricted);
        await contactRepo.DidNotReceiveWithAnyArgs().AddAsync(default!, default);

        var contactId = Guid.NewGuid();
        contactRepo
            .GetByIdWithTrackingAsync(contactId, Arg.Any<CancellationToken>())
            .Returns(
                new CrmPersonContactRef
                {
                    Id = contactId,
                    TenantId = _tenantId,
                    PersonContactId = personId,
                }
            );

        var updateHandler = new UpdateContactCommandHandler(
            contactRepo,
            accountRepo,
            _unitOfWork,
            _visibilityPolicy,
            _currentUser,
            _idEncryption,
            _contactReadService,
            restrictedFieldsResolver: _restrictedFields
        );
        var updateResult = await updateHandler.Handle(
            new UpdateContactCommand(Id: contactId.ToString("D"), DepartmentName: "Executive"),
            CancellationToken.None
        );

        updateResult.ShouldBeFailure(ErrorCodes.FieldRestricted);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ActivityCommands_SupplyingRestrictedFields_RefuseDirectlyAndViaBehavior()
    {
        RestrictFields("crm.activities", "bodyText", "description");

        var accountId = Guid.NewGuid();
        var accountRepo = Substitute.For<ICrmAccountContactRefRepository>();
        var account = new CrmAccountContactRef
        {
            Id = accountId,
            TenantId = _tenantId,
            CanonicalContactId = Guid.NewGuid(),
        };
        accountRepo.GetByIdAsync(accountId, Arg.Any<CancellationToken>()).Returns(account);

        var activityRepo = Substitute.For<ICrmSalesActivityRepository>();
        var leadRepo = Substitute.For<ICrmLeadRepository>();
        var oppRepo = Substitute.For<ICrmOpportunityRepository>();

        var createActivityCmd = new CreateSalesActivityCommand(
            ActivityKind: "Note",
            Summary: "Initial call",
            BodyText: "Confidential margin terms",
            AccountId: accountId.ToString("D")
        );

        var activityNext = Substitute.For<RequestHandlerDelegate<Result<SalesActivityDto>>>();
        var behaviorActivityResult = await BehaviorFor<
            CreateSalesActivityCommand,
            SalesActivityDto
        >()
            .Handle(createActivityCmd, activityNext, CancellationToken.None);
        behaviorActivityResult.ShouldBeFailure(ErrorCodes.FieldRestricted);
        await activityNext.DidNotReceive()();

        var activityHandler = new CreateSalesActivityCommandHandler(
            activityRepo,
            leadRepo,
            accountRepo,
            oppRepo,
            _visibilityPolicy,
            _unitOfWork,
            _currentUser,
            _idEncryption,
            idempotencyStore: null,
            restrictedFieldsResolver: _restrictedFields
        );
        var directActivityResult = await activityHandler.Handle(
            createActivityCmd,
            CancellationToken.None
        );
        directActivityResult.ShouldBeFailure(ErrorCodes.FieldRestricted);
        await activityRepo.DidNotReceiveWithAnyArgs().AddAsync(default!, default);

        var activityId = Guid.NewGuid();
        activityRepo
            .GetByIdAsync(activityId, Arg.Any<CancellationToken>())
            .Returns(
                new CrmSalesActivity
                {
                    Id = activityId,
                    TenantId = _tenantId,
                    AccountId = accountId,
                    ActivityKind = SalesActivityKind.Note,
                }
            );

        var followUpTaskService = Substitute.For<ICrmFollowUpTaskService>();
        var followUpCmd = new CreateActivityFollowUpCommand(
            ActivityId: activityId.ToString("D"),
            Title: "Follow up",
            Description: "Restricted internal breakdown",
            AssigneeUserId: string.Empty
        );

        var followUpHandler = new CreateActivityFollowUpCommandHandler(
            activityRepo,
            leadRepo,
            accountRepo,
            oppRepo,
            _visibilityPolicy,
            followUpTaskService,
            _unitOfWork,
            _currentUser,
            _idEncryption,
            idempotencyStore: null,
            restrictedFieldsResolver: _restrictedFields
        );
        var directFollowUpResult = await followUpHandler.Handle(
            followUpCmd,
            CancellationToken.None
        );
        directFollowUpResult.ShouldBeFailure(ErrorCodes.FieldRestricted);
        await followUpTaskService
            .DidNotReceiveWithAnyArgs()
            .CreateFollowUpWorkItemAsync(
                default!,
                default,
                default!,
                default,
                default,
                default,
                default!,
                default!,
                default
            );
    }

    [Fact]
    public async Task MoveLeadStage_And_OpportunityCommands_EnforceAliasesCustomFieldsAndDealConversionFls()
    {
        RestrictFields("crm.leads", "Notes", "QualificationNotes", "secretLeadScore");
        RestrictFields(
            "crm.opportunities",
            "ExpectedCloseDate",
            "Rationale",
            "estimatedAmount",
            "vipMargin"
        );

        var nextOpp = Substitute.For<RequestHandlerDelegate<Result<CrmOpportunityDto>>>();
        var createOppAliasResult = await BehaviorFor<CreateOpportunityCommand, CrmOpportunityDto>()
            .Handle(
                new CreateOpportunityCommand(
                    Title: "Deal",
                    EstimatedAmount: 10_000m,
                    TargetCloseDate: DateTime.UtcNow.AddDays(30)
                ),
                nextOpp,
                CancellationToken.None
            );
        createOppAliasResult.ShouldBeFailure(ErrorCodes.FieldRestricted);

        var createOppRationaleResult = await BehaviorFor<
            CreateOpportunityCommand,
            CrmOpportunityDto
        >()
            .Handle(
                new CreateOpportunityCommand(
                    Title: "Deal",
                    EstimatedAmount: 10_000m,
                    DirectCreateRationale: "Executive override"
                ),
                nextOpp,
                CancellationToken.None
            );
        createOppRationaleResult.ShouldBeFailure(ErrorCodes.FieldRestricted);
        await nextOpp.DidNotReceive()();

        var oppId = Guid.NewGuid();
        var oppRepo = Substitute.For<ICrmOpportunityRepository>();
        oppRepo
            .GetByIdWithTrackingAsync(oppId, Arg.Any<CancellationToken>())
            .Returns(
                new CrmOpportunity
                {
                    Id = oppId,
                    TenantId = _tenantId,
                    Title = "Existing",
                    StageKey = "default.discovery",
                    StageLabelEnSnapshot = "Discovery",
                }
            );

        var moveOppHandler = new MoveOpportunityStageCommandHandler(
            oppRepo,
            Substitute.For<ICrmPipelineRepository>(),
            _unitOfWork,
            Substitute.For<ICrmIdempotencyStore>(),
            _currentUser,
            _visibilityPolicy,
            _idEncryption,
            _restrictedFields
        );

        var moveOppDictResult = await moveOppHandler.Handle(
            new MoveOpportunityStageCommand(
                OpportunityId: oppId.ToString("D"),
                TargetStageKey: "default.proposal",
                IdempotencyKey: Guid.NewGuid().ToString("N"),
                CustomFields: new Dictionary<string, string> { ["vipMargin"] = "55%" }
            ),
            CancellationToken.None
        );
        moveOppDictResult.ShouldBeFailure(ErrorCodes.FieldRestricted);

        var moveOppAliasResult = await moveOppHandler.Handle(
            new MoveOpportunityStageCommand(
                OpportunityId: oppId.ToString("D"),
                TargetStageKey: "default.proposal",
                IdempotencyKey: Guid.NewGuid().ToString("N"),
                TargetCloseDate: DateTime.UtcNow.AddDays(10)
            ),
            CancellationToken.None
        );
        moveOppAliasResult.ShouldBeFailure(ErrorCodes.FieldRestricted);

        var pipelineId = Guid.NewGuid();
        var leadId = Guid.NewGuid();
        var leadRepo = Substitute.For<ICrmLeadRepository>();
        leadRepo
            .GetByIdAsync(leadId, Arg.Any<CancellationToken>())
            .Returns(
                new CrmLead
                {
                    Id = leadId,
                    TenantId = _tenantId,
                    PipelineId = pipelineId,
                    StageKey = "lead.new",
                }
            );

        var pipelineRepo = Substitute.For<ICrmPipelineRepository>();
        pipelineRepo
            .GetByIdWithStagesAsync(pipelineId, Arg.Any<CancellationToken>())
            .Returns(
                new CrmPipeline
                {
                    Id = pipelineId,
                    TenantId = _tenantId,
                    Key = "lead",
                    NameEn = "Lead Pipeline",
                    Stages =
                    [
                        new CrmPipelineStage
                        {
                            PipelineId = pipelineId,
                            StageKey = "lead.new",
                            LabelEn = "New",
                            SortOrder = 10,
                            StatusCategory = "open",
                        },
                        new CrmPipelineStage
                        {
                            PipelineId = pipelineId,
                            StageKey = "lead.converted",
                            LabelEn = "Converted",
                            SortOrder = 50,
                            StatusCategory = "done",
                            TriggerDealConversion = true,
                        },
                    ],
                }
            );

        var moveLeadHandler = new MoveLeadStageCommandHandler(
            leadRepo,
            pipelineRepo,
            _unitOfWork,
            _currentUser,
            _idEncryption,
            _restrictedFields,
            opportunityRepository: oppRepo
        );

        var moveLeadAliasResult = await moveLeadHandler.Handle(
            new MoveLeadStageCommand(
                leadId.ToString("D"),
                "lead.converted",
                Reason: "Restricted note"
            ),
            CancellationToken.None
        );
        moveLeadAliasResult.ShouldBeFailure(ErrorCodes.FieldRestricted);

        var moveLeadNextStepResult = await moveLeadHandler.Handle(
            new MoveLeadStageCommand(
                leadId.ToString("D"),
                "lead.converted",
                NextStepSummary: "Restricted qualification detail"
            ),
            CancellationToken.None
        );
        moveLeadNextStepResult.ShouldBeFailure(ErrorCodes.FieldRestricted);

        var moveLeadCustomFieldResult = await moveLeadHandler.Handle(
            new MoveLeadStageCommand(
                leadId.ToString("D"),
                "lead.converted",
                CustomFields: new Dictionary<string, string> { ["secretLeadScore"] = "99" }
            ),
            CancellationToken.None
        );
        moveLeadCustomFieldResult.ShouldBeFailure(ErrorCodes.FieldRestricted);

        // Deal-conversion cross-resource guard: crm.leads fields are clear, but supplying
        // EstimatedValue when crm.opportunities restricts estimatedAmount must fail cleanly.
        var dealConversionResult = await moveLeadHandler.Handle(
            new MoveLeadStageCommand(
                leadId.ToString("D"),
                "lead.converted",
                EstimatedValue: 75_000m
            ),
            CancellationToken.None
        );
        dealConversionResult.ShouldBeFailure(ErrorCodes.FieldRestricted);
        dealConversionResult.Error.Message.Should().Contain("crm.opportunities");
        await oppRepo.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
    }

    [Fact]
    public async Task ConvertLeadToOpportunity_WhenOpportunityFieldsRestricted_RefusesBeforeQualifyingOrPersisting()
    {
        // MR-05 scenario: caller holds lead convert + opportunity create, no restrictions on crm.leads,
        // while crm.opportunities restricts estimatedAmount, directCreateRationale, etc.
        RestrictFields(
            "crm.opportunities",
            "estimatedAmount",
            "directCreateRationale",
            "closeNotes",
            "approvalEvidenceRef"
        );

        var leadId = Guid.NewGuid();
        var pipelineId = Guid.NewGuid();
        var canonicalContactId = Guid.NewGuid();
        var lead = new CrmLead
        {
            Id = leadId,
            TenantId = _tenantId,
            Status = LeadStatus.Working,
            VerifiedContactId = canonicalContactId,
            PipelineId = pipelineId,
        };

        var leadRepo = Substitute.For<ICrmLeadRepository>();
        leadRepo.GetByIdWithTrackingAsync(leadId, Arg.Any<CancellationToken>()).Returns(lead);

        var pipelineRepo = Substitute.For<ICrmPipelineRepository>();
        pipelineRepo
            .EnsureDefaultPipelineAsync(Arg.Any<CancellationToken>())
            .Returns(
                new CrmPipeline
                {
                    Id = pipelineId,
                    TenantId = _tenantId,
                    Key = "default",
                    NameEn = "Default",
                    Stages =
                    [
                        new CrmPipelineStage
                        {
                            Id = Guid.NewGuid(),
                            PipelineId = pipelineId,
                            StageKey = "default.discovery",
                            LabelEn = "Discovery",
                            SortOrder = 10,
                            StatusCategory = "open",
                        },
                    ],
                }
            );

        var oppRepo = Substitute.For<ICrmOpportunityRepository>();
        var idempotencyStore = Substitute.For<ICrmIdempotencyStore>();
        var handler = new ConvertLeadToOpportunityCommandHandler(
            leadRepo,
            oppRepo,
            pipelineRepo,
            Substitute.For<ICrmAccountContactRefRepository>(),
            Substitute.For<ICrmPersonContactRefRepository>(),
            Substitute.For<ICrmContactOperationCorrelationRepository>(),
            _unitOfWork,
            idempotencyStore,
            _currentUser,
            _visibilityPolicy,
            _idEncryption,
            _restrictedFields
        );

        var restrictedAmountResult = await handler.Handle(
            new ConvertLeadToOpportunityCommand(
                LeadId: leadId.ToString("D"),
                OpportunityTitle: "Enterprise Pitch Licensing",
                EstimatedAmount: 50_000m,
                IdempotencyKey: Guid.NewGuid().ToString("N")
            ),
            CancellationToken.None
        );

        restrictedAmountResult.ShouldBeFailure(ErrorCodes.FieldRestricted);
        restrictedAmountResult.Error.Message.Should().Contain("crm.opportunities");
        lead.Status.Should().Be(LeadStatus.Working);
        await oppRepo.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());

        var restrictedRationaleResult = await handler.Handle(
            new ConvertLeadToOpportunityCommand(
                LeadId: leadId.ToString("D"),
                OpportunityTitle: "Enterprise Pitch Licensing",
                EstimatedAmount: 0m,
                DirectCreateRationale: "Executive override",
                IdempotencyKey: Guid.NewGuid().ToString("N")
            ),
            CancellationToken.None
        );

        restrictedRationaleResult.ShouldBeFailure(ErrorCodes.FieldRestricted);
        await oppRepo.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
    }

    [Fact]
    public async Task CreateOpportunity_And_ConvertLead_OmittedCurrencyCode_PassWhenCurrencyCodeRestricted_AndExplicitRefuses()
    {
        RestrictFields("crm.opportunities", "currencyCode");

        var createValidator = new CreateOpportunityCommandValidator();
        var convertValidator = new ConvertLeadToOpportunityCommandValidator();
        var key = Guid.NewGuid().ToString("N");

        var omittedCreateCmd = new CreateOpportunityCommand(
            Title: "Omitted Currency Deal",
            EstimatedAmount: 0m,
            CurrencyCode: null,
            DirectCreateRationale: "Validated referral from existing customer",
            IdempotencyKey: key
        );
        createValidator.Validate(omittedCreateCmd).IsValid.Should().BeTrue();
        createValidator
            .Validate(omittedCreateCmd with { CurrencyCode = "" })
            .IsValid.Should()
            .BeFalse();

        var omittedConvertCmd = new ConvertLeadToOpportunityCommand(
            LeadId: Guid.NewGuid().ToString("D"),
            OpportunityTitle: "Converted Deal",
            EstimatedAmount: 0m,
            CurrencyCode: null,
            IdempotencyKey: key
        );
        convertValidator.Validate(omittedConvertCmd).IsValid.Should().BeTrue();
        convertValidator
            .Validate(omittedConvertCmd with { CurrencyCode = "" })
            .IsValid.Should()
            .BeFalse();

        var oppRepo = Substitute.For<ICrmOpportunityRepository>();
        var pipelineId = Guid.NewGuid();
        var pipelineRepo = Substitute.For<ICrmPipelineRepository>();
        pipelineRepo
            .EnsureDefaultPipelineAsync(Arg.Any<CancellationToken>())
            .Returns(
                new CrmPipeline
                {
                    Id = pipelineId,
                    TenantId = _tenantId,
                    Key = "default",
                    NameEn = "Default",
                    Stages =
                    [
                        new CrmPipelineStage
                        {
                            Id = Guid.NewGuid(),
                            PipelineId = pipelineId,
                            StageKey = "default.discovery",
                            LabelEn = "Discovery",
                            SortOrder = 10,
                            StatusCategory = "open",
                        },
                    ],
                }
            );

        var createHandler = new CreateOpportunityCommandHandler(
            oppRepo,
            pipelineRepo,
            Substitute.For<ICrmAccountContactRefRepository>(),
            Substitute.For<ICrmContactOperationCorrelationRepository>(),
            _unitOfWork,
            Substitute.For<ICrmIdempotencyStore>(),
            _currentUser,
            _visibilityPolicy,
            _idEncryption,
            _restrictedFields
        );

        var allowedCreateResult = await createHandler.Handle(
            omittedCreateCmd,
            CancellationToken.None
        );
        allowedCreateResult.IsSuccess.Should().BeTrue();
        await oppRepo
            .Received(1)
            .AddAsync(
                Arg.Is<CrmOpportunity>(o => o.CurrencyCode == "SAR"),
                Arg.Any<CancellationToken>()
            );

        var deniedCreateResult = await createHandler.Handle(
            omittedCreateCmd with
            {
                CurrencyCode = "USD",
            },
            CancellationToken.None
        );
        deniedCreateResult.ShouldBeFailure(ErrorCodes.FieldRestricted);
        await oppRepo.Received(1).AddAsync(Arg.Any<CrmOpportunity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RemainingCrmWriteHandlers_CloseReopenCreateAndUpdateLead_EnforceDirectHandlerFls()
    {
        RestrictFields("crm.opportunities", "closeNotes", "reason");
        RestrictFields("crm.leads", "notes", "currencyCode");

        var oppId = Guid.NewGuid();
        var oppRepo = Substitute.For<ICrmOpportunityRepository>();
        oppRepo
            .GetByIdWithTrackingAsync(oppId, Arg.Any<CancellationToken>())
            .Returns(
                new CrmOpportunity
                {
                    Id = oppId,
                    TenantId = _tenantId,
                    Title = "Deal",
                    StageKey = "default.proposal",
                    StageLabelEnSnapshot = "Proposal",
                    Status = OpportunityStatus.Open,
                }
            );

        var closeHandler = new CloseOpportunityCommandHandler(
            oppRepo,
            _unitOfWork,
            Substitute.For<ICrmIdempotencyStore>(),
            _currentUser,
            _visibilityPolicy,
            _idEncryption,
            _restrictedFields
        );
        var closeResult = await closeHandler.Handle(
            new CloseOpportunityCommand(
                OpportunityId: oppId.ToString("D"),
                Outcome: OpportunityStatus.Lost,
                CloseNotes: "Restricted confidential competitor margin",
                IdempotencyKey: Guid.NewGuid().ToString("N")
            ),
            CancellationToken.None
        );
        closeResult.ShouldBeFailure(ErrorCodes.FieldRestricted);

        var reopenHandler = new ReopenOpportunityCommandHandler(
            oppRepo,
            Substitute.For<ICrmPipelineRepository>(),
            _unitOfWork,
            Substitute.For<ICrmIdempotencyStore>(),
            _currentUser,
            _visibilityPolicy,
            _idEncryption,
            _restrictedFields
        );
        var reopenResult = await reopenHandler.Handle(
            new ReopenOpportunityCommand(
                OpportunityId: oppId.ToString("D"),
                Reason: "Restricted internal reopen justification",
                IdempotencyKey: Guid.NewGuid().ToString("N")
            ),
            CancellationToken.None
        );
        reopenResult.ShouldBeFailure(ErrorCodes.FieldRestricted);

        var leadRepo = Substitute.For<ICrmLeadRepository>();
        var createLeadHandler = new CreateLeadCommandHandler(
            leadRepo,
            _unitOfWork,
            Substitute.For<ICrmIdempotencyStore>(),
            _currentUser,
            _visibilityPolicy,
            _idEncryption,
            _restrictedFields
        );
        var createLeadResult = await createLeadHandler.Handle(
            new CreateLeadCommand(
                Title: "New Lead",
                Currency: "USD",
                IdempotencyKey: Guid.NewGuid().ToString("N")
            ),
            CancellationToken.None
        );
        createLeadResult.ShouldBeFailure(ErrorCodes.FieldRestricted);
        await leadRepo.DidNotReceiveWithAnyArgs().AddAsync(default!, default);

        var leadId = Guid.NewGuid();
        leadRepo
            .GetByIdWithTrackingAsync(leadId, Arg.Any<CancellationToken>())
            .Returns(
                new CrmLead
                {
                    Id = leadId,
                    TenantId = _tenantId,
                    Status = LeadStatus.Working,
                }
            );
        var updateLeadHandler = new UpdateLeadCommandHandler(
            leadRepo,
            _unitOfWork,
            _currentUser,
            _visibilityPolicy,
            _idEncryption,
            _restrictedFields
        );
        var updateLeadResult = await updateLeadHandler.Handle(
            new UpdateLeadCommand(
                LeadId: leadId.ToString("D"),
                Notes: "Restricted private lead intelligence"
            ),
            CancellationToken.None
        );
        updateLeadResult.ShouldBeFailure(ErrorCodes.FieldRestricted);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
