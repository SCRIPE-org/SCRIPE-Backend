using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using Core.Application.Common;
using CRM.Application.Abstractions;
using CRM.Application.Authorization;
using CRM.Application.Commands.Accounts;
using CRM.Application.Commands.Contacts;
using CRM.Application.Commands.Leads;
using CRM.Application.Commands.Pipelines;
using CRM.Application.DTOs.Pipelines;
using CRM.Domain.Constants;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;
using NSubstitute;
using Xunit;

namespace CRM.Application.Tests;

/// <summary>
/// Unit tests verifying gold-standard durable idempotency (<see cref="CrmIdempotencyReceipt"/>)
/// on all remaining CRM mutating command handlers:
/// - <see cref="UpdateLeadCommandHandler"/>
/// - <see cref="AssignLeadOwnerCommandHandler"/>
/// - <see cref="UpdateAccountCommandHandler"/>
/// - <see cref="UpdateContactCommandHandler"/>
/// - <see cref="UpdateDefaultPipelineCommandHandler"/>
/// </summary>
public class CrmRemainingMutationsIdempotencyTests
{
    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _userId = Guid.NewGuid();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly ICRMUnitOfWork _unitOfWork = Substitute.For<ICRMUnitOfWork>();
    private readonly ICrmIdempotencyStore _idempotencyStore =
        Substitute.For<ICrmIdempotencyStore>();
    private readonly ICrmRecordVisibilityPolicy _visibilityPolicy =
        Substitute.For<ICrmRecordVisibilityPolicy>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver =
        Substitute.For<IRestrictedFieldsResolver>();
    private readonly ICrmPartyReadService _partyReadService =
        Substitute.For<ICrmPartyReadService>();
    private readonly List<CrmIdempotencyReceipt> _storedReceipts = new();

    public CrmRemainingMutationsIdempotencyTests()
    {
        _currentUser.EffectiveTenantId.Returns(_tenantId);
        _currentUser.TenantId.Returns(_tenantId);
        _currentUser.Id.Returns(_userId);
        _currentUser.IsAuthenticated.Returns(true);
        _currentUser.HasPermission(Arg.Any<string>()).Returns(true);

        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns(ci => "enc_" + ci.Arg<Guid>().ToString("N"));
        _idEncryption
            .TryDecrypt(Arg.Any<string>())
            .Returns(ci =>
            {
                var str = ci.Arg<string>();
                if (string.IsNullOrWhiteSpace(str))
                    return (Guid?)null;
                if (str.StartsWith("enc_") && Guid.TryParse(str[4..], out var g))
                    return g;
                return Guid.TryParse(str, out var direct) ? direct : null;
            });

        _restrictedFieldsResolver
            .GetRestrictedFieldsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>());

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
                Arg.Any<CrmAccountPartyRef>(),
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
                Arg.Any<CrmContactPartyRef>(),
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<DateTime>(),
                Arg.Any<CrmGrantEntityType?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        _visibilityPolicy
            .IsVisible(
                Arg.Any<CrmAccountPartyRef>(),
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<IReadOnlyList<Guid>>(),
                Arg.Any<CrmActiveGrants>()
            )
            .Returns(true);
        _visibilityPolicy
            .IsVisible(
                Arg.Any<CrmContactPartyRef>(),
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<IReadOnlyList<Guid>>(),
                Arg.Any<CrmActiveGrants>()
            )
            .Returns(true);

        _idempotencyStore
            .When(s => s.AddReceipt(Arg.Any<CrmIdempotencyReceipt>()))
            .Do(ci => _storedReceipts.Add(ci.Arg<CrmIdempotencyReceipt>()));

        _idempotencyStore
            .GetReceiptAsync(
                Arg.Any<Guid>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci =>
            {
                var tenantId = ci.ArgAt<Guid>(0);
                var opKey = ci.ArgAt<string>(1);
                var keyHash = ci.ArgAt<string>(2);
                return _storedReceipts.FirstOrDefault(r =>
                    r.TenantId == tenantId
                    && r.OperationKey == opKey
                    && r.IdempotencyKeyHash == keyHash
                );
            });
    }

    [Fact]
    public async Task UpdateLeadCommandHandler_PersistsIdempotencyReceipt_ReplaysIdenticalRequest_AndRejectsPayloadMismatch()
    {
        var leadRepo = Substitute.For<ICrmLeadRepository>();
        var leadId = Guid.NewGuid();
        var lead = new CrmLead
        {
            Id = leadId,
            TenantId = _tenantId,
            Title = "Initial Lead Title",
            FirstName = "Initial",
            LastName = "Lead",
            CompanyName = "Initial Co",
            Status = LeadStatus.New,
            OwnerUserId = _userId,
            RowVersion = [1, 2, 3, 4],
        };
        leadRepo.GetByIdAsync(leadId, Arg.Any<CancellationToken>()).Returns(lead);

        var handler = new UpdateLeadCommandHandler(
            leadRepo,
            _unitOfWork,
            _currentUser,
            _visibilityPolicy,
            _idEncryption,
            _restrictedFieldsResolver,
            _idempotencyStore
        );

        var cmd1 = new UpdateLeadCommand(
            LeadId: "enc_" + leadId.ToString("N"),
            Title: "Updated Lead Title",
            FirstName: "Mahmoud",
            LastName: "El-Khatib",
            CompanyName: "Al-Ahly Academy",
            Email: "lead@alahly.eg",
            Phone: "+201000000001",
            Source: "Website",
            EstimatedValue: 25000m,
            Currency: "EGP",
            Notes: "VIP",
            ExpectedRowVersion: Convert.ToBase64String(lead.RowVersion),
            IdempotencyKey: "idem-update-lead-01"
        );

        var firstResult = await handler.Handle(cmd1, CancellationToken.None);
        firstResult.IsSuccess.Should().BeTrue();
        firstResult.Value.IsReplay.Should().BeFalse();
        firstResult.Value.Title.Should().Be("Updated Lead Title");

        // Replay with updated ExpectedRowVersion (simulating client retry with refreshed ETag) -> must still match payload hash and increment ReplayCount
        var replayResult = await handler.Handle(
            cmd1 with
            {
                ExpectedRowVersion = Convert.ToBase64String(new byte[] { 9, 9, 9, 9 }),
            },
            CancellationToken.None
        );
        replayResult.IsSuccess.Should().BeTrue();
        replayResult.Value.IsReplay.Should().BeTrue();
        replayResult.IsReplay().Should().BeTrue();
        replayResult.Value.Title.Should().Be("Updated Lead Title");
        await _idempotencyStore
            .Received(1)
            .UpdateReplayAsync(Arg.Any<Guid>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>());

        // Same key with mutated payload -> 409 Conflict
        var mutatedCmd = cmd1 with
        {
            Title = "Different Lead Title",
        };
        var conflictResult = await handler.Handle(mutatedCmd, CancellationToken.None);
        conflictResult.IsFailure.Should().BeTrue();
        conflictResult.Error.Type.Should().Be(ErrorType.Conflict);
    }

    [Fact]
    public async Task AssignLeadOwnerCommandHandler_PersistsIdempotencyReceipt_ReplaysIdenticalRequest_AndRejectsPayloadMismatch()
    {
        var leadRepo = Substitute.For<ICrmLeadRepository>();
        var leadId = Guid.NewGuid();
        var newOwnerId = Guid.NewGuid();
        var lead = new CrmLead
        {
            Id = leadId,
            TenantId = _tenantId,
            Title = "Lead Owner Test",
            Status = LeadStatus.New,
            OwnerUserId = _userId,
            RowVersion = [1, 2, 3, 4],
        };
        leadRepo.GetByIdAsync(leadId, Arg.Any<CancellationToken>()).Returns(lead);

        var handler = new AssignLeadOwnerCommandHandler(
            leadRepo,
            _unitOfWork,
            _currentUser,
            _visibilityPolicy,
            _idEncryption,
            _restrictedFieldsResolver,
            _idempotencyStore
        );

        var cmd1 = new AssignLeadOwnerCommand(
            LeadId: "enc_" + leadId.ToString("N"),
            OwnerUserId: "enc_" + newOwnerId.ToString("N"),
            OwnerTeamId: null,
            AssignmentReason: "Enterprise territory handoff",
            ExpectedRowVersion: Convert.ToBase64String(lead.RowVersion),
            IdempotencyKey: "idem-assign-owner-01"
        );

        var firstResult = await handler.Handle(cmd1, CancellationToken.None);
        firstResult.IsSuccess.Should().BeTrue();
        firstResult.Value.IsReplay.Should().BeFalse();

        // Replay command with changed ExpectedRowVersion
        var replayResult = await handler.Handle(
            cmd1 with
            {
                ExpectedRowVersion = Convert.ToBase64String(new byte[] { 8, 8, 8, 8 }),
            },
            CancellationToken.None
        );
        replayResult.IsSuccess.Should().BeTrue();
        replayResult.Value.IsReplay.Should().BeTrue();
        replayResult.IsReplay().Should().BeTrue();
        await _idempotencyStore
            .Received(1)
            .UpdateReplayAsync(Arg.Any<Guid>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>());

        // Mutated payload with same key -> 409 Conflict
        var mutatedCmd = cmd1 with
        {
            OwnerUserId = "enc_" + Guid.NewGuid().ToString("N"),
        };
        var conflictResult = await handler.Handle(mutatedCmd, CancellationToken.None);
        conflictResult.IsFailure.Should().BeTrue();
        conflictResult.Error.Type.Should().Be(ErrorType.Conflict);
    }

    [Fact]
    public async Task UpdateAccountCommandHandler_PersistsIdempotencyReceipt_ReplaysIdenticalRequest_AndRejectsPayloadMismatch()
    {
        var accountRepo = Substitute.For<ICrmAccountPartyRefRepository>();
        var accountId = Guid.NewGuid();
        var partyId = Guid.NewGuid();
        var account = new CrmAccountPartyRef
        {
            Id = accountId,
            TenantId = _tenantId,
            PartyId = partyId,
            OwnerUserId = _userId,
            CommercialTierCode = "Standard",
            PreferredCurrencyCode = "EGP",
            RowVersion = [1, 2, 3, 4],
        };
        accountRepo
            .GetByIdWithTrackingAsync(accountId, Arg.Any<CancellationToken>())
            .Returns(account);

        var handler = new UpdateAccountCommandHandler(
            accountRepo,
            _unitOfWork,
            _visibilityPolicy,
            _currentUser,
            _idEncryption,
            _partyReadService,
            _idempotencyStore
        );

        var cmd1 = new UpdateAccountCommand(
            Id: "enc_" + accountId.ToString("N"),
            CommercialTierCode: "Enterprise",
            PreferredCurrencyCode: "EGP",
            CommercialNotes: "Strategic partner",
            OwnerUserId: "enc_" + _userId.ToString("N"),
            OwnerTeamId: null,
            ExpectedRowVersion: Convert.ToBase64String(account.RowVersion),
            IdempotencyKey: "idem-update-account-01"
        );

        var firstResult = await handler.Handle(cmd1, CancellationToken.None);
        firstResult.IsSuccess.Should().BeTrue();
        firstResult.IsReplay().Should().BeFalse();
        firstResult.Value.CommercialTierCode.Should().Be("Enterprise");

        // Replay command with changed ExpectedRowVersion
        var replayResult = await handler.Handle(
            cmd1 with
            {
                ExpectedRowVersion = Convert.ToBase64String(new byte[] { 7, 7, 7, 7 }),
            },
            CancellationToken.None
        );
        replayResult.IsSuccess.Should().BeTrue();
        replayResult.IsReplay().Should().BeTrue();
        replayResult.Value.CommercialTierCode.Should().Be("Enterprise");
        await _idempotencyStore
            .Received(1)
            .UpdateReplayAsync(Arg.Any<Guid>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>());

        // Mutated payload with same key -> 409 Conflict
        var mutatedCmd = cmd1 with
        {
            CommercialTierCode = "VIP",
        };
        var conflictResult = await handler.Handle(mutatedCmd, CancellationToken.None);
        conflictResult.IsFailure.Should().BeTrue();
        conflictResult.Error.Type.Should().Be(ErrorType.Conflict);
    }

    [Fact]
    public async Task UpdateContactCommandHandler_PersistsIdempotencyReceipt_ReplaysIdenticalRequest_AndRejectsPayloadMismatch()
    {
        var contactRepo = Substitute.For<ICrmContactPartyRefRepository>();
        var accountRepo = Substitute.For<ICrmAccountPartyRefRepository>();
        var contactId = Guid.NewGuid();
        var partyId = Guid.NewGuid();
        var contact = new CrmContactPartyRef
        {
            Id = contactId,
            TenantId = _tenantId,
            PersonPartyId = partyId,
            OwnerUserId = _userId,
            JobTitleSnapshot = "Coach",
            RowVersion = [1, 2, 3, 4],
        };
        contactRepo
            .GetByIdWithTrackingAsync(contactId, Arg.Any<CancellationToken>())
            .Returns(contact);

        var handler = new UpdateContactCommandHandler(
            contactRepo,
            accountRepo,
            _unitOfWork,
            _visibilityPolicy,
            _currentUser,
            _idEncryption,
            _partyReadService,
            _idempotencyStore
        );

        var cmd1 = new UpdateContactCommand(
            Id: "enc_" + contactId.ToString("N"),
            PrimaryAccountId: null,
            JobTitleSnapshot: "Club President",
            DepartmentName: "Executive Board",
            CommercialNotes: "Decision maker",
            OwnerUserId: "enc_" + _userId.ToString("N"),
            OwnerTeamId: null,
            ExpectedRowVersion: Convert.ToBase64String(contact.RowVersion),
            IdempotencyKey: "idem-update-contact-01"
        );

        var firstResult = await handler.Handle(cmd1, CancellationToken.None);
        firstResult.IsSuccess.Should().BeTrue();
        firstResult.IsReplay().Should().BeFalse();
        firstResult.Value.JobTitleSnapshot.Should().Be("Club President");

        // Replay command with changed ExpectedRowVersion
        var replayResult = await handler.Handle(
            cmd1 with
            {
                ExpectedRowVersion = Convert.ToBase64String(new byte[] { 6, 6, 6, 6 }),
            },
            CancellationToken.None
        );
        replayResult.IsSuccess.Should().BeTrue();
        replayResult.IsReplay().Should().BeTrue();
        replayResult.Value.JobTitleSnapshot.Should().Be("Club President");
        await _idempotencyStore
            .Received(1)
            .UpdateReplayAsync(Arg.Any<Guid>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>());

        // Mutated payload with same key -> 409 Conflict
        var mutatedCmd = cmd1 with
        {
            JobTitleSnapshot = "Sporting Director",
        };
        var conflictResult = await handler.Handle(mutatedCmd, CancellationToken.None);
        conflictResult.IsFailure.Should().BeTrue();
        conflictResult.Error.Type.Should().Be(ErrorType.Conflict);
    }

    [Fact]
    public async Task UpdateDefaultPipelineCommandHandler_PersistsIdempotencyReceipt_ReplaysIdenticalRequest_AndRejectsPayloadMismatch()
    {
        var pipelineRepo = Substitute.For<ICrmPipelineRepository>();
        var opportunityRepo = Substitute.For<ICrmOpportunityRepository>();
        var pipelineId = Guid.NewGuid();
        var pipeline = new CrmPipeline
        {
            Id = pipelineId,
            TenantId = _tenantId,
            Key = "default",
            NameEn = "Standard Commercial Pipeline",
            NameAr = "مسار الصفقات القياسي",
            Version = 1,
            Stages =
            [
                new()
                {
                    Id = Guid.NewGuid(),
                    TenantId = _tenantId,
                    PipelineId = pipelineId,
                    StageKey = DefaultStageKeys.Discovery,
                    SortOrder = 1,
                    LabelEn = "Discovery",
                    LabelAr = "الاستكشاف",
                },
                new()
                {
                    Id = Guid.NewGuid(),
                    TenantId = _tenantId,
                    PipelineId = pipelineId,
                    StageKey = DefaultStageKeys.Qualification,
                    SortOrder = 2,
                    LabelEn = "Qualification",
                    LabelAr = "التأهيل",
                },
                new()
                {
                    Id = Guid.NewGuid(),
                    TenantId = _tenantId,
                    PipelineId = pipelineId,
                    StageKey = DefaultStageKeys.SolutionFit,
                    SortOrder = 3,
                    LabelEn = "Solution Fit",
                    LabelAr = "ملاءمة الحل",
                },
                new()
                {
                    Id = Guid.NewGuid(),
                    TenantId = _tenantId,
                    PipelineId = pipelineId,
                    StageKey = DefaultStageKeys.Proposal,
                    SortOrder = 4,
                    LabelEn = "Proposal",
                    LabelAr = "تقديم العرض",
                },
                new()
                {
                    Id = Guid.NewGuid(),
                    TenantId = _tenantId,
                    PipelineId = pipelineId,
                    StageKey = DefaultStageKeys.Negotiation,
                    SortOrder = 5,
                    LabelEn = "Negotiation",
                    LabelAr = "التفاوض",
                },
            ],
        };
        pipelineRepo.GetDefaultPipelineAsync(Arg.Any<CancellationToken>()).Returns(pipeline);

        var handler = new UpdateDefaultPipelineCommandHandler(
            pipelineRepo,
            opportunityRepo,
            _unitOfWork,
            _currentUser,
            _idEncryption,
            _idempotencyStore
        );

        var stagesInput = new List<UpdatePipelineStageItemDto>
        {
            new(DefaultStageKeys.Discovery, 1, "Discovery Updated", "الاستكشاف", 10, null),
            new(DefaultStageKeys.Qualification, 2, "Qualification", "التأهيل", 25, null),
            new(DefaultStageKeys.SolutionFit, 3, "Solution Fit", "ملاءمة الحل", 50, null),
            new(DefaultStageKeys.Proposal, 4, "Proposal", "تقديم العرض", 75, null),
            new(DefaultStageKeys.Negotiation, 5, "Negotiation", "التفاوض", 90, null),
        };

        var cmd1 = new UpdateDefaultPipelineCommand(
            NameEn: "Enterprise Commercial Pipeline",
            NameAr: "مسار الصفقات المؤسسي",
            Stages: stagesInput,
            ExpectedRowVersion: Convert.ToBase64String(pipeline.RowVersion!),
            IdempotencyKey: "idem-update-pipeline-01"
        );

        var firstResult = await handler.Handle(cmd1, CancellationToken.None);
        firstResult.IsSuccess.Should().BeTrue();
        firstResult.IsReplay().Should().BeFalse();
        firstResult.Value.NameEn.Should().Be("Enterprise Commercial Pipeline");

        // Replay command with changed ExpectedRowVersion
        var replayResult = await handler.Handle(
            cmd1 with
            {
                ExpectedRowVersion = Convert.ToBase64String(new byte[] { 5, 5, 5, 5 }),
            },
            CancellationToken.None
        );
        replayResult.IsSuccess.Should().BeTrue();
        replayResult.IsReplay().Should().BeTrue();
        replayResult.Value.NameEn.Should().Be("Enterprise Commercial Pipeline");
        await _idempotencyStore
            .Received(1)
            .UpdateReplayAsync(Arg.Any<Guid>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>());

        // Mutated payload with same key -> 409 Conflict
        var mutatedCmd = cmd1 with
        {
            NameEn = "Mutated Pipeline Name",
        };
        var conflictResult = await handler.Handle(mutatedCmd, CancellationToken.None);
        conflictResult.IsFailure.Should().BeTrue();
        conflictResult.Error.Type.Should().Be(ErrorType.Conflict);
    }
}
