using System.Linq.Expressions;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using Core.Application.Common;
using Core.Domain.Enums;
using Core.Infrastructure.Database;
using CRM.Application.Abstractions;
using CRM.Application.Authorization;
using CRM.Application.Commands.Accounts;
using CRM.Application.Commands.Activities;
using CRM.Application.Commands.Contacts;
using CRM.Application.Commands.Leads;
using CRM.Application.Commands.Opportunities;
using CRM.Application.Commands.Pipelines;
using CRM.Application.Commands.Settings;
using CRM.Application.Common;
using CRM.Application.DTOs.Accounts;
using CRM.Application.DTOs.Activities;
using CRM.Application.DTOs.Leads;
using CRM.Application.DTOs.Opportunities;
using CRM.Application.DTOs.Reports;
using CRM.Application.DTOs.Settings;
using CRM.Application.Queries.Accounts;
using CRM.Application.Queries.Activities;
using CRM.Application.Queries.Contacts;
using CRM.Application.Queries.Leads;
using CRM.Application.Queries.Opportunities;
using CRM.Application.Queries.Reports;
using CRM.Application.Queries.Settings;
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
using TestCommon.Authorization;

namespace CRM.Application.Tests;

/// <summary>
/// Comprehensive CRM security, assignee/exit-gate/display-name workflow hardening, D4 visibility, FLS, and PBAC tests.
/// </summary>
public sealed class CrmSecurityAndWorkflowHardeningTests
{
    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _otherTenantId = Guid.NewGuid();
    private readonly Guid _callerUserId = Guid.NewGuid();
    private readonly Guid _otherRepId = Guid.NewGuid();

    private static IIdEncryptionService CreateStrictEncryptor()
    {
        var enc = Substitute.For<IIdEncryptionService>();
        enc.Encrypt(Arg.Any<Guid>()).Returns(ci => "enc_" + ci.Arg<Guid>().ToString("N"));
        enc.TryDecrypt(Arg.Any<string>())
            .Returns(ci =>
            {
                var raw = ci.Arg<string>();
                if (
                    raw is not null
                    && raw.StartsWith("enc_", StringComparison.Ordinal)
                    && Guid.TryParseExact(raw.AsSpan(4), "N", out var g)
                )
                {
                    return (Guid?)g;
                }

                return null;
            });
        return enc;
    }

    private static IRestrictedFieldsResolver CreateEmptyFlsResolver()
    {
        var fls = Substitute.For<IRestrictedFieldsResolver>();
        fls.GetRestrictedFieldsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>(StringComparer.OrdinalIgnoreCase));
        return fls;
    }

    private static ICrmRecordVisibilityPolicy CreateRealVisibilityPolicy()
    {
        var real = new CrmRecordVisibilityPolicy(null!);
        var mock = Substitute.For<ICrmRecordVisibilityPolicy>();
        mock.ResolveActiveGrantsAsync(
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<DateTime>(),
                Arg.Any<CrmGrantEntityType?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(CrmActiveGrants.Empty);
        mock.BuildVisibilityPredicate<CrmOpportunity>(
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CrmActiveGrants>()
            )
            .Returns(ci =>
                real.BuildVisibilityPredicate<CrmOpportunity>(
                    ci.ArgAt<Guid>(0),
                    ci.ArgAt<Guid>(1),
                    ci.ArgAt<IReadOnlyCollection<Guid>>(2),
                    ci.ArgAt<CrmActiveGrants>(3)
                )
            );
        mock.BuildVisibilityPredicate<CrmLead>(
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CrmActiveGrants>()
            )
            .Returns(ci =>
                real.BuildVisibilityPredicate<CrmLead>(
                    ci.ArgAt<Guid>(0),
                    ci.ArgAt<Guid>(1),
                    ci.ArgAt<IReadOnlyCollection<Guid>>(2),
                    ci.ArgAt<CrmActiveGrants>(3)
                )
            );
        mock.BuildVisibilityPredicate<CrmAccountContactRef>(
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CrmActiveGrants>()
            )
            .Returns(ci =>
                real.BuildVisibilityPredicate<CrmAccountContactRef>(
                    ci.ArgAt<Guid>(0),
                    ci.ArgAt<Guid>(1),
                    ci.ArgAt<IReadOnlyCollection<Guid>>(2),
                    ci.ArgAt<CrmActiveGrants>(3)
                )
            );
        mock.BuildVisibilityPredicate<CrmPersonContactRef>(
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CrmActiveGrants>()
            )
            .Returns(ci =>
                real.BuildVisibilityPredicate<CrmPersonContactRef>(
                    ci.ArgAt<Guid>(0),
                    ci.ArgAt<Guid>(1),
                    ci.ArgAt<IReadOnlyCollection<Guid>>(2),
                    ci.ArgAt<CrmActiveGrants>(3)
                )
            );
        mock.IsVisible(
                Arg.Any<CrmAccountContactRef>(),
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CrmActiveGrants>()
            )
            .Returns(ci =>
                real.IsVisible(
                    ci.ArgAt<CrmAccountContactRef>(0),
                    ci.ArgAt<Guid>(1),
                    ci.ArgAt<Guid>(2),
                    ci.ArgAt<IReadOnlyCollection<Guid>>(3),
                    ci.ArgAt<CrmActiveGrants>(4)
                )
            );
        mock.IsVisible(
                Arg.Any<CrmPersonContactRef>(),
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CrmActiveGrants>()
            )
            .Returns(ci =>
                real.IsVisible(
                    ci.ArgAt<CrmPersonContactRef>(0),
                    ci.ArgAt<Guid>(1),
                    ci.ArgAt<Guid>(2),
                    ci.ArgAt<IReadOnlyCollection<Guid>>(3),
                    ci.ArgAt<CrmActiveGrants>(4)
                )
            );
        return mock;
    }

    private static CrmPipeline BuildDealPipeline(
        Guid tenantId,
        string? stage1ExitFieldsJson = null,
        string? stage2ExitFieldsJson = null
    )
    {
        var pipelineId = Guid.NewGuid();
        return new CrmPipeline
        {
            Id = pipelineId,
            TenantId = tenantId,
            Key = "default",
            EntityType = "deal",
            NameEn = "Default Deal Pipeline",
            NameAr = "مسار الصفقات القياسي",
            IsDefault = true,
            IsActive = true,
            Version = 1,
            Stages = new List<CrmPipelineStage>
            {
                new()
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    PipelineId = pipelineId,
                    StageKey = "default.discovery",
                    SortOrder = 1,
                    LabelEn = "Discovery",
                    LabelAr = "اكتشاف",
                    ProbabilityPercent = 20,
                    RequiredExitFieldsJson = stage1ExitFieldsJson,
                },
                new()
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    PipelineId = pipelineId,
                    StageKey = "default.qualification",
                    SortOrder = 2,
                    LabelEn = "Qualification",
                    LabelAr = "تأهيل",
                    ProbabilityPercent = 40,
                    RequiredExitFieldsJson = stage2ExitFieldsJson,
                },
                new()
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    PipelineId = pipelineId,
                    StageKey = "default.proposal",
                    SortOrder = 3,
                    LabelEn = "Proposal",
                    LabelAr = "عرض سعر",
                    ProbabilityPercent = 60,
                    RequiredExitFieldsJson = """["canonicalContactId"]""",
                },
            },
        };
    }

    private static CrmPipeline BuildLeadPipeline(Guid tenantId, string? stage1ExitFieldsJson = null)
    {
        var pipelineId = Guid.NewGuid();
        return new CrmPipeline
        {
            Id = pipelineId,
            TenantId = tenantId,
            Key = "lead.default",
            EntityType = "lead",
            NameEn = "Default Lead Pipeline",
            NameAr = "مسار العملاء",
            IsDefault = true,
            IsActive = true,
            Version = 1,
            Stages = new List<CrmPipelineStage>
            {
                new()
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    PipelineId = pipelineId,
                    StageKey = "lead.new",
                    SortOrder = 1,
                    LabelEn = "New",
                    LabelAr = "جديد",
                    RequiredExitFieldsJson = stage1ExitFieldsJson,
                },
                new()
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    PipelineId = pipelineId,
                    StageKey = "lead.qualified",
                    SortOrder = 2,
                    LabelEn = "Qualified",
                    LabelAr = "مؤهل",
                },
            },
        };
    }

    // -------------------------------------------------------------------------
    // 1. Tenant Assignee Lookup (Non-User CRM RBAC + Encrypted IDs + FLS)
    // -------------------------------------------------------------------------

    [Fact]
    public async Task LookupCrmAssignees_NonUserCrmRep_SucceedsWithEncryptedIdsAndMaskedEmails()
    {
        var customerAccountReader = Substitute.For<ICrmTenantUserLookupReader>();
        var teamReader = Substitute.For<ICrmTenantTeamLookupReader>();
        var fls = Substitute.For<IRestrictedFieldsResolver>();
        var enc = CreateStrictEncryptor();

        var userCandId = Guid.NewGuid();
        var teamCandId = Guid.NewGuid();

        customerAccountReader
            .SearchActiveUsersAsync(_tenantId, "ali", 25, false, Arg.Any<CancellationToken>())
            .Returns(
                new[]
                {
                    new CrmAssigneeCandidateDto(
                        userCandId,
                        "user",
                        "Ali Hassan",
                        "Account Executive",
                        "ali@tenant.test"
                    ),
                }
            );
        teamReader
            .SearchActiveTeamsAsync(_tenantId, "ali", Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(
                new[]
                {
                    new CrmAssigneeCandidateDto(
                        teamCandId,
                        "team",
                        "Enterprise Ali Pod",
                        "Sales Team • 4 members"
                    ),
                }
            );
        fls.GetRestrictedFieldsAsync("customer-accounts", Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "email" });

        var caller = FakeCurrentUser
            .Authenticated()
            .AsClientUser()
            .ForTenant(_tenantId)
            .WithId(_callerUserId)
            .WithPermissions("crm.leads.read");

        var handler = new LookupCrmAssigneesQueryHandler(
            customerAccountReader,
            teamReader,
            caller,
            enc,
            fls
        );

        var result = await handler.Handle(
            new LookupCrmAssigneesQuery(Search: "ali", Kind: "all"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().HaveCount(2);

        var userItem = result.Value.Single(x => x.Kind == "user");
        userItem.Id.Should().Be(enc.Encrypt(userCandId));
        userItem.Id.Should().NotBe(userCandId.ToString());
        userItem.DisplayName.Should().Be("Ali Hassan");
        userItem.Subtitle.Should().Be("Account Executive");
        userItem.Subtitle.Should().NotContain("ali@tenant.test");

        var teamItem = result.Value.Single(x => x.Kind == "team");
        teamItem.Id.Should().Be(enc.Encrypt(teamCandId));
        teamItem.DisplayName.Should().Be("Enterprise Ali Pod");
    }

    [Theory]
    [InlineData("users", false)]
    [InlineData("customer-accounts", false)]
    [InlineData("teams", true)]
    public async Task LookupCrmAssignees_EmailPolicyControlsSearchAndSubtitle(
        string resource,
        bool allowEmail
    )
    {
        var caller = FakeCurrentUser
            .Authenticated()
            .ForTenant(_tenantId)
            .WithPermissions("crm.records.assign")
            .WithRestrictedFields(resource, "EMAIL");
        var reader = Substitute.For<ICrmTenantUserLookupReader>();
        var candidate = new CrmAssigneeCandidateDto(
            Guid.NewGuid(),
            "user",
            "Ali Hassan",
            "Member",
            "ali@tenant.test"
        );
        reader
            .SearchActiveUsersAsync(
                _tenantId,
                "ali",
                50,
                Arg.Any<bool>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new[] { candidate });
        var handler = new LookupCrmAssigneesQueryHandler(
            reader,
            Substitute.For<ICrmTenantTeamLookupReader>(),
            caller,
            CreateStrictEncryptor(),
            new Core.Application.Services.RestrictedFieldsResolver(caller)
        );

        var result = await handler.Handle(
            new LookupCrmAssigneesQuery("ali", "user"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        var item = result.Value.Single();
        item.Kind.Should().Be("user");
        item.Subtitle.Should().Be(allowEmail ? "Member · ali@tenant.test" : "Member");
        await reader
            .Received(1)
            .SearchActiveUsersAsync(_tenantId, "ali", 50, allowEmail, Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("users", "FirstName")]
    [InlineData("users", "lastName")]
    [InlineData("users", "Username")]
    [InlineData("customer-accounts", "firstName")]
    [InlineData("customer-accounts", "LastName")]
    [InlineData("customer-accounts", "username")]
    public async Task LookupCrmAssignees_RestrictedNameSkipsMixedSearchAndLeavesTeamCapacity(
        string resource,
        string field
    )
    {
        var caller = FakeCurrentUser
            .Authenticated()
            .ForTenant(_tenantId)
            .WithPermissions("crm.records.assign")
            .WithRestrictedFields(resource, field);
        var reader = Substitute.For<ICrmTenantUserLookupReader>();
        var teams = Substitute.For<ICrmTenantTeamLookupReader>();
        teams
            .SearchActiveTeamsAsync(_tenantId, "ali", 50, Arg.Any<CancellationToken>())
            .Returns(
                new[] { new CrmAssigneeCandidateDto(Guid.NewGuid(), "team", "Ali Pod", null) }
            );
        var handler = new LookupCrmAssigneesQueryHandler(
            reader,
            teams,
            caller,
            CreateStrictEncryptor(),
            new Core.Application.Services.RestrictedFieldsResolver(caller)
        );

        var result = await handler.Handle(
            new LookupCrmAssigneesQuery("ali", "all"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Single().Kind.Should().Be("team");
        reader.ReceivedCalls().Should().BeEmpty();
    }

    [Theory]
    [InlineData(false, true, "all", "Unauthorized")]
    [InlineData(true, false, "all", "Unauthorized")]
    [InlineData(true, true, "customer-account", "CRM_INVALID_ASSIGNEE_KIND")]
    public async Task LookupCrmAssignees_InvalidContextOrKindStopsBeforeLookup(
        bool authenticated,
        bool hasTenant,
        string kind,
        string errorCode
    )
    {
        var caller = (authenticated ? FakeCurrentUser.Authenticated() : FakeCurrentUser.Anonymous())
            .ForTenant(hasTenant ? _tenantId : null)
            .WithPermissions("crm.records.assign");
        var reader = Substitute.For<ICrmTenantUserLookupReader>();
        var teams = Substitute.For<ICrmTenantTeamLookupReader>();
        var fields = Substitute.For<IRestrictedFieldsResolver>();
        var handler = new LookupCrmAssigneesQueryHandler(
            reader,
            teams,
            caller,
            CreateStrictEncryptor(),
            fields
        );

        var result = await handler.Handle(
            new LookupCrmAssigneesQuery(null, kind),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(errorCode);
        fields.ReceivedCalls().Should().BeEmpty();
        reader.ReceivedCalls().Should().BeEmpty();
        teams.ReceivedCalls().Should().BeEmpty();
    }

    [Fact]
    public async Task LookupCrmAssignees_WithoutCrmPermissions_ReturnsForbidden()
    {
        var customerAccountReader = Substitute.For<ICrmTenantUserLookupReader>();
        var teamReader = Substitute.For<ICrmTenantTeamLookupReader>();
        var fls = CreateEmptyFlsResolver();
        var enc = CreateStrictEncryptor();

        var caller = FakeCurrentUser
            .Authenticated()
            .AsClientUser()
            .ForTenant(_tenantId)
            .WithId(_callerUserId);

        var handler = new LookupCrmAssigneesQueryHandler(
            customerAccountReader,
            teamReader,
            caller,
            enc,
            fls
        );

        var result = await handler.Handle(new LookupCrmAssigneesQuery(), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Forbidden");
        await customerAccountReader
            .DidNotReceive()
            .SearchActiveUsersAsync(
                Arg.Any<Guid>(),
                Arg.Any<string?>(),
                Arg.Any<int>(),
                Arg.Any<bool>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task LookupCrmAssignees_KindFilter_QueriesOnlyRequestedProvider()
    {
        var customerAccountReader = Substitute.For<ICrmTenantUserLookupReader>();
        var teamReader = Substitute.For<ICrmTenantTeamLookupReader>();
        var fls = CreateEmptyFlsResolver();
        var enc = CreateStrictEncryptor();

        teamReader
            .SearchActiveTeamsAsync(_tenantId, null, 50, Arg.Any<CancellationToken>())
            .Returns(Array.Empty<CrmAssigneeCandidateDto>());

        var caller = FakeCurrentUser
            .Authenticated()
            .ForTenant(_tenantId)
            .WithId(_callerUserId)
            .WithPermissions("crm.records.assign");

        var handler = new LookupCrmAssigneesQueryHandler(
            customerAccountReader,
            teamReader,
            caller,
            enc,
            fls
        );

        var result = await handler.Handle(
            new LookupCrmAssigneesQuery(Search: null, Kind: "team"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        await customerAccountReader
            .DidNotReceive()
            .SearchActiveUsersAsync(
                Arg.Any<Guid>(),
                Arg.Any<string?>(),
                Arg.Any<int>(),
                Arg.Any<bool>(),
                Arg.Any<CancellationToken>()
            );
        await teamReader
            .Received(1)
            .SearchActiveTeamsAsync(_tenantId, null, 50, Arg.Any<CancellationToken>());
    }

    // -------------------------------------------------------------------------
    // 2. Exit Gate Allowlist & Governance Fields (Opportunity & Lead)
    // -------------------------------------------------------------------------

    [Fact]
    public void PermittedExitFieldKeys_ShouldPermitNewGovernanceFields()
    {
        PermittedExitFieldKeys.All.Should().Contain(PermittedExitFieldKeys.ContactId);
        PermittedExitFieldKeys.All.Should().Contain(PermittedExitFieldKeys.AccountId);
        PermittedExitFieldKeys.All.Should().Contain(PermittedExitFieldKeys.OwnerUserId);
        PermittedExitFieldKeys.All.Should().Contain(PermittedExitFieldKeys.DiscountPercent);
        PermittedExitFieldKeys.All.Should().Contain(PermittedExitFieldKeys.NextStepSummary);
    }

    [Fact]
    public async Task MoveOpportunityStage_OwnerUserIdGate_RejectsNullAndPersistsValidTenantOwner()
    {
        var enc = CreateStrictEncryptor();
        var oppRepo = Substitute.For<ICrmOpportunityRepository>();
        var pipelineRepo = Substitute.For<ICrmPipelineRepository>();
        var uow = Substitute.For<ICRMUnitOfWork>();
        var idemp = Substitute.For<ICrmIdempotencyStore>();
        var visibility = Substitute.For<ICrmRecordVisibilityPolicy>();
        var fls = CreateEmptyFlsResolver();
        var customerAccountReader = Substitute.For<ICrmTenantUserLookupReader>();

        var pipeline = BuildDealPipeline(_tenantId, stage1ExitFieldsJson: """["ownerUserId"]""");
        var opp = new CrmOpportunity
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            Title = "Enterprise Deal",
            PipelineId = pipeline.Id,
            StageId = pipeline.Stages.First().Id,
            StageKey = "default.discovery",
            StageLabelEnSnapshot = "Discovery",
            Status = OpportunityStatus.Open,
            EstimatedAmount = 10000m,
            CurrencyCode = "SAR",
            OwnerUserId = null,
            OwnerTeamId = Guid.NewGuid(),
        };
        var rowVersion = Convert.ToBase64String(opp.RowVersion!);

        oppRepo.GetByIdWithTrackingAsync(opp.Id, Arg.Any<CancellationToken>()).Returns(opp);
        pipelineRepo
            .GetByIdWithStagesAsync(pipeline.Id, Arg.Any<CancellationToken>())
            .Returns(pipeline);
        visibility
            .CanViewRecordAsync(
                opp,
                _tenantId,
                _callerUserId,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<DateTime>(),
                CrmGrantEntityType.Opportunity,
                Arg.Any<CancellationToken>()
            )
            .Returns(true);

        var caller = FakeCurrentUser
            .Authenticated()
            .ForTenant(_tenantId)
            .WithId(_callerUserId)
            .WithPermissions("crm.opportunities.stage");

        var handler = new MoveOpportunityStageCommandHandler(
            oppRepo,
            pipelineRepo,
            uow,
            idemp,
            caller,
            visibility,
            enc,
            fls,
            tenantUserLookupReader: customerAccountReader
        );

        // Missing OwnerUserId should fail gate
        var missingResult = await handler.Handle(
            new MoveOpportunityStageCommand(
                OpportunityId: enc.Encrypt(opp.Id),
                TargetStageKey: "default.qualification",
                ExpectedRowVersion: rowVersion,
                IdempotencyKey: "move-opp-owner-miss-01"
            ),
            CancellationToken.None
        );

        missingResult.IsFailure.Should().BeTrue();
        missingResult.Error.Code.Should().Be("CRM_STAGE_EXIT_FIELD_REQUIRED");

        // Providing valid tenant owner should pass gate and persist OwnerUserId + hydrate OwnerDisplayName
        var targetOwnerId = Guid.NewGuid();
        customerAccountReader
            .IsActiveUserInTenantAsync(_tenantId, targetOwnerId, Arg.Any<CancellationToken>())
            .Returns(true);
        customerAccountReader
            .GetUserDisplayNamesAsync(
                _tenantId,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new Dictionary<Guid, string> { [targetOwnerId] = "Tariq Mansour" });

        var okResult = await handler.Handle(
            new MoveOpportunityStageCommand(
                OpportunityId: enc.Encrypt(opp.Id),
                TargetStageKey: "default.qualification",
                ExpectedRowVersion: rowVersion,
                IdempotencyKey: "move-opp-owner-ok-01",
                OwnerUserId: enc.Encrypt(targetOwnerId)
            ),
            CancellationToken.None
        );

        okResult.IsSuccess.Should().BeTrue();
        opp.OwnerUserId.Should().Be(targetOwnerId);
        okResult.Value.OwnerDisplayName.Should().Be("Tariq Mansour");
    }

    [Fact]
    public async Task MoveOpportunityStage_ContactIdGate_LinksContactAndRejectsReservedCustomFieldsAndInvalidDiscount()
    {
        var enc = CreateStrictEncryptor();
        var oppRepo = Substitute.For<ICrmOpportunityRepository>();
        var pipelineRepo = Substitute.For<ICrmPipelineRepository>();
        var contactRepo = Substitute.For<ICrmPersonContactRefRepository>();
        var contactRead = Substitute.For<ICrmContactDirectoryReadService>();
        var uow = Substitute.For<ICRMUnitOfWork>();
        var idemp = Substitute.For<ICrmIdempotencyStore>();
        var visibility = Substitute.For<ICrmRecordVisibilityPolicy>();
        var fls = CreateEmptyFlsResolver();

        var pipeline = BuildDealPipeline(
            _tenantId,
            stage1ExitFieldsJson: """["contactId","discountPercent","nextStepSummary"]"""
        );
        var opp = new CrmOpportunity
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            Title = "Stadium Deal",
            PipelineId = pipeline.Id,
            StageId = pipeline.Stages.First().Id,
            StageKey = "default.discovery",
            StageLabelEnSnapshot = "Discovery",
            Status = OpportunityStatus.Open,
            EstimatedAmount = 25000m,
            CurrencyCode = "SAR",
            OwnerUserId = _callerUserId,
        };
        var rowVersion = Convert.ToBase64String(opp.RowVersion!);

        var contactId = Guid.NewGuid();
        var personContactId = Guid.NewGuid();
        var contact = new CrmPersonContactRef
        {
            Id = contactId,
            TenantId = _tenantId,
            PersonContactId = personContactId,
            OwnerUserId = _callerUserId,
        };

        oppRepo.GetByIdWithTrackingAsync(opp.Id, Arg.Any<CancellationToken>()).Returns(opp);
        oppRepo
            .GetContactRolesByOpportunityIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(Array.Empty<CrmDealContactRole>());
        pipelineRepo
            .GetByIdWithStagesAsync(pipeline.Id, Arg.Any<CancellationToken>())
            .Returns(pipeline);
        contactRepo.GetByIdAsync(contactId, Arg.Any<CancellationToken>()).Returns(contact);
        contactRead
            .GetContactSummaryAsync(personContactId, Arg.Any<CancellationToken>())
            .Returns(
                new CrmContactMaskedSummaryDto(personContactId, "Nadia Karim", null, "Person", true)
            );
        visibility
            .CanViewRecordAsync(
                opp,
                _tenantId,
                _callerUserId,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<DateTime>(),
                CrmGrantEntityType.Opportunity,
                Arg.Any<CancellationToken>()
            )
            .Returns(true);

        var caller = FakeCurrentUser
            .Authenticated()
            .ForTenant(_tenantId)
            .WithId(_callerUserId)
            .WithPermissions("crm.opportunities.stage");

        var handler = new MoveOpportunityStageCommandHandler(
            oppRepo,
            pipelineRepo,
            uow,
            idemp,
            caller,
            visibility,
            enc,
            fls,
            contactReadService: contactRead,
            personContactRefRepository: contactRepo
        );

        // Out-of-bounds DiscountPercent should fail
        var badDiscount = await handler.Handle(
            new MoveOpportunityStageCommand(
                OpportunityId: enc.Encrypt(opp.Id),
                TargetStageKey: "default.qualification",
                ExpectedRowVersion: rowVersion,
                IdempotencyKey: "move-opp-bad-disc-01",
                ContactId: enc.Encrypt(contactId),
                DiscountPercent: 120m,
                NextStepSummary: "Send contract"
            ),
            CancellationToken.None
        );
        badDiscount.IsFailure.Should().BeTrue();
        badDiscount.Error.Code.Should().Be("CRM_INVALID_DISCOUNT_PERCENT");

        // Spoofed system key in CustomFields by non-manager should not override authorization
        var spoofResult = await handler.Handle(
            new MoveOpportunityStageCommand(
                OpportunityId: enc.Encrypt(opp.Id),
                TargetStageKey: "default.proposal", // skips qualification
                ExpectedRowVersion: rowVersion,
                IdempotencyKey: "move-opp-spoof-01",
                ContactId: enc.Encrypt(contactId),
                DiscountPercent: 10m,
                NextStepSummary: "Prepare proposal",
                CustomFields: new Dictionary<string, string>
                {
                    ["hasManagerApproval"] = "true",
                    ["estimatedAmount"] = "999999",
                }
            ),
            CancellationToken.None
        );
        spoofResult.IsFailure.Should().BeTrue();

        // Valid adjacent move with contactId + discountPercent + nextStepSummary succeeds
        var okResult = await handler.Handle(
            new MoveOpportunityStageCommand(
                OpportunityId: enc.Encrypt(opp.Id),
                TargetStageKey: "default.qualification",
                ExpectedRowVersion: rowVersion,
                IdempotencyKey: "move-opp-contact-ok-01",
                ContactId: enc.Encrypt(contactId),
                DiscountPercent: 12.5m,
                NextStepSummary: "Schedule technical demo"
            ),
            CancellationToken.None
        );

        okResult.IsSuccess.Should().BeTrue();
        opp.CanonicalContactId.Should().Be(personContactId);
        opp.ExitChecklistJson.Should().Contain("12.5");
        opp.ExitChecklistJson.Should().Contain("Schedule technical demo");
        opp.ExitChecklistJson.Should().Contain(personContactId.ToString());
        okResult.Value.CanonicalContactDisplayName.Should().Be("Nadia Karim");
    }

    [Fact]
    public async Task MoveLeadStage_RejectsCrossTenantAccountId_AndPersistsValidContactOwnerAndNextStep()
    {
        var enc = CreateStrictEncryptor();
        var leadRepo = Substitute.For<ICrmLeadRepository>();
        var pipelineRepo = Substitute.For<ICrmPipelineRepository>();
        var accountRepo = Substitute.For<ICrmAccountContactRefRepository>();
        var contactRepo = Substitute.For<ICrmPersonContactRefRepository>();
        var customerAccountReader = Substitute.For<ICrmTenantUserLookupReader>();
        var uow = Substitute.For<ICRMUnitOfWork>();
        var fls = CreateEmptyFlsResolver();

        var pipeline = BuildLeadPipeline(
            _tenantId,
            stage1ExitFieldsJson: """["contactId","ownerUserId","nextStepSummary"]"""
        );
        var lead = new CrmLead
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            FirstName = "Omar",
            LastName = "Zayed",
            Email = "omar@club.test",
            PipelineId = pipeline.Id,
            StageKey = "lead.new",
            Status = LeadStatus.New,
            OwnerUserId = _callerUserId,
        };
        var rowVersion = Convert.ToBase64String(lead.RowVersion!);

        var foreignAccountId = Guid.NewGuid();
        accountRepo
            .GetByIdAsync(foreignAccountId, Arg.Any<CancellationToken>())
            .Returns(
                new CrmAccountContactRef
                {
                    Id = foreignAccountId,
                    TenantId = _otherTenantId,
                    CanonicalContactId = Guid.NewGuid(),
                }
            );

        leadRepo.GetByIdAsync(lead.Id, Arg.Any<CancellationToken>()).Returns(lead);
        leadRepo.GetByIdWithTrackingAsync(lead.Id, Arg.Any<CancellationToken>()).Returns(lead);
        pipelineRepo
            .GetByIdWithStagesAsync(pipeline.Id, Arg.Any<CancellationToken>())
            .Returns(pipeline);

        var caller = FakeCurrentUser
            .Authenticated()
            .ForTenant(_tenantId)
            .WithId(_callerUserId)
            .WithPermissions("crm.leads.update");

        var handler = new MoveLeadStageCommandHandler(
            leadRepo,
            pipelineRepo,
            uow,
            caller,
            enc,
            fls,
            accountContactRefRepository: accountRepo,
            personContactRefRepository: contactRepo,
            tenantUserLookupReader: customerAccountReader
        );

        // Cross-tenant AccountId on exit gate must fail
        var foreignAccResult = await handler.Handle(
            new MoveLeadStageCommand(
                LeadId: enc.Encrypt(lead.Id),
                TargetStageKey: "lead.qualified",
                ExpectedRowVersion: rowVersion,
                AccountId: enc.Encrypt(foreignAccountId)
            ),
            CancellationToken.None
        );
        foreignAccResult.IsFailure.Should().BeTrue();

        // Valid ContactId + OwnerUserId + NextStepSummary passes
        var contactId = Guid.NewGuid();
        var personContactId = Guid.NewGuid();
        var targetOwnerId = Guid.NewGuid();

        contactRepo
            .GetByIdAsync(contactId, Arg.Any<CancellationToken>())
            .Returns(
                new CrmPersonContactRef
                {
                    Id = contactId,
                    TenantId = _tenantId,
                    PersonContactId = personContactId,
                    OwnerUserId = _callerUserId,
                }
            );
        customerAccountReader
            .IsActiveUserInTenantAsync(_tenantId, targetOwnerId, Arg.Any<CancellationToken>())
            .Returns(true);

        var okResult = await handler.Handle(
            new MoveLeadStageCommand(
                LeadId: enc.Encrypt(lead.Id),
                TargetStageKey: "lead.qualified",
                ExpectedRowVersion: rowVersion,
                ContactId: enc.Encrypt(contactId),
                OwnerUserId: enc.Encrypt(targetOwnerId),
                NextStepSummary: "Book discovery call"
            ),
            CancellationToken.None
        );

        okResult.IsSuccess.Should().BeTrue();
        lead.PersonContactId.Should().Be(personContactId);
        lead.OwnerUserId.Should().Be(targetOwnerId);
    }

    // -------------------------------------------------------------------------
    // 3. BOLA, Raw-GUID Rejection, Cross-Tenant Guarding & Sentinel Dates
    // -------------------------------------------------------------------------

    [Fact]
    public async Task AssignLeadOwner_RejectsRawGuidMissingPermForeignLeadAndCrossTenantOwner_AndHydratesOwnerDisplayNameOnSuccess()
    {
        var enc = CreateStrictEncryptor();
        var leadRepo = Substitute.For<ICrmLeadRepository>();
        var uow = Substitute.For<ICRMUnitOfWork>();
        var visibility = Substitute.For<ICrmRecordVisibilityPolicy>();
        var fls = CreateEmptyFlsResolver();
        var customerAccountReader = Substitute.For<ICrmTenantUserLookupReader>();
        var teamReader = Substitute.For<ICrmTenantTeamLookupReader>();

        var unprivileged = FakeCurrentUser
            .Authenticated()
            .AsClientUser()
            .ForTenant(_tenantId)
            .WithId(_callerUserId);

        var unprivHandler = new AssignLeadOwnerCommandHandler(
            leadRepo,
            uow,
            unprivileged,
            visibility,
            enc,
            fls,
            tenantUserLookupReader: customerAccountReader,
            tenantTeamLookupReader: teamReader
        );
        var unprivRes = await unprivHandler.Handle(
            new AssignLeadOwnerCommand(
                enc.Encrypt(Guid.NewGuid()),
                enc.Encrypt(Guid.NewGuid()),
                ExpectedRowVersion: "v1"
            ),
            CancellationToken.None
        );
        unprivRes.IsFailure.Should().BeTrue();
        unprivRes.Error.Code.Should().Be("Forbidden");

        var authorized = FakeCurrentUser
            .Authenticated()
            .ForTenant(_tenantId)
            .WithId(_callerUserId)
            .WithPermissions("crm.records.assign");
        var handler = new AssignLeadOwnerCommandHandler(
            leadRepo,
            uow,
            authorized,
            visibility,
            enc,
            fls,
            tenantUserLookupReader: customerAccountReader,
            tenantTeamLookupReader: teamReader
        );

        // Raw GUID must be rejected
        var rawRes = await handler.Handle(
            new AssignLeadOwnerCommand(
                Guid.NewGuid().ToString(),
                enc.Encrypt(Guid.NewGuid()),
                ExpectedRowVersion: "v1"
            ),
            CancellationToken.None
        );
        rawRes.IsFailure.Should().BeTrue();

        // Cross-tenant Lead rejected
        var foreignLead = new CrmLead
        {
            Id = Guid.NewGuid(),
            TenantId = _otherTenantId,
            FirstName = "Cross",
            LastName = "Tenant",
        };
        leadRepo.GetByIdAsync(foreignLead.Id, Arg.Any<CancellationToken>()).Returns(foreignLead);
        leadRepo
            .GetByIdWithTrackingAsync(foreignLead.Id, Arg.Any<CancellationToken>())
            .Returns(foreignLead);
        var activeTenantAssigneeId = Guid.NewGuid();
        customerAccountReader
            .IsActiveUserInTenantAsync(
                _tenantId,
                activeTenantAssigneeId,
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        var crossLeadRes = await handler.Handle(
            new AssignLeadOwnerCommand(
                enc.Encrypt(foreignLead.Id),
                enc.Encrypt(activeTenantAssigneeId),
                ExpectedRowVersion: "v1"
            ),
            CancellationToken.None
        );
        crossLeadRes.IsFailure.Should().BeTrue();
        crossLeadRes.Error.Code.Should().Be("NotFound");

        // Cross-tenant target OwnerUserId rejected
        var ownedLead = new CrmLead
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            FirstName = "Same",
            LastName = "Tenant",
            OwnerUserId = _callerUserId,
        };
        var rv = Convert.ToBase64String(ownedLead.RowVersion!);
        leadRepo.GetByIdAsync(ownedLead.Id, Arg.Any<CancellationToken>()).Returns(ownedLead);
        leadRepo
            .GetByIdWithTrackingAsync(ownedLead.Id, Arg.Any<CancellationToken>())
            .Returns(ownedLead);
        visibility
            .CanViewRecordAsync(
                ownedLead,
                _tenantId,
                _callerUserId,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<DateTime>(),
                CrmGrantEntityType.Lead,
                Arg.Any<CancellationToken>()
            )
            .Returns(true);

        var foreignUserId = Guid.NewGuid();
        customerAccountReader
            .IsActiveUserInTenantAsync(_tenantId, foreignUserId, Arg.Any<CancellationToken>())
            .Returns(false);

        var badOwnerRes = await handler.Handle(
            new AssignLeadOwnerCommand(
                enc.Encrypt(ownedLead.Id),
                enc.Encrypt(foreignUserId),
                ExpectedRowVersion: rv
            ),
            CancellationToken.None
        );
        badOwnerRes.IsFailure.Should().BeTrue();
        badOwnerRes.Error.Code.Should().Be("CRM_INVALID_USER_ID");

        // Valid owner succeeds and hydrates OwnerDisplayName
        var validUserId = Guid.NewGuid();
        customerAccountReader
            .IsActiveUserInTenantAsync(_tenantId, validUserId, Arg.Any<CancellationToken>())
            .Returns(true);
        customerAccountReader
            .GetUserDisplayNamesAsync(
                _tenantId,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new Dictionary<Guid, string> { [validUserId] = "Layla Nassar" });

        var okRes = await handler.Handle(
            new AssignLeadOwnerCommand(
                enc.Encrypt(ownedLead.Id),
                enc.Encrypt(validUserId),
                ExpectedRowVersion: rv
            ),
            CancellationToken.None
        );
        okRes.IsSuccess.Should().BeTrue();
        okRes.Value.OwnerDisplayName.Should().Be("Layla Nassar");
    }

    [Fact]
    public async Task AssignOpportunityOwner_RejectsInvalidOrForeignTeamIdExplicitly_AndHydratesOwnerDisplayName()
    {
        var enc = CreateStrictEncryptor();
        var oppRepo = Substitute.For<ICrmOpportunityRepository>();
        var uow = Substitute.For<ICRMUnitOfWork>();
        var idemp = Substitute.For<ICrmIdempotencyStore>();
        var visibility = Substitute.For<ICrmRecordVisibilityPolicy>();
        var fls = CreateEmptyFlsResolver();
        var customerAccountReader = Substitute.For<ICrmTenantUserLookupReader>();
        var teamReader = Substitute.For<ICrmTenantTeamLookupReader>();

        var opp = new CrmOpportunity
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            Title = "Club Renewal",
            OwnerUserId = _callerUserId,
        };
        var rv = Convert.ToBase64String(opp.RowVersion!);
        oppRepo.GetByIdWithTrackingAsync(opp.Id, Arg.Any<CancellationToken>()).Returns(opp);
        visibility
            .CanViewRecordAsync(
                opp,
                _tenantId,
                _callerUserId,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<DateTime>(),
                CrmGrantEntityType.Opportunity,
                Arg.Any<CancellationToken>()
            )
            .Returns(true);

        var targetUserId = Guid.NewGuid();
        customerAccountReader
            .IsActiveUserInTenantAsync(_tenantId, targetUserId, Arg.Any<CancellationToken>())
            .Returns(true);
        customerAccountReader
            .GetUserDisplayNamesAsync(
                _tenantId,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new Dictionary<Guid, string> { [targetUserId] = "Kareem Adel" });

        var caller = FakeCurrentUser
            .Authenticated()
            .ForTenant(_tenantId)
            .WithId(_callerUserId)
            .WithPermissions("crm.records.assign");

        var handler = new AssignOpportunityOwnerCommandHandler(
            oppRepo,
            uow,
            idemp,
            caller,
            visibility,
            enc,
            fls,
            customerAccountReader,
            teamReader
        );

        // Foreign / invalid team ID must fail explicitly instead of being silently dropped
        var foreignTeamId = Guid.NewGuid();
        teamReader
            .IsActiveTeamInTenantAsync(_tenantId, foreignTeamId, Arg.Any<CancellationToken>())
            .Returns(false);

        var badTeamRes = await handler.Handle(
            new AssignOpportunityOwnerCommand(
                enc.Encrypt(opp.Id),
                enc.Encrypt(targetUserId),
                OwnerTeamId: enc.Encrypt(foreignTeamId),
                ExpectedRowVersion: rv,
                IdempotencyKey: "assign-opp-bad-team-01"
            ),
            CancellationToken.None
        );
        badTeamRes.IsFailure.Should().BeTrue();
        badTeamRes.Error.Code.Should().Be("CRM_INVALID_TEAM_ID");

        // Malformed non-empty team ID also fails explicitly
        var rawTeamRes = await handler.Handle(
            new AssignOpportunityOwnerCommand(
                enc.Encrypt(opp.Id),
                enc.Encrypt(targetUserId),
                OwnerTeamId: foreignTeamId.ToString(),
                ExpectedRowVersion: rv,
                IdempotencyKey: "assign-opp-raw-team-01"
            ),
            CancellationToken.None
        );
        rawTeamRes.IsFailure.Should().BeTrue();
        rawTeamRes.Error.Code.Should().Be("CRM_INVALID_TEAM_ID");

        // Valid assignment returns hydrated OwnerDisplayName
        var okRes = await handler.Handle(
            new AssignOpportunityOwnerCommand(
                enc.Encrypt(opp.Id),
                enc.Encrypt(targetUserId),
                ExpectedRowVersion: rv,
                IdempotencyKey: "assign-opp-ok-01"
            ),
            CancellationToken.None
        );
        okRes.IsSuccess.Should().BeTrue();
        okRes.Value.OwnerDisplayName.Should().Be("Kareem Adel");
    }

    [Fact]
    public async Task BuyingCommitteeHandlers_RejectNullRawGuidAndForeignContact()
    {
        var enc = CreateStrictEncryptor();
        var oppRepo = Substitute.For<ICrmOpportunityRepository>();
        var contactRepo = Substitute.For<ICrmPersonContactRefRepository>();
        var contactRead = Substitute.For<ICrmContactDirectoryReadService>();
        var visibility = Substitute.For<ICrmRecordVisibilityPolicy>();
        var uow = Substitute.For<ICRMUnitOfWork>();

        var opp = new CrmOpportunity
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            Title = "Committee Deal",
            OwnerUserId = _callerUserId,
        };
        oppRepo.GetByIdAsync(opp.Id, Arg.Any<CancellationToken>()).Returns(opp);
        visibility
            .IsVisible(
                opp,
                _tenantId,
                _callerUserId,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CrmActiveGrants>()
            )
            .Returns(true);

        var caller = FakeCurrentUser
            .Authenticated()
            .ForTenant(_tenantId)
            .WithId(_callerUserId)
            .WithPermissions("crm.opportunities.read", "crm.opportunities.update");

        var addHandler = new AddDealContactRoleCommandHandler(
            oppRepo,
            visibility,
            uow,
            caller,
            enc,
            contactRepo,
            contactRead
        );

        // Missing CanonicalContactId must NEVER fabricate Guid.NewGuid()
        var missingRes = await addHandler.Handle(
            new AddDealContactRoleCommand(enc.Encrypt(opp.Id), null),
            CancellationToken.None
        );
        missingRes.IsFailure.Should().BeTrue();
        await oppRepo
            .DidNotReceive()
            .AddContactRoleAsync(Arg.Any<CrmDealContactRole>(), Arg.Any<CancellationToken>());

        // Raw GUID CanonicalContactId must fail
        var rawContactRes = await addHandler.Handle(
            new AddDealContactRoleCommand(enc.Encrypt(opp.Id), Guid.NewGuid().ToString()),
            CancellationToken.None
        );
        rawContactRes.IsFailure.Should().BeTrue();

        // Raw GUID OpportunityId on Remove & GetRoles must fail
        var removeHandler = new RemoveDealContactRoleCommandHandler(
            oppRepo,
            visibility,
            uow,
            caller,
            enc
        );
        var rawRemove = await removeHandler.Handle(
            new RemoveDealContactRoleCommand(opp.Id.ToString(), enc.Encrypt(Guid.NewGuid())),
            CancellationToken.None
        );
        rawRemove.IsFailure.Should().BeTrue();

        var rolesHandler = new GetDealContactRolesQueryHandler(oppRepo, visibility, caller, enc);
        var rawGetRoles = await rolesHandler.Handle(
            new GetDealContactRolesQuery(opp.Id.ToString()),
            CancellationToken.None
        );
        rawGetRoles.IsFailure.Should().BeTrue();
    }

    [Fact]
    public async Task CreatePipeline_CrossTenantCloneFromId_IsRejected()
    {
        var enc = CreateStrictEncryptor();
        var pipelineRepo = Substitute.For<ICrmPipelineRepository>();
        var uow = Substitute.For<ICRMUnitOfWork>();

        var foreignTemplate = new CrmPipeline
        {
            Id = Guid.NewGuid(),
            TenantId = _otherTenantId,
            Key = "foreign.tpl",
            EntityType = "deal",
            NameEn = "Secret Tenant Pipeline",
        };
        pipelineRepo
            .GetByIdWithStagesAsync(foreignTemplate.Id, Arg.Any<CancellationToken>())
            .Returns(foreignTemplate);

        var caller = FakeCurrentUser
            .Authenticated()
            .ForTenant(_tenantId)
            .WithId(_callerUserId)
            .WithPermissions("crm.pipelines.manage");

        var handler = new CreatePipelineCommandHandler(pipelineRepo, uow, caller, enc);

        var result = await handler.Handle(
            new CreatePipelineCommand(
                NameEn: "Cloned",
                CloneFromIdOrCode: enc.Encrypt(foreignTemplate.Id)
            ),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("CRM_PIPELINE_NOT_FOUND");
    }

    [Fact]
    public async Task GetContacts_RejectsInvalidOrForeignAccountIdFilter()
    {
        var enc = CreateStrictEncryptor();
        var contactRepo = Substitute.For<ICrmPersonContactRefRepository>();
        var accountRepo = Substitute.For<ICrmAccountContactRefRepository>();
        var visibility = Substitute.For<ICrmRecordVisibilityPolicy>();
        var contactRead = Substitute.For<ICrmContactDirectoryReadService>();
        var fls = CreateEmptyFlsResolver();

        var foreignAccountId = Guid.NewGuid();
        accountRepo
            .GetByIdAsync(foreignAccountId, Arg.Any<CancellationToken>())
            .Returns(
                new CrmAccountContactRef
                {
                    Id = foreignAccountId,
                    TenantId = _otherTenantId,
                    CanonicalContactId = Guid.NewGuid(),
                }
            );

        var caller = FakeCurrentUser
            .Authenticated()
            .ForTenant(_tenantId)
            .WithId(_callerUserId)
            .WithPermissions("crm.contacts.read");

        var handler = new GetContactsQueryHandler(
            contactRepo,
            accountRepo,
            visibility,
            caller,
            enc,
            contactRead,
            fls
        );

        var badEnc = await handler.Handle(
            new GetContactsQuery(AccountId: foreignAccountId.ToString()),
            CancellationToken.None
        );
        badEnc.IsFailure.Should().BeTrue();
        badEnc.Error.Code.Should().Be("CRM_INVALID_ACCOUNT_ID");

        var foreignRes = await handler.Handle(
            new GetContactsQuery(AccountId: enc.Encrypt(foreignAccountId)),
            CancellationToken.None
        );
        foreignRes.IsFailure.Should().BeTrue();
        foreignRes.Error.Code.Should().Be("CRM_ACCOUNT_NOT_FOUND");
    }

    [Fact]
    public async Task CreateAndUpdateOpportunity_RejectSentinelTargetCloseDate()
    {
        var enc = CreateStrictEncryptor();
        var oppRepo = Substitute.For<ICrmOpportunityRepository>();
        var pipelineRepo = Substitute.For<ICrmPipelineRepository>();
        var accountRepo = Substitute.For<ICrmAccountContactRefRepository>();
        var corrRepo = Substitute.For<ICrmContactOperationCorrelationRepository>();
        var uow = Substitute.For<ICRMUnitOfWork>();
        var idemp = Substitute.For<ICrmIdempotencyStore>();
        var visibility = Substitute.For<ICrmRecordVisibilityPolicy>();
        var fls = CreateEmptyFlsResolver();
        var contactRead = Substitute.For<ICrmContactDirectoryReadService>();

        var caller = FakeCurrentUser
            .Authenticated()
            .ForTenant(_tenantId)
            .WithId(_callerUserId)
            .WithPermissions("crm.opportunities.create", "crm.opportunities.update");

        var createHandler = new CreateOpportunityCommandHandler(
            oppRepo,
            pipelineRepo,
            accountRepo,
            corrRepo,
            uow,
            idemp,
            caller,
            visibility,
            enc,
            fls
        );
        var createRes = await createHandler.Handle(
            new CreateOpportunityCommand(
                Title: "Sentinel Deal",
                EstimatedAmount: 5000m,
                TargetCloseDate: new DateTime(1900, 1, 1, 0, 0, 0, DateTimeKind.Utc),
                IdempotencyKey: "create-opp-sentinel-01"
            ),
            CancellationToken.None
        );
        createRes.IsFailure.Should().BeTrue();
        createRes.Error.Code.Should().Be("CRM_VALIDATION_FAILED");

        var opp = new CrmOpportunity
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            Title = "Existing Deal",
            OwnerUserId = _callerUserId,
        };
        oppRepo.GetByIdWithTrackingAsync(opp.Id, Arg.Any<CancellationToken>()).Returns(opp);
        visibility
            .CanViewRecordAsync(
                opp,
                _tenantId,
                _callerUserId,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<DateTime>(),
                CrmGrantEntityType.Opportunity,
                Arg.Any<CancellationToken>()
            )
            .Returns(true);

        var updateHandler = new UpdateOpportunityCommandHandler(
            oppRepo,
            pipelineRepo,
            accountRepo,
            corrRepo,
            uow,
            idemp,
            caller,
            visibility,
            enc,
            fls,
            contactRead
        );
        var updateRes = await updateHandler.Handle(
            new UpdateOpportunityCommand(
                OpportunityId: enc.Encrypt(opp.Id),
                Title: "Updated",
                EstimatedAmount: 6000m,
                TargetCloseDate: DateTime.MinValue,
                ExpectedRowVersion: Convert.ToBase64String(opp.RowVersion!),
                IdempotencyKey: "update-opp-sentinel-01"
            ),
            CancellationToken.None
        );
        updateRes.IsFailure.Should().BeTrue();
        updateRes.Error.Code.Should().Be("CRM_VALIDATION_FAILED");
    }

    // -------------------------------------------------------------------------
    // 4. D4 Activities Isolation, Account/Contact Child Visibility + FLS, Multi-Currency Reports & Display Names
    // -------------------------------------------------------------------------

    [Fact]
    public async Task GetSalesActivities_IncludeAllVisible_EnforcesD4ParentAndActorIsolationOnSqlRepository()
    {
        var caller = FakeCurrentUser
            .Authenticated()
            .AsClientUser()
            .ForTenant(_tenantId)
            .WithId(_callerUserId)
            .WithPermissions("crm.activities.read");

        var options = new DbContextOptionsBuilder<PostgreSqlCRMDbContext>()
            .UseInMemoryDatabase("crm-activities-d4-" + Guid.NewGuid().ToString("N"))
            .Options;

        await using var db = new PostgreSqlCRMDbContext(options, new DatabaseOptions(), caller);
        var myLead = new CrmLead
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            FirstName = "My",
            LastName = "Lead",
            OwnerUserId = _callerUserId,
        };
        var otherLead = new CrmLead
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            FirstName = "Other",
            LastName = "Lead",
            OwnerUserId = _otherRepId,
        };
        var myOpp = new CrmOpportunity
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            Title = "My Deal",
            StageKey = "default.discovery",
            StageLabelEnSnapshot = "Discovery",
            OwnerUserId = _callerUserId,
        };
        var otherOpp = new CrmOpportunity
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            Title = "Other Deal",
            StageKey = "default.discovery",
            StageLabelEnSnapshot = "Discovery",
            OwnerUserId = _otherRepId,
        };

        var myLeadAct = new CrmSalesActivity
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            LeadId = myLead.Id,
            ActivityKind = SalesActivityKind.Note,
            Summary = "My Lead Note",
            ActorUserId = _otherRepId,
            ActorDisplaySnapshot = "Colleague",
            OccurredAtUtc = DateTime.UtcNow.AddMinutes(-3),
        };
        var otherLeadAct = new CrmSalesActivity
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            LeadId = otherLead.Id,
            ActivityKind = SalesActivityKind.Note,
            Summary = "Hidden Other Lead Note",
            ActorUserId = _otherRepId,
            ActorDisplaySnapshot = "Other Rep",
            OccurredAtUtc = DateTime.UtcNow.AddMinutes(-2),
        };
        var myUnlinkedAct = new CrmSalesActivity
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            ActivityKind = SalesActivityKind.CallLog,
            Summary = "My Unlinked Call",
            ActorUserId = _callerUserId,
            ActorDisplaySnapshot = "Caller",
            OccurredAtUtc = DateTime.UtcNow.AddMinutes(-1),
        };
        var otherUnlinkedAct = new CrmSalesActivity
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            ActivityKind = SalesActivityKind.CallLog,
            Summary = "Hidden Other Unlinked Call",
            ActorUserId = _otherRepId,
            ActorDisplaySnapshot = "Other Rep",
            OccurredAtUtc = DateTime.UtcNow,
        };

        db.Leads.AddRange(myLead, otherLead);
        db.Opportunities.AddRange(myOpp, otherOpp);
        db.SalesActivities.AddRange(myLeadAct, otherLeadAct, myUnlinkedAct, otherUnlinkedAct);
        await db.SaveChangesAsync();

        var activityRepo = new CrmSalesActivityRepository(db);
        var visibilityPolicy = new CrmRecordVisibilityPolicy(db);
        var enc = CreateStrictEncryptor();
        var fls = CreateEmptyFlsResolver();
        var followUpSvc = Substitute.For<ICrmFollowUpTaskService>();

        var handler = new GetSalesActivitiesQueryHandler(
            activityRepo,
            Substitute.For<ICrmLeadRepository>(),
            Substitute.For<ICrmAccountContactRefRepository>(),
            Substitute.For<ICrmOpportunityRepository>(),
            visibilityPolicy,
            followUpSvc,
            caller,
            enc,
            fls
        );

        var result = await handler.Handle(
            new GetSalesActivitiesQuery(IncludeAllVisible: true),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.TotalCount.Should().Be(2);
        result.Value.Items.Select(x => x.Summary).Should().Contain("My Lead Note");
        result.Value.Items.Select(x => x.Summary).Should().Contain("My Unlinked Call");
        result.Value.Items.Select(x => x.Summary).Should().NotContain("Hidden Other Lead Note");
        result.Value.Items.Select(x => x.Summary).Should().NotContain("Hidden Other Unlinked Call");
    }

    [Fact]
    public async Task GetAccountAndContactById_NormalizeSentinelDates_EnforceContactsFls_AndPassD4ChildPredicates()
    {
        var enc = CreateStrictEncryptor();
        var accountRepo = Substitute.For<ICrmAccountContactRefRepository>();
        var contactRepo = Substitute.For<ICrmPersonContactRefRepository>();
        var oppRepo = Substitute.For<ICrmOpportunityRepository>();
        var contactRead = Substitute.For<ICrmContactDirectoryReadService>();
        var fls = Substitute.For<IRestrictedFieldsResolver>();
        var visibility = CreateRealVisibilityPolicy();

        var caller = FakeCurrentUser
            .Authenticated()
            .AsClientUser()
            .ForTenant(_tenantId)
            .WithId(_callerUserId)
            .WithPermissions("crm.accounts.read", "crm.contacts.read");

        fls.GetRestrictedFieldsAsync("crm.contacts", Arg.Any<CancellationToken>())
            .Returns(
                new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                {
                    "email",
                    "phone",
                    "commercialNotes",
                    "jobTitleSnapshot",
                    "departmentName",
                }
            );
        fls.GetRestrictedFieldsAsync("crm.opportunities", Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>(StringComparer.OrdinalIgnoreCase));

        var accId = Guid.NewGuid();
        var accContactId = Guid.NewGuid();
        var contactId = Guid.NewGuid();
        var personContactId = Guid.NewGuid();

        var account = new CrmAccountContactRef
        {
            Id = accId,
            TenantId = _tenantId,
            CanonicalContactId = accContactId,
            OwnerUserId = _callerUserId,
        };
        var contact = new CrmPersonContactRef
        {
            Id = contactId,
            TenantId = _tenantId,
            PrimaryAccountId = accId,
            PersonContactId = personContactId,
            OwnerUserId = _callerUserId,
            JobTitleSnapshot = "VP Sales",
            DepartmentName = "Revenue",
            CommercialNotes = "Confidential notes",
        };
        var oppWithSentinelDate = new CrmOpportunity
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            AccountId = accId,
            Title = "Sentinel Child Opp",
            OwnerUserId = _callerUserId,
            TargetCloseDate = new DateTime(1900, 1, 1, 0, 0, 0, DateTimeKind.Utc),
        };
        var otherRepOpp = new CrmOpportunity
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            AccountId = accId,
            Title = "Hidden Rep Opp",
            OwnerUserId = _otherRepId,
        };

        accountRepo.GetByIdAsync(accId, Arg.Any<CancellationToken>()).Returns(account);
        contactRepo.GetByIdAsync(contactId, Arg.Any<CancellationToken>()).Returns(contact);
        contactRead
            .GetContactSummaryAsync(accContactId, Arg.Any<CancellationToken>())
            .Returns(
                new CrmContactMaskedSummaryDto(
                    accContactId,
                    "Al-Ahly Sports",
                    null,
                    "Organization",
                    true
                )
            );
        contactRead
            .GetContactSummaryAsync(personContactId, Arg.Any<CancellationToken>())
            .Returns(
                new CrmContactMaskedSummaryDto(personContactId, "Sara Fathy", null, "Person", true)
            );
        contactRead
            .GetContactPointsAsync(personContactId, Arg.Any<CancellationToken>())
            .Returns(
                new[]
                {
                    new CrmContactPointDto(
                        Guid.NewGuid(),
                        personContactId,
                        "Email",
                        "sara@club.test",
                        true,
                        true
                    ),
                    new CrmContactPointDto(
                        Guid.NewGuid(),
                        personContactId,
                        "Phone",
                        "+20100000000",
                        true,
                        true
                    ),
                }
            );

        // Evaluate actual D4 predicate passed into repository
        contactRepo
            .GetPagedAsync(
                1,
                100,
                Arg.Any<Expression<Func<CrmPersonContactRef, bool>>?>(),
                Arg.Any<string?>(),
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci =>
            {
                var pred = ci.ArgAt<Expression<Func<CrmPersonContactRef, bool>>?>(2)!.Compile();
                var matches = new[] { contact }.Where(pred).ToList();
                return (matches, matches.Count);
            });
        oppRepo
            .GetPagedAsync(
                1,
                Arg.Any<int>(),
                Arg.Any<Expression<Func<CrmOpportunity, bool>>?>(),
                Arg.Any<string?>(),
                Arg.Any<OpportunityStatus?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci =>
            {
                var pred = ci.ArgAt<Expression<Func<CrmOpportunity, bool>>?>(2)!.Compile();
                var matches = new[] { oppWithSentinelDate, otherRepOpp }.Where(pred).ToList();
                return (matches, matches.Count);
            });

        var accHandler = new GetAccountByIdQueryHandler(
            accountRepo,
            contactRepo,
            oppRepo,
            visibility,
            caller,
            enc,
            contactRead,
            fls
        );
        var accRes = await accHandler.Handle(
            new GetAccountByIdQuery(enc.Encrypt(accId)),
            CancellationToken.None
        );

        accRes.IsSuccess.Should().BeTrue();
        accRes.Value.Opportunities.Should().HaveCount(1);
        accRes.Value.Opportunities[0].Title.Should().Be("Sentinel Child Opp");
        accRes.Value.Opportunities[0].TargetCloseDate.Should().BeNull();
        accRes.Value.Contacts.Should().HaveCount(1);
        accRes.Value.Contacts[0].Email.Should().BeNull();
        accRes.Value.Contacts[0].Phone.Should().BeNull();
        accRes.Value.Contacts[0].JobTitle.Should().BeNull();
        accRes.Value.Contacts[0].Department.Should().BeNull();

        var contactHandler = new GetContactByIdQueryHandler(
            contactRepo,
            accountRepo,
            oppRepo,
            visibility,
            caller,
            enc,
            contactRead,
            fls
        );
        var contactRes = await contactHandler.Handle(
            new GetContactByIdQuery(enc.Encrypt(contactId)),
            CancellationToken.None
        );

        contactRes.IsSuccess.Should().BeTrue();
        contactRes.Value.Email.Should().BeNull();
        contactRes.Value.Phone.Should().BeNull();
        contactRes.Value.CommercialNotes.Should().BeNull();
        contactRes.Value.JobTitleSnapshot.Should().BeNull();
        contactRes.Value.DepartmentName.Should().BeNull();
        contactRes.Value.Opportunities.Should().HaveCount(1);
        contactRes.Value.Opportunities[0].TargetCloseDate.Should().BeNull();
    }

    [Fact]
    public async Task GetPipelineReport_WithTargetCurrencyCode_ConvertsMultiCurrencyDealsViaExchangeService()
    {
        var oppRepo = Substitute.For<ICrmOpportunityRepository>();
        var leadRepo = Substitute.For<ICrmLeadRepository>();
        var pipelineRepo = Substitute.For<ICrmPipelineRepository>();
        var visibility = CreateRealVisibilityPolicy();
        var fls = CreateEmptyFlsResolver();
        var fx = Substitute.For<ICurrencyExchangeService>();

        var pipeline = BuildDealPipeline(_tenantId);
        pipelineRepo.GetDefaultPipelineAsync(Arg.Any<CancellationToken>()).Returns(pipeline);

        var sarDeal = new CrmOpportunity
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            Title = "SAR Deal",
            StageKey = "default.discovery",
            Status = OpportunityStatus.Open,
            EstimatedAmount = 375m,
            CurrencyCode = "SAR",
            OwnerUserId = _callerUserId,
        };
        var usdDeal = new CrmOpportunity
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            Title = "USD Deal",
            StageKey = "default.discovery",
            Status = OpportunityStatus.Open,
            EstimatedAmount = 200m,
            CurrencyCode = "USD",
            OwnerUserId = _callerUserId,
        };

        oppRepo
            .GetPagedAsync(
                1,
                100,
                Arg.Any<Expression<Func<CrmOpportunity, bool>>?>(),
                null,
                null,
                null,
                null,
                Arg.Any<CancellationToken>()
            )
            .Returns((new[] { sarDeal, usdDeal }, 2));
        leadRepo
            .GetPagedAsync(
                1,
                100,
                Arg.Any<Expression<Func<CrmLead, bool>>?>(),
                null,
                null,
                Arg.Any<bool>(),
                Arg.Any<bool>(),
                Arg.Any<CancellationToken>()
            )
            .Returns((Array.Empty<CrmLead>(), 0));

        fx.GetExchangeRateAsync(Currency.SAR, Currency.USD).Returns(1m / 3.75m);

        var caller = FakeCurrentUser
            .Authenticated()
            .ForTenant(_tenantId)
            .WithId(_callerUserId)
            .WithPermissions("crm.reports.read");

        var handler = new GetPipelineReportQueryHandler(
            oppRepo,
            leadRepo,
            pipelineRepo,
            visibility,
            caller,
            fls,
            currencyExchangeService: fx
        );

        var res = await handler.Handle(
            new GetPipelineReportQuery(CurrencyCode: "USD"),
            CancellationToken.None
        );

        res.IsSuccess.Should().BeTrue();
        res.Value.CurrencyBreakdowns.Should().HaveCount(1);
        res.Value.CurrencyBreakdowns[0].CurrencyCode.Should().Be("USD");
        res.Value.CurrencyBreakdowns[0].OpenDealsCount.Should().Be(2);
        res.Value.CurrencyBreakdowns[0].TotalOpenAmount.Should().Be(300m);
    }

    [Fact]
    public async Task GetLeadsAndGetOpportunities_HydrateHumanDisplayNames()
    {
        var enc = CreateStrictEncryptor();
        var leadRepo = Substitute.For<ICrmLeadRepository>();
        var oppRepo = Substitute.For<ICrmOpportunityRepository>();
        var accRepo = Substitute.For<ICrmAccountContactRefRepository>();
        var contactRead = Substitute.For<ICrmContactDirectoryReadService>();
        var customerAccountReader = Substitute.For<ICrmTenantUserLookupReader>();
        var teamReader = Substitute.For<ICrmTenantTeamLookupReader>();
        var visibility = CreateRealVisibilityPolicy();
        var fls = CreateEmptyFlsResolver();

        var accId = Guid.NewGuid();
        var orgContactId = Guid.NewGuid();
        var canonicalContactId = Guid.NewGuid();
        var acc = new CrmAccountContactRef
        {
            Id = accId,
            TenantId = _tenantId,
            CanonicalContactId = orgContactId,
            OwnerUserId = _callerUserId,
        };
        var lead = new CrmLead
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            FirstName = "Youssef",
            LastName = "Tarek",
            AccountId = accId,
            PersonContactId = canonicalContactId,
            OwnerUserId = _callerUserId,
        };
        var opp = new CrmOpportunity
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            Title = "Academy Partnership",
            AccountId = accId,
            CanonicalContactId = orgContactId,
            OwnerUserId = _callerUserId,
            TargetCloseDate = new DateTime(1900, 1, 1, 0, 0, 0, DateTimeKind.Utc),
        };

        leadRepo
            .GetPagedAsync(
                1,
                20,
                Arg.Any<Expression<Func<CrmLead, bool>>?>(),
                null,
                null,
                Arg.Any<bool>(),
                Arg.Any<bool>(),
                Arg.Any<CancellationToken>()
            )
            .Returns((new[] { lead }, 1));
        oppRepo
            .GetPagedAsync(
                1,
                20,
                Arg.Any<Expression<Func<CrmOpportunity, bool>>?>(),
                null,
                null,
                null,
                null,
                Arg.Any<CancellationToken>()
            )
            .Returns((new[] { opp }, 1));
        oppRepo
            .GetContactRolesByOpportunityIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new[]
                {
                    new CrmDealContactRole
                    {
                        Id = Guid.NewGuid(),
                        TenantId = _tenantId,
                        OpportunityId = opp.Id,
                        CanonicalContactId = canonicalContactId,
                        IsPrimary = true,
                    },
                }
            );
        accRepo
            .GetByIdsAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, CrmAccountContactRef> { [accId] = acc });
        contactRead
            .GetContactSummariesAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new Dictionary<Guid, CrmContactMaskedSummaryDto>
                {
                    [orgContactId] = new(
                        orgContactId,
                        "Zamalek Sporting Club",
                        null,
                        "Organization",
                        true
                    ),
                    [canonicalContactId] = new(
                        canonicalContactId,
                        "Hossam Eldin",
                        null,
                        "Person",
                        true
                    ),
                }
            );
        customerAccountReader
            .GetUserDisplayNamesAsync(
                _tenantId,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new Dictionary<Guid, string> { [_callerUserId] = "Rami Nabil" });

        var caller = FakeCurrentUser
            .Authenticated()
            .ForTenant(_tenantId)
            .WithId(_callerUserId)
            .WithPermissions("crm.leads.read", "crm.opportunities.read");

        var leadsHandler = new GetLeadsQueryHandler(
            leadRepo,
            visibility,
            caller,
            enc,
            fls,
            contactRead,
            accRepo,
            customerAccountReader,
            teamReader
        );
        var leadsRes = await leadsHandler.Handle(new GetLeadsQuery(), CancellationToken.None);

        leadsRes.IsSuccess.Should().BeTrue();
        var leadDto = leadsRes.Value.Items.Single();
        leadDto.AccountDisplayName.Should().Be("Zamalek Sporting Club");
        leadDto.PrimaryContactName.Should().Be("Hossam Eldin");
        leadDto.OwnerDisplayName.Should().Be("Rami Nabil");

        var oppsHandler = new GetOpportunitiesQueryHandler(
            oppRepo,
            visibility,
            caller,
            enc,
            fls,
            contactRead,
            accRepo,
            customerAccountReader,
            teamReader
        );
        var oppsRes = await oppsHandler.Handle(new GetOpportunitiesQuery(), CancellationToken.None);

        oppsRes.IsSuccess.Should().BeTrue();
        var oppDto = oppsRes.Value.Items.Single();
        oppDto.CanonicalContactDisplayName.Should().Be("Zamalek Sporting Club");
        oppDto.AccountDisplayName.Should().Be("Zamalek Sporting Club");
        oppDto.PrimaryContactName.Should().Be("Hossam Eldin");
        oppDto.OwnerDisplayName.Should().Be("Rami Nabil");
        oppDto.TargetCloseDate.Should().BeNull();
    }

    [Fact]
    public async Task CoreCrmHandlers_EnforceMissingPbacPermissions_WithForbidden()
    {
        var enc = CreateStrictEncryptor();
        var fls = CreateEmptyFlsResolver();
        var visibility = new CrmRecordVisibilityPolicy(null!);
        var uow = Substitute.For<ICRMUnitOfWork>();
        var contactRead = Substitute.For<ICrmContactDirectoryReadService>();
        var idemp = Substitute.For<ICrmIdempotencyStore>();

        var noPermUser = FakeCurrentUser
            .Authenticated()
            .AsClientUser()
            .ForTenant(_tenantId)
            .WithId(_callerUserId);

        (
            await new GetAccountsQueryHandler(
                Substitute.For<ICrmAccountContactRefRepository>(),
                Substitute.For<ICrmPersonContactRefRepository>(),
                Substitute.For<ICrmOpportunityRepository>(),
                visibility,
                noPermUser,
                enc,
                contactRead
            ).Handle(new GetAccountsQuery(), CancellationToken.None)
        )
            .Error.Code.Should()
            .Be("CRM_FORBIDDEN");

        (
            await new GetContactsQueryHandler(
                Substitute.For<ICrmPersonContactRefRepository>(),
                Substitute.For<ICrmAccountContactRefRepository>(),
                visibility,
                noPermUser,
                enc,
                contactRead,
                fls
            ).Handle(new GetContactsQuery(), CancellationToken.None)
        )
            .Error.Code.Should()
            .Be("CRM_FORBIDDEN");

        (
            await new GetSalesActivitiesQueryHandler(
                Substitute.For<ICrmSalesActivityRepository>(),
                Substitute.For<ICrmLeadRepository>(),
                Substitute.For<ICrmAccountContactRefRepository>(),
                Substitute.For<ICrmOpportunityRepository>(),
                visibility,
                Substitute.For<ICrmFollowUpTaskService>(),
                noPermUser,
                enc,
                fls
            ).Handle(new GetSalesActivitiesQuery(IncludeAllVisible: true), CancellationToken.None)
        )
            .Error.Code.Should()
            .Be("CRM_FORBIDDEN");

        (
            await new GetPipelineReportQueryHandler(
                Substitute.For<ICrmOpportunityRepository>(),
                Substitute.For<ICrmLeadRepository>(),
                Substitute.For<ICrmPipelineRepository>(),
                visibility,
                noPermUser,
                fls
            ).Handle(new GetPipelineReportQuery(), CancellationToken.None)
        )
            .Error.Code.Should()
            .Be("CRM_FORBIDDEN");

        (
            await new GetCrmGovernanceCatalogQueryHandler(noPermUser).Handle(
                new GetCrmGovernanceCatalogQuery(),
                CancellationToken.None
            )
        )
            .Error.Code.Should()
            .Be("CRM_FORBIDDEN");

        (
            await new UpdateCrmTenantSettingsCommandHandler(
                Substitute.For<ICrmSettingsRepository>(),
                noPermUser
            ).Handle(
                new UpdateCrmTenantSettingsCommand(
                    "SAR",
                    "SAR",
                    true,
                    true,
                    "strict",
                    true,
                    true,
                    "Inbound",
                    4,
                    14
                ),
                CancellationToken.None
            )
        )
            .Error.Code.Should()
            .Be("CRM_FORBIDDEN");

        (
            await new UpdateCrmUserPreferencesCommandHandler(
                Substitute.For<ICrmSettingsRepository>(),
                noPermUser
            ).Handle(new UpdateCrmUserPreferencesCommand("USD", "Kanban"), CancellationToken.None)
        )
            .Error.Code.Should()
            .Be("CRM_FORBIDDEN");
    }

    [Fact]
    public async Task RemainingCrmHandlers_EnforceMissingPbacPermissions_WithForbidden()
    {
        static void AssertForbidden<T>(Result<T> result, string expectedCode)
        {
            result.IsFailure.Should().BeTrue();
            result.Error.Code.Should().Be(expectedCode);
        }

        var enc = CreateStrictEncryptor();
        var fls = CreateEmptyFlsResolver();
        var visibility = Substitute.For<ICrmRecordVisibilityPolicy>();
        var unitOfWork = Substitute.For<ICRMUnitOfWork>();
        var contactRead = Substitute.For<ICrmContactDirectoryReadService>();
        var idempotency = Substitute.For<ICrmIdempotencyStore>();
        var noPermissionUser = FakeCurrentUser
            .Authenticated()
            .AsClientUser()
            .ForTenant(_tenantId)
            .WithId(_callerUserId);

        AssertForbidden(
            await new CreateAccountCommandHandler(
                Substitute.For<ICrmAccountContactRefRepository>(),
                unitOfWork,
                noPermissionUser,
                enc,
                contactRead
            ).Handle(new CreateAccountCommand(null), CancellationToken.None),
            "CRM_FORBIDDEN"
        );

        AssertForbidden(
            await new UpdateAccountCommandHandler(
                Substitute.For<ICrmAccountContactRefRepository>(),
                unitOfWork,
                visibility,
                noPermissionUser,
                enc,
                contactRead
            ).Handle(new UpdateAccountCommand(enc.Encrypt(Guid.NewGuid())), CancellationToken.None),
            "CRM_FORBIDDEN"
        );

        AssertForbidden(
            await new CreateActivityFollowUpCommandHandler(
                Substitute.For<ICrmSalesActivityRepository>(),
                Substitute.For<ICrmLeadRepository>(),
                Substitute.For<ICrmAccountContactRefRepository>(),
                Substitute.For<ICrmOpportunityRepository>(),
                visibility,
                Substitute.For<ICrmFollowUpTaskService>(),
                unitOfWork,
                noPermissionUser,
                enc,
                idempotency
            ).Handle(
                new CreateActivityFollowUpCommand(
                    enc.Encrypt(Guid.NewGuid()),
                    "Follow up",
                    null,
                    enc.Encrypt(Guid.NewGuid())
                ),
                CancellationToken.None
            ),
            "CRM_FORBIDDEN"
        );

        AssertForbidden(
            await new CreateSalesActivityCommandHandler(
                Substitute.For<ICrmSalesActivityRepository>(),
                Substitute.For<ICrmLeadRepository>(),
                Substitute.For<ICrmAccountContactRefRepository>(),
                Substitute.For<ICrmOpportunityRepository>(),
                visibility,
                unitOfWork,
                noPermissionUser,
                enc,
                idempotency
            ).Handle(
                new CreateSalesActivityCommand("Note", "Authorization coverage"),
                CancellationToken.None
            ),
            "CRM_FORBIDDEN"
        );

        AssertForbidden(
            await new CreateContactCommandHandler(
                Substitute.For<ICrmPersonContactRefRepository>(),
                Substitute.For<ICrmAccountContactRefRepository>(),
                unitOfWork,
                noPermissionUser,
                enc,
                contactRead
            ).Handle(new CreateContactCommand(null), CancellationToken.None),
            "CRM_FORBIDDEN"
        );

        AssertForbidden(
            await new UpdateContactCommandHandler(
                Substitute.For<ICrmPersonContactRefRepository>(),
                Substitute.For<ICrmAccountContactRefRepository>(),
                unitOfWork,
                visibility,
                noPermissionUser,
                enc,
                contactRead
            ).Handle(new UpdateContactCommand(enc.Encrypt(Guid.NewGuid())), CancellationToken.None),
            "CRM_FORBIDDEN"
        );

        AssertForbidden(
            await new CreateLeadCommandHandler(
                Substitute.For<ICrmLeadRepository>(),
                unitOfWork,
                idempotency,
                noPermissionUser,
                visibility,
                enc,
                fls
            ).Handle(
                new CreateLeadCommand(
                    CompanyName: "Authorization coverage",
                    IdempotencyKey: Guid.NewGuid().ToString("N")
                ),
                CancellationToken.None
            ),
            "CRM_FORBIDDEN"
        );

        AssertForbidden(
            await new LinkContactToLeadCommandHandler(
                Substitute.For<ICrmLeadRepository>(),
                Substitute.For<ICrmAccountContactRefRepository>(),
                Substitute.For<ICrmPersonContactRefRepository>(),
                Substitute.For<ICrmContactOperationCorrelationRepository>(),
                unitOfWork,
                idempotency,
                noPermissionUser,
                visibility,
                enc,
                fls,
                contactRead,
                Substitute.For<ICrmContactDirectoryWriteFacade>()
            ).Handle(
                new LinkContactToLeadCommand(
                    enc.Encrypt(Guid.NewGuid()),
                    ExpectedRowVersion: "v1",
                    IdempotencyKey: "authorization-coverage"
                ),
                CancellationToken.None
            ),
            "CRM_FORBIDDEN"
        );

        AssertForbidden(
            await new QualifyLeadCommandHandler(
                Substitute.For<ICrmLeadRepository>(),
                unitOfWork,
                idempotency,
                noPermissionUser,
                visibility,
                enc,
                fls
            ).Handle(
                new QualifyLeadCommand(
                    enc.Encrypt(Guid.NewGuid()),
                    QualificationDecision.Qualified,
                    ExpectedRowVersion: "v1",
                    IdempotencyKey: "authorization-coverage"
                ),
                CancellationToken.None
            ),
            "CRM_FORBIDDEN"
        );

        AssertForbidden(
            await new UpdateLeadCommandHandler(
                Substitute.For<ICrmLeadRepository>(),
                unitOfWork,
                noPermissionUser,
                visibility,
                enc,
                fls,
                idempotency
            ).Handle(new UpdateLeadCommand(enc.Encrypt(Guid.NewGuid())), CancellationToken.None),
            "CRM_FORBIDDEN"
        );

        AssertForbidden(
            await new GetAccountByIdQueryHandler(
                Substitute.For<ICrmAccountContactRefRepository>(),
                Substitute.For<ICrmPersonContactRefRepository>(),
                Substitute.For<ICrmOpportunityRepository>(),
                visibility,
                noPermissionUser,
                enc,
                contactRead,
                fls
            ).Handle(new GetAccountByIdQuery(enc.Encrypt(Guid.NewGuid())), CancellationToken.None),
            "CRM_FORBIDDEN"
        );

        AssertForbidden(
            await new LookupCandidateContactsQueryHandler(
                contactRead,
                noPermissionUser,
                enc,
                fls
            ).Handle(new LookupCandidateContactsQuery("search", "account"), CancellationToken.None),
            "Forbidden"
        );

        AssertForbidden(
            await new GetContactByIdQueryHandler(
                Substitute.For<ICrmPersonContactRefRepository>(),
                Substitute.For<ICrmAccountContactRefRepository>(),
                Substitute.For<ICrmOpportunityRepository>(),
                visibility,
                noPermissionUser,
                enc,
                contactRead,
                fls
            ).Handle(new GetContactByIdQuery(enc.Encrypt(Guid.NewGuid())), CancellationToken.None),
            "CRM_FORBIDDEN"
        );

        AssertForbidden(
            await new GetLeadByIdQueryHandler(
                Substitute.For<ICrmLeadRepository>(),
                visibility,
                noPermissionUser,
                enc,
                fls
            ).Handle(new GetLeadByIdQuery(enc.Encrypt(Guid.NewGuid())), CancellationToken.None),
            "Forbidden"
        );

        AssertForbidden(
            await new GetLeadsQueryHandler(
                Substitute.For<ICrmLeadRepository>(),
                visibility,
                noPermissionUser,
                enc,
                fls
            ).Handle(new GetLeadsQuery(), CancellationToken.None),
            "Forbidden"
        );

        AssertForbidden(
            await new GetOpportunitiesQueryHandler(
                Substitute.For<ICrmOpportunityRepository>(),
                visibility,
                noPermissionUser,
                enc,
                fls
            ).Handle(new GetOpportunitiesQuery(), CancellationToken.None),
            "Forbidden"
        );

        AssertForbidden(
            await new GetOpportunityByIdQueryHandler(
                Substitute.For<ICrmOpportunityRepository>(),
                visibility,
                noPermissionUser,
                enc,
                fls
            ).Handle(
                new GetOpportunityByIdQuery(enc.Encrypt(Guid.NewGuid())),
                CancellationToken.None
            ),
            "Forbidden"
        );

        AssertForbidden(
            await new GetCrmSettingsQueryHandler(
                Substitute.For<ICrmSettingsRepository>(),
                noPermissionUser
            ).Handle(new GetCrmSettingsQuery(), CancellationToken.None),
            "CRM_FORBIDDEN"
        );
    }

    // -------------------------------------------------------------------------
    // 4. Reviewer #30 Security, FLS Search Oracle, Deal Role Sync & Batch Query Tests
    // -------------------------------------------------------------------------

    [Fact]
    public async Task LookupCandidateContacts_ResolvesContactsFlsBeforeQuery_AndForwardsFilterAndIncludeFlags()
    {
        var contactRead = Substitute.For<ICrmContactDirectoryReadService>();
        var fls = Substitute.For<IRestrictedFieldsResolver>();
        var enc = CreateStrictEncryptor();

        var personContactId = Guid.NewGuid();
        var orgContactId = Guid.NewGuid();

        contactRead
            .FindCandidateContactsAsync(
                Arg.Any<string>(),
                Arg.Any<CrmContactDirectoryReadPurpose>(),
                Arg.Any<string?>(),
                Arg.Any<bool>(),
                Arg.Any<bool>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci =>
            {
                var kind = ci.ArgAt<string?>(2);
                return kind == "Person"
                    ? new[]
                    {
                        new CrmContactMaskedSummaryDto(
                            personContactId,
                            "Sami Adel",
                            null,
                            "Person",
                            true,
                            "hidden@person.test",
                            "+966500000001"
                        ),
                    }
                    : new[]
                    {
                        new CrmContactMaskedSummaryDto(
                            orgContactId,
                            "Ahly Club",
                            null,
                            "Organization",
                            true,
                            "info@ahly.test",
                            null
                        ),
                    };
            });

        var caller = FakeCurrentUser
            .Authenticated()
            .AsClientUser()
            .ForTenant(_tenantId)
            .WithId(_callerUserId)
            .WithPermissions("crm.accounts.read");

        var handler = new LookupCandidateContactsQueryHandler(contactRead, caller, enc, fls);

        // When crm.contacts restricts email & phone, handler must forward includeEmail: false, includePhone: false
        fls.GetRestrictedFieldsAsync("crm.contacts", Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "email", "phone" });

        var contactRes = await handler.Handle(
            new LookupCandidateContactsQuery("sami", "contact"),
            CancellationToken.None
        );

        contactRes.IsSuccess.Should().BeTrue();
        contactRes.Value.Should().HaveCount(1);
        contactRes.Value[0].Email.Should().BeNull();
        contactRes.Value[0].Phone.Should().BeNull();
        await contactRead
            .Received(1)
            .FindCandidateContactsAsync(
                "sami",
                CrmContactDirectoryReadPurpose.ContactDirectoryAndDetail,
                "Person",
                false,
                false,
                Arg.Any<CancellationToken>()
            );

        // When only phone is masked and kind is "account", includeEmail: true, includePhone: false, canonicalContactKind: "Organization"
        fls.GetRestrictedFieldsAsync("crm.contacts", Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "phone" });

        var accountRes = await handler.Handle(
            new LookupCandidateContactsQuery("ahly", "account"),
            CancellationToken.None
        );

        accountRes.IsSuccess.Should().BeTrue();
        accountRes.Value.Should().HaveCount(1);
        accountRes.Value[0].Email.Should().Be("info@ahly.test");
        accountRes.Value[0].Phone.Should().BeNull();
        await contactRead
            .Received(1)
            .FindCandidateContactsAsync(
                "ahly",
                CrmContactDirectoryReadPurpose.AccountDirectoryAndDetail,
                "Organization",
                true,
                false,
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task LookupCrmAssignees_AndCrmEntityLookupProvider_BlockRestrictedLeadAndUserEmailSearchOracle()
    {
        // Part 1: LookupCrmAssigneesQueryHandler gates includeEmailInSearch from users.email FLS
        var customerAccountReader = Substitute.For<ICrmTenantUserLookupReader>();
        var teamReader = Substitute.For<ICrmTenantTeamLookupReader>();
        var fls = Substitute.For<IRestrictedFieldsResolver>();
        var enc = CreateStrictEncryptor();

        customerAccountReader
            .SearchActiveUsersAsync(
                Arg.Any<Guid>(),
                Arg.Any<string?>(),
                Arg.Any<int>(),
                Arg.Any<bool>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(Array.Empty<CrmAssigneeCandidateDto>());

        var caller = FakeCurrentUser
            .Authenticated()
            .AsClientUser()
            .ForTenant(_tenantId)
            .WithId(_callerUserId)
            .WithPermissions("crm.leads.read");

        var assigneeHandler = new LookupCrmAssigneesQueryHandler(
            customerAccountReader,
            teamReader,
            caller,
            enc,
            fls
        );

        fls.GetRestrictedFieldsAsync("customer-accounts", Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "email" });
        await assigneeHandler.Handle(
            new LookupCrmAssigneesQuery(Search: "ali@secret.test", Kind: "user"),
            CancellationToken.None
        );
        await customerAccountReader
            .Received(1)
            .SearchActiveUsersAsync(
                _tenantId,
                "ali@secret.test",
                Arg.Any<int>(),
                false,
                Arg.Any<CancellationToken>()
            );

        fls.GetRestrictedFieldsAsync("customer-accounts", Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>(StringComparer.OrdinalIgnoreCase));
        await assigneeHandler.Handle(
            new LookupCrmAssigneesQuery(Search: "ali@public.test", Kind: "user"),
            CancellationToken.None
        );
        await customerAccountReader
            .Received(1)
            .SearchActiveUsersAsync(
                _tenantId,
                "ali@public.test",
                Arg.Any<int>(),
                true,
                Arg.Any<CancellationToken>()
            );

        // Part 2: CrmEntityLookupProvider prevents crm.lead email/company FLS search oracle
        var options = new DbContextOptionsBuilder<PostgreSqlCRMDbContext>()
            .UseInMemoryDatabase("crm-lookup-fls-" + Guid.NewGuid().ToString("N"))
            .Options;
        await using var db = new PostgreSqlCRMDbContext(options, new DatabaseOptions(), caller);

        db.Leads.Add(
            new CrmLead
            {
                Id = Guid.NewGuid(),
                TenantId = _tenantId,
                Title = "VIP Enterprise Prospect",
                CompanyName = "Hidden Holding Ltd",
                Email = "secret-oracle@hidden.test",
                FirstName = "VIP",
                LastName = "Lead",
                OwnerUserId = _callerUserId,
            }
        );
        await db.SaveChangesAsync();

        var leadFls = Substitute.For<IRestrictedFieldsResolver>();
        leadFls
            .GetRestrictedFieldsAsync("crm.leads", Arg.Any<CancellationToken>())
            .Returns(
                new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Email", "CompanyName" }
            );

        var provider = new CrmEntityLookupProvider(
            db,
            Substitute.For<ICrmContactDirectoryReadService>(),
            leadFls,
            caller,
            new CRM.Infrastructure.Services.CrmRecordVisibilityPolicy(db)
        );
        var scope = EntityLookupScope.ForTenants([_tenantId]);

        var emailLookup = await provider.SearchAsync(
            new EntityLookupRequest("crm.lead", "secret-oracle@hidden.test", 1, 10),
            scope,
            CancellationToken.None
        );
        emailLookup.TotalCount.Should().Be(0);
        emailLookup.Items.Should().BeEmpty();

        var companyLookup = await provider.SearchAsync(
            new EntityLookupRequest("crm.lead", "Hidden Holding Ltd", 1, 10),
            scope,
            CancellationToken.None
        );
        companyLookup.TotalCount.Should().Be(0);
        companyLookup.Items.Should().BeEmpty();

        var titleLookup = await provider.SearchAsync(
            new EntityLookupRequest("crm.lead", "VIP Enterprise Prospect", 1, 10),
            scope,
            CancellationToken.None
        );
        titleLookup.TotalCount.Should().Be(1);
        titleLookup.Items[0].Item.Secondary.Should().BeNull();
    }

    [Fact]
    public async Task DealContactRole_RemoveReconcilesPrimaryContactRole_IgnoreQueryFiltersEnforcesTenant_AndGetRolesBatchesContacts()
    {
        var enc = CreateStrictEncryptor();
        var fls = CreateEmptyFlsResolver();
        var idemp = Substitute.For<ICrmIdempotencyStore>();
        var caller = FakeCurrentUser
            .Authenticated()
            .ForTenant(_tenantId)
            .WithId(_callerUserId)
            .WithPermissions(
                "crm.opportunities.read",
                "crm.opportunities.update",
                "crm.opportunities.stage"
            );

        var options = new DbContextOptionsBuilder<PostgreSqlCRMDbContext>()
            .UseInMemoryDatabase("crm-deal-role-sync-" + Guid.NewGuid().ToString("N"))
            .Options;
        await using var db = new PostgreSqlCRMDbContext(options, new DatabaseOptions(), caller);

        var pipeline = BuildDealPipeline(
            _tenantId,
            stage1ExitFieldsJson: """["primaryContactRole"]"""
        );
        var canonicalContactId = Guid.NewGuid();
        var opp = new CrmOpportunity
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            Title = "Committee Sync Deal",
            PipelineId = pipeline.Id,
            StageId = pipeline.Stages.First().Id,
            StageKey = "default.discovery",
            StageLabelEnSnapshot = "Discovery",
            Status = OpportunityStatus.Open,
            EstimatedAmount = 15000m,
            CurrencyCode = "SAR",
            PrimaryContactRole = "DecisionMaker",
            OwnerUserId = _callerUserId,
        };
        var role = new CrmDealContactRole
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            OpportunityId = opp.Id,
            CanonicalContactId = canonicalContactId,
            StakeholderRole = "DecisionMaker",
            IsPrimary = true,
        };
        var softDeletedRole = new CrmDealContactRole
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            OpportunityId = opp.Id,
            CanonicalContactId = Guid.NewGuid(),
            StakeholderRole = "Influencer",
            IsDeleted = true,
        };

        db.Pipelines.Add(pipeline);
        db.Opportunities.Add(opp);
        db.DealContactRoles.AddRange(role, softDeletedRole);
        await db.SaveChangesAsync();

        var sqlOppRepo = new CrmOpportunityRepository(db);

        // Tenant-scoped IgnoreQueryFilters lookup must never leak soft-deleted role to another tenant
        var foreignDeletedLookup = await sqlOppRepo.FindContactRoleIncludingDeletedAsync(
            _otherTenantId,
            opp.Id,
            softDeletedRole.CanonicalContactId,
            CancellationToken.None
        );
        foreignDeletedLookup.Should().BeNull();

        var ownDeletedLookup = await sqlOppRepo.FindContactRoleIncludingDeletedAsync(
            _tenantId,
            opp.Id,
            softDeletedRole.CanonicalContactId,
            CancellationToken.None
        );
        ownDeletedLookup.Should().NotBeNull();
        ownDeletedLookup!.Id.Should().Be(softDeletedRole.Id);

        // Removing the sole active role must clear opp.PrimaryContactRole so primaryContactRole gate blocks advancing
        var uow = Substitute.For<ICRMUnitOfWork>();
        uow.SaveChangesAsync(Arg.Any<CancellationToken>())
            .Returns(ci => db.SaveChangesAsync(ci.Arg<CancellationToken>()));
        var visibility = new CrmRecordVisibilityPolicy(db);

        var removeHandler = new RemoveDealContactRoleCommandHandler(
            sqlOppRepo,
            visibility,
            uow,
            caller,
            enc
        );
        var removeRes = await removeHandler.Handle(
            new RemoveDealContactRoleCommand(enc.Encrypt(opp.Id), enc.Encrypt(role.Id)),
            CancellationToken.None
        );
        removeRes.IsSuccess.Should().BeTrue();
        opp.PrimaryContactRole.Should().BeNull();

        var pipelineRepo = Substitute.For<ICrmPipelineRepository>();
        pipelineRepo
            .GetByIdWithStagesAsync(pipeline.Id, Arg.Any<CancellationToken>())
            .Returns(pipeline);

        var moveHandler = new MoveOpportunityStageCommandHandler(
            sqlOppRepo,
            pipelineRepo,
            uow,
            idemp,
            caller,
            visibility,
            enc,
            fls
        );
        var moveRes = await moveHandler.Handle(
            new MoveOpportunityStageCommand(
                OpportunityId: enc.Encrypt(opp.Id),
                TargetStageKey: "default.qualification",
                ExpectedRowVersion: Convert.ToBase64String(opp.RowVersion!),
                IdempotencyKey: "move-after-role-remove-01"
            ),
            CancellationToken.None
        );
        moveRes.IsFailure.Should().BeTrue();
        moveRes.Error.Code.Should().Be("CRM_STAGE_EXIT_FIELD_REQUIRED");

        // GetDealContactRolesQueryHandler must batch-load PersonContactRefs via GetByPersonContactIdsAsync (no N+1)
        var mockOppRepo = Substitute.For<ICrmOpportunityRepository>();
        var mockContactRepo = Substitute.For<ICrmPersonContactRefRepository>();
        var mockContactRead = Substitute.For<ICrmContactDirectoryReadService>();
        var batchContact1 = Guid.NewGuid();
        var batchContact2 = Guid.NewGuid();
        var batchOpp = new CrmOpportunity
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            Title = "Batch Roles Opp",
            OwnerUserId = _callerUserId,
        };
        mockOppRepo.GetByIdAsync(batchOpp.Id, Arg.Any<CancellationToken>()).Returns(batchOpp);
        mockOppRepo
            .GetContactRolesAsync(batchOpp.Id, Arg.Any<CancellationToken>())
            .Returns(
                new[]
                {
                    new CrmDealContactRole
                    {
                        Id = Guid.NewGuid(),
                        TenantId = _tenantId,
                        OpportunityId = batchOpp.Id,
                        CanonicalContactId = batchContact1,
                        StakeholderRole = "Champion",
                        IsPrimary = true,
                    },
                    new CrmDealContactRole
                    {
                        Id = Guid.NewGuid(),
                        TenantId = _tenantId,
                        OpportunityId = batchOpp.Id,
                        CanonicalContactId = batchContact2,
                        StakeholderRole = "Evaluator",
                    },
                }
            );
        mockContactRead
            .GetContactSummariesAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new Dictionary<Guid, CrmContactMaskedSummaryDto>
                {
                    [batchContact1] = new(
                        batchContact1,
                        "Lina Tarek",
                        null,
                        "Person",
                        true,
                        "lina@corp.test"
                    ),
                    [batchContact2] = new(
                        batchContact2,
                        "Omar Zaki",
                        null,
                        "Person",
                        true,
                        "omar@corp.test"
                    ),
                }
            );
        mockContactRepo
            .GetByPersonContactIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new Dictionary<Guid, CrmPersonContactRef>
                {
                    [batchContact1] = new()
                    {
                        Id = Guid.NewGuid(),
                        TenantId = _tenantId,
                        PersonContactId = batchContact1,
                        JobTitleSnapshot = "VP Engineering",
                    },
                    [batchContact2] = new()
                    {
                        Id = Guid.NewGuid(),
                        TenantId = _tenantId,
                        PersonContactId = batchContact2,
                        JobTitleSnapshot = "IT Director",
                    },
                }
            );

        var rolesHandler = new GetDealContactRolesQueryHandler(
            mockOppRepo,
            visibility,
            caller,
            enc,
            mockContactRead,
            mockContactRepo,
            fls
        );
        var rolesRes = await rolesHandler.Handle(
            new GetDealContactRolesQuery(enc.Encrypt(batchOpp.Id)),
            CancellationToken.None
        );

        rolesRes.IsSuccess.Should().BeTrue();
        rolesRes.Value.Should().HaveCount(2);
        rolesRes
            .Value.First(r => r.ContactDisplayName == "Lina Tarek")
            .JobTitle.Should()
            .Be("VP Engineering");
        await mockContactRepo
            .Received(1)
            .GetByPersonContactIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            );
        await mockContactRepo
            .DidNotReceive()
            .GetByPersonContactIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task LeadConversionParity_DynamicTriggerAndConvertCommand_EnforceSentinelDateExpectedCloseAndPrimaryRole()
    {
        var enc = CreateStrictEncryptor();
        var fls = CreateEmptyFlsResolver();
        var uow = Substitute.For<ICRMUnitOfWork>();
        var idemp = Substitute.For<ICrmIdempotencyStore>();
        var visibility = CreateRealVisibilityPolicy();
        visibility
            .CanViewRecordAsync(
                Arg.Any<CrmLead>(),
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<DateTime>(),
                CrmGrantEntityType.Lead,
                Arg.Any<CancellationToken>()
            )
            .Returns(true);

        var caller = FakeCurrentUser
            .Authenticated()
            .ForTenant(_tenantId)
            .WithId(_callerUserId)
            .WithPermissions("crm.leads.update", "crm.leads.convert", "crm.opportunities.create");

        // Part 1: Dynamic MoveLeadStage with TriggerDealConversion sets AccountId, PrimaryContactRole, primary role & Converted refs
        var leadPipeline = BuildLeadPipeline(_tenantId);
        var qualifiedStage = leadPipeline.Stages.First(s => s.StageKey == "lead.qualified");
        qualifiedStage.TriggerDealConversion = true;
        var dealPipeline = BuildDealPipeline(_tenantId);

        var orgContactId = Guid.NewGuid();
        var personContactId = Guid.NewGuid();

        var leadRepo = Substitute.For<ICrmLeadRepository>();
        var oppRepo = Substitute.For<ICrmOpportunityRepository>();
        var pipelineRepo = Substitute.For<ICrmPipelineRepository>();
        var accountRepo = Substitute.For<ICrmAccountContactRefRepository>();
        var contactRepo = Substitute.For<ICrmPersonContactRefRepository>();
        var contactWrite = Substitute.For<ICrmContactDirectoryWriteFacade>();

        var dynamicLead = new CrmLead
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            Title = "Stadium Lighting",
            FirstName = "Kareem",
            LastName = "Nabil",
            CompanyName = "Ahly Club",
            Email = "kareem@ahly.club",
            Phone = "+966500000111",
            PipelineId = leadPipeline.Id,
            StageKey = "lead.new",
            Status = LeadStatus.New,
            EstimatedValue = 90000m,
            OwnerUserId = _callerUserId,
            RowVersion = Guid.NewGuid().ToByteArray(),
        };

        leadRepo.GetByIdAsync(dynamicLead.Id, Arg.Any<CancellationToken>()).Returns(dynamicLead);
        pipelineRepo
            .GetByIdWithStagesAsync(leadPipeline.Id, Arg.Any<CancellationToken>())
            .Returns(leadPipeline);
        pipelineRepo.EnsureDefaultPipelineAsync(Arg.Any<CancellationToken>()).Returns(dealPipeline);
        contactWrite
            .EnsureOrganizationContactAsync("Ahly Club", null, Arg.Any<CancellationToken>())
            .Returns(orgContactId);
        contactWrite
            .EnsurePersonContactAsync("Kareem Nabil", null, Arg.Any<CancellationToken>())
            .Returns(personContactId);

        CrmOpportunity? createdDynamicOpp = null;
        CrmDealContactRole? createdDynamicRole = null;
        oppRepo
            .When(r => r.AddAsync(Arg.Any<CrmOpportunity>(), Arg.Any<CancellationToken>()))
            .Do(ci => createdDynamicOpp = ci.ArgAt<CrmOpportunity>(0));
        oppRepo
            .When(r =>
                r.AddContactRoleAsync(Arg.Any<CrmDealContactRole>(), Arg.Any<CancellationToken>())
            )
            .Do(ci => createdDynamicRole = ci.ArgAt<CrmDealContactRole>(0));

        var moveLeadHandler = new MoveLeadStageCommandHandler(
            leadRepo,
            pipelineRepo,
            uow,
            caller,
            enc,
            fls,
            opportunityRepository: oppRepo,
            accountContactRefRepository: accountRepo,
            visibilityPolicy: visibility,
            personContactRefRepository: contactRepo,
            governanceDependencies: new CrmStageGovernanceDependencies(
                contactWriteFacade: contactWrite
            )
        );

        var moveLeadRes = await moveLeadHandler.Handle(
            new MoveLeadStageCommand(
                LeadId: enc.Encrypt(dynamicLead.Id),
                TargetStageKey: "lead.qualified",
                Reason: "Qualified for deal creation",
                ExpectedRowVersion: Convert.ToBase64String(dynamicLead.RowVersion!)
            ),
            CancellationToken.None
        );

        moveLeadRes.IsSuccess.Should().BeTrue();
        createdDynamicOpp.Should().NotBeNull();
        createdDynamicOpp!.AccountId.Should().NotBeNull();
        createdDynamicOpp.PrimaryContactRole.Should().Be("DecisionMaker");
        createdDynamicRole.Should().NotBeNull();
        createdDynamicRole!.CanonicalContactId.Should().Be(personContactId);
        createdDynamicRole.StakeholderRole.Should().Be("DecisionMaker");
        dynamicLead.ConvertedAccountId.Should().Be(createdDynamicOpp.AccountId!.Value);
        dynamicLead.ConvertedContactId.Should().NotBeNull();
        await contactWrite
            .Received(1)
            .EnsureRelationshipAsync(
                personContactId,
                orgContactId,
                "PrimaryContact",
                Arg.Any<CancellationToken>()
            );

        // Part 2: ConvertLeadToOpportunity rejects <= 1900 sentinel TargetCloseDate, enforces expectedCloseDate, sets PrimaryContactRole
        var convertPipeline = BuildDealPipeline(
            _tenantId,
            stage1ExitFieldsJson: """["expectedCloseDate"]"""
        );
        var convLead = new CrmLead
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            Title = "Direct Convert Deal",
            Status = LeadStatus.Qualified,
            VerifiedContactId = orgContactId,
            OrganizationContactId = orgContactId,
            PersonContactId = personContactId,
            OwnerUserId = _callerUserId,
            RowVersion = Guid.NewGuid().ToByteArray(),
        };

        var convLeadRepo = Substitute.For<ICrmLeadRepository>();
        var convOppRepo = Substitute.For<ICrmOpportunityRepository>();
        var convPipeRepo = Substitute.For<ICrmPipelineRepository>();
        var convCorrRepo = Substitute.For<ICrmContactOperationCorrelationRepository>();
        convLeadRepo
            .GetByIdWithTrackingAsync(convLead.Id, Arg.Any<CancellationToken>())
            .Returns(convLead);
        convPipeRepo
            .EnsureDefaultPipelineAsync(Arg.Any<CancellationToken>())
            .Returns(convertPipeline);
        convPipeRepo
            .GetByIdWithStagesAsync(convertPipeline.Id, Arg.Any<CancellationToken>())
            .Returns(convertPipeline);

        var convertHandler = new ConvertLeadToOpportunityCommandHandler(
            convLeadRepo,
            convOppRepo,
            convPipeRepo,
            accountRepo,
            contactRepo,
            convCorrRepo,
            uow,
            idemp,
            caller,
            visibility,
            enc,
            fls,
            contactWrite
        );

        var sentinelRes = await convertHandler.Handle(
            new ConvertLeadToOpportunityCommand(
                LeadId: enc.Encrypt(convLead.Id),
                OpportunityTitle: "Sentinel Reject Deal",
                EstimatedAmount: 25000m,
                CurrencyCode: "SAR",
                TargetStageKey: "default.discovery",
                TargetCloseDate: new DateTime(1900, 1, 1, 0, 0, 0, DateTimeKind.Utc),
                ExpectedRowVersion: Convert.ToBase64String(convLead.RowVersion!),
                IdempotencyKey: "conv-sentinel-01"
            ),
            CancellationToken.None
        );
        sentinelRes.IsFailure.Should().BeTrue();
        sentinelRes.Error.Code.Should().Be("CRM_VALIDATION_FAILED");

        var expectedCloseGateRes = await convertHandler.Handle(
            new ConvertLeadToOpportunityCommand(
                LeadId: enc.Encrypt(convLead.Id),
                OpportunityTitle: "Missing Expected Close Gate",
                EstimatedAmount: 25000m,
                CurrencyCode: "SAR",
                TargetStageKey: "default.qualification",
                TargetCloseDate: null,
                ExpectedRowVersion: Convert.ToBase64String(convLead.RowVersion!),
                IdempotencyKey: "conv-expected-close-01"
            ),
            CancellationToken.None
        );
        expectedCloseGateRes.IsFailure.Should().BeTrue();
        expectedCloseGateRes.Error.Code.Should().Be("CRM_STAGE_EXIT_FIELD_REQUIRED");

        CrmOpportunity? convertedOpp = null;
        convOppRepo
            .When(r => r.AddAsync(Arg.Any<CrmOpportunity>(), Arg.Any<CancellationToken>()))
            .Do(ci => convertedOpp = ci.ArgAt<CrmOpportunity>(0));

        var okConvRes = await convertHandler.Handle(
            new ConvertLeadToOpportunityCommand(
                LeadId: enc.Encrypt(convLead.Id),
                OpportunityTitle: "Valid Converted Deal",
                EstimatedAmount: 25000m,
                CurrencyCode: "SAR",
                TargetStageKey: "default.qualification",
                TargetCloseDate: DateTime.UtcNow.AddDays(30),
                ExpectedRowVersion: Convert.ToBase64String(convLead.RowVersion!),
                IdempotencyKey: "conv-valid-01"
            ),
            CancellationToken.None
        );
        okConvRes.IsSuccess.Should().BeTrue();
        convertedOpp.Should().NotBeNull();
        convertedOpp!.PrimaryContactRole.Should().Be("DecisionMaker");
        await convOppRepo
            .Received(1)
            .AddContactRoleAsync(
                Arg.Is<CrmDealContactRole>(r =>
                    r.CanonicalContactId == personContactId
                    && r.StakeholderRole == "DecisionMaker"
                    && r.IsPrimary
                ),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task GetAccountsQueryHandler_UsesBatchCountMethods_AndSqlRepositoriesReturnExactGroupByCounts()
    {
        var enc = CreateStrictEncryptor();
        var contactRead = Substitute.For<ICrmContactDirectoryReadService>();
        var caller = FakeCurrentUser
            .Authenticated()
            .ForTenant(_tenantId)
            .WithId(_callerUserId)
            .WithPermissions("crm.accounts.read");

        var options = new DbContextOptionsBuilder<PostgreSqlCRMDbContext>()
            .UseInMemoryDatabase("crm-accounts-batch-counts-" + Guid.NewGuid().ToString("N"))
            .Options;
        await using var db = new PostgreSqlCRMDbContext(options, new DatabaseOptions(), caller);

        var acc1 = new CrmAccountContactRef
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            CanonicalContactId = Guid.NewGuid(),
            ContactTypeSnapshot = ContactTypeSnapshot.Organization,
            OwnerUserId = _callerUserId,
        };
        var acc2 = new CrmAccountContactRef
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            CanonicalContactId = Guid.NewGuid(),
            ContactTypeSnapshot = ContactTypeSnapshot.Organization,
            OwnerUserId = _callerUserId,
        };
        var foreignAcc = new CrmAccountContactRef
        {
            Id = Guid.NewGuid(),
            TenantId = _otherTenantId,
            CanonicalContactId = Guid.NewGuid(),
            ContactTypeSnapshot = ContactTypeSnapshot.Organization,
            OwnerUserId = _otherRepId,
        };

        db.AccountContactRefs.AddRange(acc1, acc2, foreignAcc);
        db.PersonContactRefs.AddRange(
            new CrmPersonContactRef
            {
                Id = Guid.NewGuid(),
                TenantId = _tenantId,
                PersonContactId = Guid.NewGuid(),
                PrimaryAccountId = acc1.Id,
                OwnerUserId = _callerUserId,
            },
            new CrmPersonContactRef
            {
                Id = Guid.NewGuid(),
                TenantId = _tenantId,
                PersonContactId = Guid.NewGuid(),
                PrimaryAccountId = acc1.Id,
                OwnerUserId = _callerUserId,
            },
            new CrmPersonContactRef
            {
                Id = Guid.NewGuid(),
                TenantId = _tenantId,
                PersonContactId = Guid.NewGuid(),
                PrimaryAccountId = acc1.Id,
                OwnerUserId = _callerUserId,
                IsDeleted = true,
            },
            new CrmPersonContactRef
            {
                Id = Guid.NewGuid(),
                TenantId = _otherTenantId,
                PersonContactId = Guid.NewGuid(),
                PrimaryAccountId = acc2.Id,
                OwnerUserId = _otherRepId,
            }
        );
        db.Opportunities.AddRange(
            new CrmOpportunity
            {
                Id = Guid.NewGuid(),
                TenantId = _tenantId,
                Title = "Acc1 Opp 1",
                AccountId = acc1.Id,
                StageKey = "default.discovery",
                StageLabelEnSnapshot = "Discovery",
                Status = OpportunityStatus.Open,
                OwnerUserId = _callerUserId,
            },
            new CrmOpportunity
            {
                Id = Guid.NewGuid(),
                TenantId = _tenantId,
                Title = "Acc2 OtherRep Excluded",
                AccountId = acc2.Id,
                StageKey = "default.discovery",
                StageLabelEnSnapshot = "Discovery",
                Status = OpportunityStatus.Open,
                OwnerUserId = _otherRepId,
            },
            new CrmOpportunity
            {
                Id = Guid.NewGuid(),
                TenantId = _tenantId,
                Title = "Acc2 Deleted Excluded",
                AccountId = acc2.Id,
                StageKey = "default.discovery",
                StageLabelEnSnapshot = "Discovery",
                Status = OpportunityStatus.Open,
                OwnerUserId = _callerUserId,
                IsDeleted = true,
            }
        );
        await db.SaveChangesAsync();

        var visibility = new CrmRecordVisibilityPolicy(db);
        var accountRepo = new CrmAccountContactRefRepository(db);
        var contactRepo = new CrmPersonContactRefRepository(db);
        var oppRepo = new CrmOpportunityRepository(db);

        contactRead
            .GetContactSummariesAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new Dictionary<Guid, CrmContactMaskedSummaryDto>
                {
                    [acc1.CanonicalContactId] = new(
                        acc1.CanonicalContactId,
                        "Alpha Corp",
                        null,
                        "Organization",
                        true
                    ),
                    [acc2.CanonicalContactId] = new(
                        acc2.CanonicalContactId,
                        "Beta Corp",
                        null,
                        "Organization",
                        true
                    ),
                }
            );

        var handler = new GetAccountsQueryHandler(
            accountRepo,
            contactRepo,
            oppRepo,
            visibility,
            caller,
            enc,
            contactRead
        );
        var sqlResult = await handler.Handle(new GetAccountsQuery(1, 20), CancellationToken.None);

        sqlResult.IsSuccess.Should().BeTrue();
        sqlResult.Value.TotalCount.Should().Be(2);
        var dto1 = sqlResult.Value.Items.Single(x => x.ContactLegalNameEn == "Alpha Corp");
        dto1.LinkedContactsCount.Should().Be(2);
        dto1.ActiveOpportunitiesCount.Should().Be(1);
        var dto2 = sqlResult.Value.Items.Single(x => x.ContactLegalNameEn == "Beta Corp");
        dto2.LinkedContactsCount.Should().Be(0);
        dto2.ActiveOpportunitiesCount.Should().Be(0);

        // Verify mock call cardinality: exactly 1 batch count call per child entity type, zero GetPagedAsync loops
        var mockAccRepo = Substitute.For<ICrmAccountContactRefRepository>();
        var mockContactRepo = Substitute.For<ICrmPersonContactRefRepository>();
        var mockOppRepo = Substitute.For<ICrmOpportunityRepository>();
        mockAccRepo
            .GetPagedAsync(
                1,
                20,
                Arg.Any<Expression<Func<CrmAccountContactRef, bool>>?>(),
                null,
                null,
                Arg.Any<CancellationToken>()
            )
            .Returns(([acc1, acc2], 2));
        mockContactRepo
            .CountByAccountIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<Expression<Func<CrmPersonContactRef, bool>>?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new Dictionary<Guid, int> { [acc1.Id] = 3 });
        mockOppRepo
            .CountByAccountIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<Expression<Func<CrmOpportunity, bool>>?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new Dictionary<Guid, int> { [acc2.Id] = 4 });

        var mockHandler = new GetAccountsQueryHandler(
            mockAccRepo,
            mockContactRepo,
            mockOppRepo,
            CreateRealVisibilityPolicy(),
            caller,
            enc,
            contactRead
        );
        var mockRes = await mockHandler.Handle(new GetAccountsQuery(1, 20), CancellationToken.None);

        mockRes.IsSuccess.Should().BeTrue();
        await mockContactRepo
            .Received(1)
            .CountByAccountIdsAsync(
                Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Count == 2),
                Arg.Any<Expression<Func<CrmPersonContactRef, bool>>?>(),
                Arg.Any<CancellationToken>()
            );
        await mockOppRepo
            .Received(1)
            .CountByAccountIdsAsync(
                Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Count == 2),
                Arg.Any<Expression<Func<CrmOpportunity, bool>>?>(),
                Arg.Any<CancellationToken>()
            );
        await mockContactRepo
            .DidNotReceive()
            .GetPagedAsync(
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<Expression<Func<CrmPersonContactRef, bool>>?>(),
                Arg.Any<string?>(),
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>()
            );
        await mockOppRepo
            .DidNotReceive()
            .GetPagedAsync(
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<Expression<Func<CrmOpportunity, bool>>?>(),
                Arg.Any<string?>(),
                Arg.Any<OpportunityStatus?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            );
    }
}
