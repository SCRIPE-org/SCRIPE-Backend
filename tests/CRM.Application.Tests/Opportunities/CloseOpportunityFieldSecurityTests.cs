using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.Localization;
using CRM.Application.Abstractions;
using CRM.Application.Commands.Opportunities;
using CRM.Application.DTOs.Opportunities;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;
using NSubstitute;
using TestCommon.Helpers;
using Xunit;

namespace CRM.Application.Tests.Opportunities;

/// <summary>
/// Covers read visibility, write FLS default omission semantics, and live/replay return DTO
/// masking across <see cref="CloseOpportunityCommandHandler"/>.
/// </summary>
public sealed class CloseOpportunityFieldSecurityTests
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
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();

    public CloseOpportunityFieldSecurityTests()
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
        _localizer[Arg.Any<string>(), Arg.Any<object>()].Returns("Field access restricted");
        SetCanView(true);
    }

    private void RestrictOpportunityFields(params string[] fields) =>
        _restrictedFields
            .GetRestrictedFieldsAsync("crm.opportunities", Arg.Any<CancellationToken>())
            .Returns(_ =>
                Task.FromResult(new HashSet<string>(fields, StringComparer.OrdinalIgnoreCase))
            );

    private void SetCanView(bool canView) =>
        _visibilityPolicy
            .CanViewRecordAsync(
                Arg.Any<ICrmScopedRecord>(),
                _tenantId,
                _userId,
                Arg.Any<IReadOnlyList<Guid>>(),
                Arg.Any<DateTime>(),
                CrmGrantEntityType.Opportunity,
                Arg.Any<CancellationToken>()
            )
            .Returns(canView);

    [Fact]
    public async Task CloseOpportunity_WhenDealKindRestricted_PreservesExistingExpansionWhenOmitted_AndRefusesExplicitNewBusiness()
    {
        RestrictOpportunityFields("dealKind", "approvalEvidenceRef");
        var oppId = Guid.NewGuid();
        var opp = new CrmOpportunity
        {
            Id = oppId,
            TenantId = _tenantId,
            CanonicalContactId = Guid.NewGuid(),
            Title = "Club Expansion Deal",
            StageKey = "default.negotiation",
            StageLabelEnSnapshot = "Negotiation",
            Status = OpportunityStatus.Open,
            DealKind = DealKind.Expansion,
            EstimatedAmount = 120_000m,
        };

        var oppRepo = Substitute.For<ICrmOpportunityRepository>();
        oppRepo.GetByIdWithTrackingAsync(oppId, Arg.Any<CancellationToken>()).Returns(opp);

        var handler = new CloseOpportunityCommandHandler(
            oppRepo,
            _unitOfWork,
            Substitute.For<ICrmIdempotencyStore>(),
            _currentUser,
            _visibilityPolicy,
            _idEncryption,
            _restrictedFields
        );

        var behavior = new FieldRestrictionEnforcementBehavior<
            CloseOpportunityCommand,
            Result<CrmOpportunityDto>
        >(_restrictedFields, _localizer);

        // 1. Explicit DealKind (including enum default 0 = NewBusiness and Expansion = 1) must be refused
        //    both in FieldRestrictionEnforcementBehavior and direct handler invocation.
        foreach (var explicitDealKind in new[] { DealKind.NewBusiness, DealKind.Renewal })
        {
            var explicitCmd = new CloseOpportunityCommand(
                OpportunityId: oppId.ToString("D"),
                Outcome: OpportunityStatus.Won,
                DealKind: explicitDealKind,
                CloseNotes: "Attempting restricted dealKind overwrite",
                IdempotencyKey: Guid.NewGuid().ToString("N")
            );
            var next = Substitute.For<RequestHandlerDelegate<Result<CrmOpportunityDto>>>();
            (await behavior.Handle(explicitCmd, next, CancellationToken.None)).ShouldBeFailure(
                ErrorCodes.FieldRestricted
            );
            await next.DidNotReceive()();

            var directRefusal = await handler.Handle(explicitCmd, CancellationToken.None);
            directRefusal.ShouldBeFailure(ErrorCodes.FieldRestricted);
            directRefusal.Error.Message.Should().Contain("crm.opportunities");
            directRefusal.Error.Message.Should().NotContain("dealKind");
        }

        // 2. Explicit ApprovalEvidenceRef on CloseWon must also be refused directly under FLS
        var evidenceRefused = await handler.Handle(
            new CloseOpportunityCommand(
                OpportunityId: oppId.ToString("D"),
                Outcome: OpportunityStatus.Won,
                CloseNotes: "Signed contract",
                ApprovalEvidenceRef: "DOC-SECRET-1",
                IdempotencyKey: Guid.NewGuid().ToString("N")
            ),
            CancellationToken.None
        );
        evidenceRefused.ShouldBeFailure(ErrorCodes.FieldRestricted);

        // 3. Omitted DealKind (null) on CloseWon must pass FLS and preserve existing Expansion DealKind
        var omittedCmd = new CloseOpportunityCommand(
            OpportunityId: oppId.ToString("D"),
            Outcome: OpportunityStatus.Won,
            DealKind: null,
            CloseNotes: "Signed contract",
            IdempotencyKey: Guid.NewGuid().ToString("N")
        );
        var allowed = await behavior.Handle(
            omittedCmd,
            () => handler.Handle(omittedCmd, CancellationToken.None),
            CancellationToken.None
        );
        allowed.IsSuccess.Should().BeTrue();
        allowed.Value.Status.Should().Be(OpportunityStatus.Won);
        allowed.Value.DealKind.Should().Be(DealKind.Expansion);
        opp.DealKind.Should().Be(DealKind.Expansion);
    }

    [Fact]
    public async Task CloseOpportunity_LiveAndReplay_EnforceVisibilityReadGate_AndMaskRestrictedReturnDto()
    {
        var oppId = Guid.NewGuid();
        var opp = new CrmOpportunity
        {
            Id = oppId,
            TenantId = _tenantId,
            CanonicalContactId = Guid.NewGuid(),
            Title = "Executive Suite Deal",
            StageKey = "default.negotiation",
            StageLabelEnSnapshot = "Negotiation",
            Status = OpportunityStatus.Open,
            EstimatedAmount = 250_000m,
            CloseNotes = "Private executive close notes",
            ApprovalEvidenceRef = "EV-PRIVATE-99",
            ExitChecklistJson = "{\"discountPercent\":15}",
        };

        var oppRepo = Substitute.For<ICrmOpportunityRepository>();
        oppRepo.GetByIdWithTrackingAsync(oppId, Arg.Any<CancellationToken>()).Returns(opp);
        oppRepo.GetByIdAsync(oppId, Arg.Any<CancellationToken>()).Returns(opp);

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

        var handler = new CloseOpportunityCommandHandler(
            oppRepo,
            _unitOfWork,
            idempotencyStore,
            _currentUser,
            _visibilityPolicy,
            _idEncryption,
            _restrictedFields
        );

        var cmd = new CloseOpportunityCommand(
            OpportunityId: oppId.ToString("D"),
            Outcome: OpportunityStatus.Lost,
            LossReasonCode: "pricing",
            IdempotencyKey: Guid.NewGuid().ToString("N")
        );

        SetCanView(false);
        (await handler.Handle(cmd, CancellationToken.None)).ShouldBeFailure("NotFound");
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());

        SetCanView(true);
        RestrictOpportunityFields(
            "estimatedAmount",
            "closeNotes",
            "approvalEvidenceRef",
            "discountPercent"
        );

        var live = await handler.Handle(cmd, CancellationToken.None);
        live.IsSuccess.Should().BeTrue();
        live.Value.IsReplay.Should().BeFalse();
        live.Value.EstimatedAmount.Should().BeNull();
        live.Value.CloseNotes.Should().BeNull();
        live.Value.ApprovalEvidenceRef.Should().BeNull();
        live.Value.DiscountPercent.Should().BeNull();
        live.Value.MaskedFieldKeys.Should()
            .Contain(["estimatedAmount", "closeNotes", "approvalEvidenceRef", "discountPercent"]);

        storedReceipt.Should().NotBeNull();
        var replay = await handler.Handle(cmd, CancellationToken.None);
        replay.IsSuccess.Should().BeTrue();
        replay.Value.IsReplay.Should().BeTrue();
        replay.Value.EstimatedAmount.Should().BeNull();
        replay.Value.CloseNotes.Should().BeNull();
        replay.Value.ApprovalEvidenceRef.Should().BeNull();
        replay.Value.DiscountPercent.Should().BeNull();
        replay
            .Value.MaskedFieldKeys.Should()
            .Contain(["estimatedAmount", "closeNotes", "approvalEvidenceRef", "discountPercent"]);

        // Replay also denies access cleanly when visibility is revoked after creation
        SetCanView(false);
        (await handler.Handle(cmd, CancellationToken.None)).ShouldBeFailure("NotFound");
    }
}
