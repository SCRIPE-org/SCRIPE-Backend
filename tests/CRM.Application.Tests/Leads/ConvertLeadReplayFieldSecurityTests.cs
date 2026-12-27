using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using Core.Application.Common;
using CRM.Application.Abstractions;
using CRM.Application.Commands.Leads;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;
using NSubstitute;
using TestCommon.Helpers;
using Xunit;

namespace CRM.Application.Tests.Leads;

/// <summary>
/// Verifies idempotent replay of <see cref="ConvertLeadToOpportunityCommandHandler"/> resolves
/// separate FLS restrictions for <c>crm.leads</c> and <c>crm.opportunities</c> and enforces
/// record visibility before replaying converted snapshots.
/// </summary>
public sealed class ConvertLeadReplayFieldSecurityTests
{
    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _userId = Guid.NewGuid();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly ICRMUnitOfWork _unitOfWork = Substitute.For<ICRMUnitOfWork>();
    private readonly ICrmRecordVisibilityPolicy _visibilityPolicy =
        Substitute.For<ICrmRecordVisibilityPolicy>();
    private readonly IRestrictedFieldsResolver _restrictedFields =
        Substitute.For<IRestrictedFieldsResolver>();

    public ConvertLeadReplayFieldSecurityTests()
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
            .Returns(_ => Task.FromResult(new HashSet<string>(StringComparer.OrdinalIgnoreCase)));
        SetLeadVisibility(true);
    }

    private void Restrict(string resource, params string[] fields) =>
        _restrictedFields
            .GetRestrictedFieldsAsync(resource, Arg.Any<CancellationToken>())
            .Returns(_ =>
                Task.FromResult(new HashSet<string>(fields, StringComparer.OrdinalIgnoreCase))
            );

    private void SetLeadVisibility(bool canView) =>
        _visibilityPolicy
            .CanViewRecordAsync(
                Arg.Any<ICrmScopedRecord>(),
                _tenantId,
                _userId,
                Arg.Any<IReadOnlyList<Guid>>(),
                Arg.Any<DateTime>(),
                CrmGrantEntityType.Lead,
                Arg.Any<CancellationToken>()
            )
            .Returns(canView);

    [Fact]
    public async Task ConvertLeadToOpportunity_Replay_MasksLeadAndOpportunityViaSeparateResourcePolicies()
    {
        var leadId = Guid.NewGuid();
        var pipelineId = Guid.NewGuid();
        var canonicalContactId = Guid.NewGuid();
        var lead = new CrmLead
        {
            Id = leadId,
            TenantId = _tenantId,
            Title = "Enterprise Stadium Deal",
            Email = "vip@club.example",
            Status = LeadStatus.Qualified,
            OrganizationContactId = canonicalContactId,
            VerifiedContactId = canonicalContactId,
            PipelineId = pipelineId,
        };

        var leadRepo = Substitute.For<ICrmLeadRepository>();
        leadRepo.GetByIdWithTrackingAsync(leadId, Arg.Any<CancellationToken>()).Returns(lead);
        leadRepo.GetByIdAsync(leadId, Arg.Any<CancellationToken>()).Returns(lead);

        CrmOpportunity? persistedOpp = null;
        var oppRepo = Substitute.For<ICrmOpportunityRepository>();
        oppRepo.AddAsync(
            Arg.Do<CrmOpportunity>(o => persistedOpp = o),
            Arg.Any<CancellationToken>()
        );
        oppRepo
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult(persistedOpp));

        var pipeline = new CrmPipeline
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
                    StageKey = "default.qualification",
                    LabelEn = "Qualification",
                    SortOrder = 2,
                    StatusCategory = "open",
                },
            ],
        };
        var pipelineRepo = Substitute.For<ICrmPipelineRepository>();
        pipelineRepo.EnsureDefaultPipelineAsync(Arg.Any<CancellationToken>()).Returns(pipeline);

        CrmIdempotencyReceipt? storedReceipt = null;
        var idempotencyStore = Substitute.For<ICrmIdempotencyStore>();
        idempotencyStore.AddReceipt(Arg.Do<CrmIdempotencyReceipt>(r => storedReceipt = r));
        idempotencyStore
            .GetReceiptAsync(
                Arg.Any<Guid>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(_ => Task.FromResult(storedReceipt));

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

        var command = new ConvertLeadToOpportunityCommand(
            LeadId: leadId.ToString("D"),
            OpportunityTitle: "Enterprise Stadium Deal",
            EstimatedAmount: 350_000m,
            TargetStageKey: "default.qualification",
            IdempotencyKey: Guid.NewGuid().ToString("N")
        );

        var initial = await handler.Handle(command, CancellationToken.None);
        initial.IsSuccess.Should().BeTrue();
        persistedOpp.Should().NotBeNull();
        storedReceipt.Should().NotBeNull();

        persistedOpp!.ApprovalEvidenceRef = "EV-CONVERT-7";
        persistedOpp.CloseNotes = "Confidential margin notes";
        persistedOpp.ExitChecklistJson = "{\"discountPercent\":12}";

        // Phase 1: crm.leads unrestricted, crm.opportunities restricted (proves opp does not inherit crm.leads empty set)
        Restrict("crm.opportunities", "estimatedAmount", "approvalEvidenceRef", "discountPercent");
        var oppMaskedReplay = await handler.Handle(command, CancellationToken.None);
        oppMaskedReplay.IsSuccess.Should().BeTrue();
        oppMaskedReplay.Value.Lead.IsReplay.Should().BeTrue();
        oppMaskedReplay.Value.Lead.Email.Should().Be("vip@club.example");
        oppMaskedReplay.Value.Opportunity.IsReplay.Should().BeTrue();
        oppMaskedReplay.Value.Opportunity.EstimatedAmount.Should().BeNull();
        oppMaskedReplay.Value.Opportunity.ApprovalEvidenceRef.Should().BeNull();
        oppMaskedReplay.Value.Opportunity.DiscountPercent.Should().BeNull();
        oppMaskedReplay.Value.Opportunity.CloseNotes.Should().Be("Confidential margin notes");
        oppMaskedReplay
            .Value.Opportunity.MaskedFieldKeys.Should()
            .Contain(["estimatedAmount", "approvalEvidenceRef", "discountPercent"]);

        // Phase 2: crm.leads restricts email independently without touching crm.opportunities CloseNotes
        Restrict("crm.leads", "email");
        var splitMaskedReplay = await handler.Handle(command, CancellationToken.None);
        splitMaskedReplay.IsSuccess.Should().BeTrue();
        splitMaskedReplay.Value.Lead.Email.Should().BeNull();
        splitMaskedReplay.Value.Lead.SubmissionEmail.Should().BeNull();
        splitMaskedReplay.Value.Lead.MaskedFieldKeys.Should().Contain("submissionEmail");
        splitMaskedReplay.Value.Opportunity.EstimatedAmount.Should().BeNull();
        splitMaskedReplay.Value.Opportunity.CloseNotes.Should().Be("Confidential margin notes");

        // Phase 3: hidden lead prevents replay disclosure
        SetLeadVisibility(false);
        (await handler.Handle(command, CancellationToken.None)).ShouldBeFailure("NotFound");
    }
}
