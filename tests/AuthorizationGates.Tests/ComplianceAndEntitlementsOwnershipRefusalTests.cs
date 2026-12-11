using AstraFlow.Assertions;
using Compliance.Application.Abstractions;
using Compliance.Application.Commands.DataInventory;
using Compliance.Application.Queries.Dsr;
using Compliance.Domain.Entities;
using Compliance.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Commissions.RetryCommissionInvoiceCharge;
using Entitlements.Application.Commands.Commissions.WaiveCommissionInvoice;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using NSubstitute;
using TestCommon.Authorization;

namespace AuthorizationGates.Tests;

/// <summary>
/// Refusal coverage for the null-tenant ownership guard split introduced across ~40 handlers to
/// close the bypass where <c>TenantId.HasValue && mismatch</c> silently passed any caller with no
/// ambient tenant claim at all -- platform context was being treated as "trusted" rather than
/// "unprivileged". Five handlers land here: two Compliance commands surface the refusal as
/// <c>Error.Forbidden</c> (countable via <see cref="AuthorizationRefusalAttribute"/>), two
/// Compliance queries and one Entitlements command surface it as <c>Error.NotFound</c> on purpose
/// (same reasoning as the sibling CustomFields case this mirrors -- a Forbidden response would
/// confirm a platform-owned or cross-tenant row exists), so those three get a plain <c>[Fact]</c>
/// with no attribute; the coverage gate counts them once the lead session records the matching
/// entry in <c>AuthorizationRefusalCoverageTests.ScopeOnlyDecisions</c>.
///
/// <para>
/// Every refusal here is paired with a positive control that grants the specific flag the handler
/// actually reads (<c>IsSuperAdmin</c> for the three Compliance handlers, <c>IsSystemProtectedAdmin</c>
/// for the Entitlements one) and drives the same call past the gate, so the refusal is attributable
/// to this guard rather than to some other failure mode the handler happens to hit first.
/// </para>
/// </summary>
public sealed class ComplianceAndEntitlementsOwnershipRefusalTests
{
    private static readonly Guid ItemId = Guid.NewGuid();
    private static readonly Guid DsrId = Guid.NewGuid();
    private static readonly Guid InvoiceId = Guid.NewGuid();

    // ── DeleteDataInventoryCommandHandler (Forbidden surface) ──────────────────────

    [Fact]
    [AuthorizationRefusal(
        typeof(DeleteDataInventoryCommandHandler),
        "IsSuperAdmin gates deleting a shared/global (TenantId == null) data-inventory row for a caller with no ambient tenant claim"
    )]
    public async Task DeleteDataInventory_ShouldRefuse_WhenCallerHasNoTenantClaimAndIsNotSuperAdmin()
    {
        var unitOfWork = Substitute.For<IComplianceUnitOfWork>();
        var repository = Substitute.For<IDataInventoryRepository>();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns((Guid?)null);
        currentUser.IsSuperAdmin.Returns(false);

        var item = new DataInventoryItem
        {
            Id = ItemId,
            TenantId = null,
            ModuleName = "Shared",
        };
        repository.GetByIdAsync(ItemId, Arg.Any<CancellationToken>()).Returns(item);

        var handler = new DeleteDataInventoryCommandHandler(unitOfWork, repository, currentUser);
        var result = await handler.Handle(
            new DeleteDataInventoryCommand(ItemId),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Forbidden");
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        repository.DidNotReceive().Delete(Arg.Any<DataInventoryItem>());
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DeleteDataInventory_ShouldReachPastTheGate_WhenCallerIsSuperAdmin()
    {
        var unitOfWork = Substitute.For<IComplianceUnitOfWork>();
        var repository = Substitute.For<IDataInventoryRepository>();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns((Guid?)null);
        currentUser.IsSuperAdmin.Returns(true);

        var item = new DataInventoryItem
        {
            Id = ItemId,
            TenantId = null,
            ModuleName = "Shared",
        };
        repository.GetByIdAsync(ItemId, Arg.Any<CancellationToken>()).Returns(item);

        var handler = new DeleteDataInventoryCommandHandler(unitOfWork, repository, currentUser);
        var result = await handler.Handle(
            new DeleteDataInventoryCommand(ItemId),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        repository.Received(1).Delete(item);
        await unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // ── UpdateDataInventoryCommandHandler (Forbidden surface) ───────────────────────

    [Fact]
    [AuthorizationRefusal(
        typeof(UpdateDataInventoryCommandHandler),
        "IsSuperAdmin gates updating a shared/global (TenantId == null) data-inventory row for a caller with no ambient tenant claim"
    )]
    public async Task UpdateDataInventory_ShouldRefuse_WhenCallerHasNoTenantClaimAndIsNotSuperAdmin()
    {
        var unitOfWork = Substitute.For<IComplianceUnitOfWork>();
        var repository = Substitute.For<IDataInventoryRepository>();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns((Guid?)null);
        currentUser.IsSuperAdmin.Returns(false);

        var item = new DataInventoryItem
        {
            Id = ItemId,
            TenantId = null,
            ModuleName = "Shared",
        };
        repository.GetByIdAsync(ItemId, Arg.Any<CancellationToken>()).Returns(item);

        var handler = new UpdateDataInventoryCommandHandler(unitOfWork, repository, currentUser);
        var result = await handler.Handle(BuildUpdateCommand(), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Forbidden");
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        item.ModuleName.Should().Be("Shared");
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpdateDataInventory_ShouldReachPastTheGate_WhenCallerIsSuperAdmin()
    {
        var unitOfWork = Substitute.For<IComplianceUnitOfWork>();
        var repository = Substitute.For<IDataInventoryRepository>();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns((Guid?)null);
        currentUser.IsSuperAdmin.Returns(true);

        var item = new DataInventoryItem
        {
            Id = ItemId,
            TenantId = null,
            ModuleName = "Shared",
        };
        repository.GetByIdAsync(ItemId, Arg.Any<CancellationToken>()).Returns(item);

        var handler = new UpdateDataInventoryCommandHandler(unitOfWork, repository, currentUser);
        var result = await handler.Handle(BuildUpdateCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        item.ModuleName.Should().Be("Identity");
        await unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    private static UpdateDataInventoryCommand BuildUpdateCommand() =>
        new(ItemId, "Identity", "User", "Email", "PII", null, true, true, "Consent");

    // ── GetDsrByIdQueryHandler (NotFound surface -- scope-only) ─────────────────────

    [Fact]
    public async Task GetDsrById_ShouldReturnNotFound_WhenCallerHasNoTenantClaimAndIsNotSuperAdmin()
    {
        var dsrRepo = Substitute.For<IDataSubjectRequestRepository>();
        var enc = Substitute.For<IIdEncryptionService>();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.IsSuperAdmin.Returns(false);

        var dsr = BuildDsr(tenantId: null);
        dsrRepo.GetWithHistoryAsync(DsrId, Arg.Any<CancellationToken>()).Returns(dsr);

        var handler = new GetDsrByIdQueryHandler(dsrRepo, enc, currentUser);
        // request.TenantId null mirrors ComplianceDsrController's `IsSuperAdmin ? null : TenantId`
        // collapse for a genuine platform-context (no ambient tenant) caller who is NOT super admin.
        var result = await handler.Handle(new GetDsrByIdQuery(DsrId, null), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.NotFound);
    }

    [Fact]
    public async Task GetDsrById_ShouldReachPastTheGate_WhenCallerIsSuperAdmin()
    {
        var dsrRepo = Substitute.For<IDataSubjectRequestRepository>();
        var enc = Substitute.For<IIdEncryptionService>();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.IsSuperAdmin.Returns(true);
        enc.Encrypt(Arg.Any<Guid>()).Returns(ci => "enc-" + ci.Arg<Guid>());

        var dsr = BuildDsr(tenantId: null);
        dsrRepo.GetWithHistoryAsync(DsrId, Arg.Any<CancellationToken>()).Returns(dsr);

        var handler = new GetDsrByIdQueryHandler(dsrRepo, enc, currentUser);
        var result = await handler.Handle(new GetDsrByIdQuery(DsrId, null), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Id.Should().Be("enc-" + DsrId);
    }

    [Fact]
    public async Task GetDsrById_ShouldReturnNotFound_WhenCallerIsTenantScopedSuperAdminRequestingNullTenantScope()
    {
        var dsrRepo = Substitute.For<IDataSubjectRequestRepository>();
        var enc = Substitute.For<IIdEncryptionService>();
        var tenantASuperAdmin = FakeCurrentUser.SuperAdmin().ForTenant(Guid.NewGuid());
        var dsr = BuildDsr(tenantId: Guid.NewGuid());
        dsrRepo.GetWithHistoryAsync(DsrId, Arg.Any<CancellationToken>()).Returns(dsr);

        var handler = new GetDsrByIdQueryHandler(dsrRepo, enc, tenantASuperAdmin);
        var result = await handler.Handle(new GetDsrByIdQuery(DsrId, null), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.NotFound);
    }

    // ── GetDsrExportDownloadQueryHandler (NotFound surface -- scope-only) ──────────

    [Fact]
    public async Task GetDsrExportDownload_ShouldReturnNotFound_WhenCallerHasNoTenantClaimAndIsNotSuperAdmin()
    {
        var dsrRepo = Substitute.For<IDataSubjectRequestRepository>();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.IsSuperAdmin.Returns(false);

        var dsr = BuildDsr(tenantId: null);
        dsrRepo.GetByIdAsync(DsrId, Arg.Any<CancellationToken>()).Returns(dsr);

        var handler = new GetDsrExportDownloadQueryHandler(dsrRepo, currentUser);
        var result = await handler.Handle(
            new GetDsrExportDownloadQuery(DsrId, null),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.NotFound);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(GetDsrExportDownloadQueryHandler),
        "compliance_dsr.view permission or verified self-service DSR subject ownership gates DSR export download"
    )]
    public async Task GetDsrExportDownload_ShouldRefuse_WhenCallerIsNeitherDsrAdminNorVerifiedOwner()
    {
        var tenantId = Guid.NewGuid();
        var subjectId = Guid.NewGuid();
        var otherUserId = Guid.NewGuid();

        var dsrRepo = Substitute.For<IDataSubjectRequestRepository>();
        var dsr = BuildDsr(tenantId: tenantId);
        dsr.SubjectId = subjectId;
        dsr.ExportDataJson = "{\"exported\":true}";
        dsrRepo.GetByIdAsync(DsrId, Arg.Any<CancellationToken>()).Returns(dsr);

        var otherUser = FakeCurrentUser
            .Authenticated()
            .WithId(otherUserId)
            .ForTenant(tenantId);

        var handler = new GetDsrExportDownloadQueryHandler(dsrRepo, otherUser);
        var result = await handler.Handle(
            new GetDsrExportDownloadQuery(DsrId, tenantId),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
    }

    [Fact]
    public async Task GetDsrExportDownload_ShouldReachPastTheGate_WhenCallerIsSuperAdmin()
    {
        var dsrRepo = Substitute.For<IDataSubjectRequestRepository>();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.IsAuthenticated.Returns(true);
        currentUser.IsSuperAdmin.Returns(true);
        currentUser.HasPermission("compliance_dsr.view").Returns(true);

        var dsr = BuildDsr(tenantId: null);
        dsr.ExportDataJson = "{\"exported\":true}";
        dsrRepo.GetByIdAsync(DsrId, Arg.Any<CancellationToken>()).Returns(dsr);

        var handler = new GetDsrExportDownloadQueryHandler(dsrRepo, currentUser);
        var result = await handler.Handle(
            new GetDsrExportDownloadQuery(DsrId, null),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.ContentType.Should().Be("application/json");
    }

    [Fact]
    public async Task GetDsrExportDownload_ShouldReturnNotFound_WhenCallerIsTenantScopedSuperAdminRequestingNullTenantScope()
    {
        var dsrRepo = Substitute.For<IDataSubjectRequestRepository>();
        var tenantASuperAdmin = FakeCurrentUser.SuperAdmin().ForTenant(Guid.NewGuid());
        var dsr = BuildDsr(tenantId: Guid.NewGuid());
        dsr.ExportDataJson = "{\"exported\":true}";
        dsrRepo.GetByIdAsync(DsrId, Arg.Any<CancellationToken>()).Returns(dsr);

        var handler = new GetDsrExportDownloadQueryHandler(dsrRepo, tenantASuperAdmin);
        var result = await handler.Handle(
            new GetDsrExportDownloadQuery(DsrId, null),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.NotFound);
    }

    private static DataSubjectRequest BuildDsr(Guid? tenantId) =>
        new()
        {
            Id = DsrId,
            TenantId = tenantId,
            SubjectType = Compliance.Domain.Enums.SubjectType.User,
            SubjectEmail = "subject@example.test",
            RequestType = Compliance.Domain.Enums.DsrRequestType.Export,
            Status = Compliance.Domain.Enums.DsrStatus.Pending,
            Deadline = DateTime.UtcNow.AddDays(20),
            CreatedAt = DateTime.UtcNow.AddDays(-10),
        };

    // ── RetryCommissionInvoiceChargeCommandHandler (NotFound surface -- scope-only) ─

    [Fact]
    public async Task RetryCommissionInvoiceCharge_ShouldReturnNotFound_WhenCallerHasNoTenantClaimAndIsNotSystemProtectedAdmin()
    {
        var invoices = Substitute.For<ICommissionInvoiceRepository>();
        var attempts = Substitute.For<ICommissionChargeAttemptRepository>();
        var unitOfWork = Substitute.For<IEntitlementsUnitOfWork>();
        var clock = Substitute.For<IDateTimeProvider>();
        var currentUser = Substitute.For<ICurrentUser>();
        var idEncryption = Substitute.For<IIdEncryptionService>();

        currentUser.TenantId.Returns((Guid?)null);
        currentUser.IsSystemProtectedAdmin.Returns(false);
        idEncryption.TryDecrypt("enc-invoice").Returns(InvoiceId);

        var invoice = new CommissionInvoice
        {
            Id = InvoiceId,
            TenantId = Guid.NewGuid(),
            Status = CommissionInvoiceStatus.Pending,
        };
        invoices.GetForSystemChargeAsync(InvoiceId, Arg.Any<CancellationToken>()).Returns(invoice);

        var handler = new RetryCommissionInvoiceChargeCommandHandler(
            invoices,
            attempts,
            unitOfWork,
            clock,
            currentUser,
            idEncryption
        );
        var result = await handler.Handle(
            new RetryCommissionInvoiceChargeCommand("enc-invoice"),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Invoice.NotFound");
        result.Error.Type.Should().Be(ErrorType.NotFound);
        invoices.DidNotReceive().Update(Arg.Any<CommissionInvoice>());
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RetryCommissionInvoiceCharge_ShouldReachPastTheGate_WhenCallerIsSystemProtectedAdmin()
    {
        var invoices = Substitute.For<ICommissionInvoiceRepository>();
        var attempts = Substitute.For<ICommissionChargeAttemptRepository>();
        var unitOfWork = Substitute.For<IEntitlementsUnitOfWork>();
        var clock = Substitute.For<IDateTimeProvider>();
        var currentUser = Substitute.For<ICurrentUser>();
        var idEncryption = Substitute.For<IIdEncryptionService>();

        currentUser.TenantId.Returns((Guid?)null);
        currentUser.IsSystemProtectedAdmin.Returns(true);
        idEncryption.TryDecrypt("enc-invoice").Returns(InvoiceId);
        clock.UtcNow.Returns(new DateTime(2026, 8, 27, 0, 0, 0, DateTimeKind.Utc));

        var invoice = new CommissionInvoice
        {
            Id = InvoiceId,
            TenantId = Guid.NewGuid(),
            Status = CommissionInvoiceStatus.Pending,
            AutoChargeAttempts = 0,
        };
        invoices.GetForSystemChargeAsync(InvoiceId, Arg.Any<CancellationToken>()).Returns(invoice);
        attempts
            .GetLatestAsync(InvoiceId, Arg.Any<CancellationToken>())
            .Returns((CommissionChargeAttempt?)null);

        var handler = new RetryCommissionInvoiceChargeCommandHandler(
            invoices,
            attempts,
            unitOfWork,
            clock,
            currentUser,
            idEncryption
        );
        var result = await handler.Handle(
            new RetryCommissionInvoiceChargeCommand("enc-invoice"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        invoice.Status.Should().Be(CommissionInvoiceStatus.Pending);
        invoices.Received(1).Update(invoice);
        await unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // ── WaiveCommissionInvoiceCommandHandler (Forbidden surface) ────────────────────

    [Fact]
    [AuthorizationRefusal(
        typeof(WaiveCommissionInvoiceCommandHandler),
        "IsAdmin and commissions.waive permission gate waiving commission invoices and cross-tenant RLS elevation"
    )]
    public async Task WaiveCommissionInvoice_ShouldRefuse_WhenAuthenticatedCallerIsNotAdminOrLacksWaivePermission()
    {
        var invoices = Substitute.For<ICommissionInvoiceRepository>();
        var ledgerRepo = Substitute.For<ICommissionLedgerRepository>();
        var unitOfWork = Substitute.For<IEntitlementsUnitOfWork>();
        var idEncryption = Substitute.For<IIdEncryptionService>();
        var rlsElevation = Substitute.For<IRlsElevationScope>();

        idEncryption.TryDecrypt("enc-invoice").Returns(InvoiceId);

        var callerWithoutPermission = Substitute.For<ICurrentUser>();
        callerWithoutPermission.IsAuthenticated.Returns(true);
        callerWithoutPermission.IsAdmin.Returns(true);
        callerWithoutPermission.HasPermission("commissions.waive").Returns(false);

        var handler = new WaiveCommissionInvoiceCommandHandler(
            invoices,
            ledgerRepo,
            unitOfWork,
            idEncryption,
            callerWithoutPermission,
            rlsElevation
        );
        var result = await handler.Handle(
            new WaiveCommissionInvoiceCommand("enc-invoice", "goodwill waiver"),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Invoice.Forbidden");
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        rlsElevation.DidNotReceive().Begin(Arg.Any<RlsElevationReason>(), Arg.Any<string>());
        await invoices.DidNotReceive().GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        invoices.DidNotReceive().Update(Arg.Any<CommissionInvoice>());
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task WaiveCommissionInvoice_ShouldReachPastTheGate_WhenCallerIsAuthorizedPlatformAdmin()
    {
        var invoices = Substitute.For<ICommissionInvoiceRepository>();
        var ledgerRepo = Substitute.For<ICommissionLedgerRepository>();
        var unitOfWork = Substitute.For<IEntitlementsUnitOfWork>();
        var idEncryption = Substitute.For<IIdEncryptionService>();
        var rlsElevation = Substitute.For<IRlsElevationScope>();

        idEncryption.TryDecrypt("enc-invoice").Returns(InvoiceId);

        var platformAdmin = Substitute.For<ICurrentUser>();
        platformAdmin.IsAuthenticated.Returns(true);
        platformAdmin.IsAdmin.Returns(true);
        platformAdmin.ClaimTenantId.Returns((Guid?)null);
        platformAdmin.HasPermission("commissions.waive").Returns(true);

        var invoice = new CommissionInvoice
        {
            Id = InvoiceId,
            TenantId = Guid.NewGuid(),
            Status = CommissionInvoiceStatus.Pending,
        };
        invoices.GetByIdAsync(InvoiceId, Arg.Any<CancellationToken>()).Returns(invoice);
        ledgerRepo
            .GetByInvoiceAsync(InvoiceId, Arg.Any<CancellationToken>())
            .Returns(Array.Empty<CommissionLedgerEntry>());

        var handler = new WaiveCommissionInvoiceCommandHandler(
            invoices,
            ledgerRepo,
            unitOfWork,
            idEncryption,
            platformAdmin,
            rlsElevation
        );
        var result = await handler.Handle(
            new WaiveCommissionInvoiceCommand("enc-invoice", "goodwill waiver"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        invoice.Status.Should().Be(CommissionInvoiceStatus.Waived);
        rlsElevation
            .Received(1)
            .Begin(
                RlsElevationReason.PlatformCrossTenant,
                "WaiveCommissionInvoiceCommandHandler.Handle"
            );
        invoices.Received(1).Update(invoice);
        await unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
