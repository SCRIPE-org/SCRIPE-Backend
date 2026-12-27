using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Commissions.WaiveCommissionInvoice;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using NSubstitute;
using Xunit;

namespace Entitlements.Application.Tests;

/// <summary>
/// Verifies M-5 authorization and RLS elevation boundaries on
/// <see cref="WaiveCommissionInvoiceCommandHandler"/>: only verified platform users
/// (ClaimTenantId == null) holding <c>commissions.waive</c> may open a
/// <see cref="RlsElevationReason.PlatformCrossTenant"/> scope.
/// </summary>
public sealed class WaiveCommissionInvoiceRlsAuthorizationTests
{
    private readonly ICommissionInvoiceRepository _invoiceRepo =
        Substitute.For<ICommissionInvoiceRepository>();
    private readonly ICommissionLedgerRepository _ledgerRepo =
        Substitute.For<ICommissionLedgerRepository>();
    private readonly IEntitlementsUnitOfWork _unitOfWork =
        Substitute.For<IEntitlementsUnitOfWork>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();

    [Fact]
    public async Task Handle_ShouldReturnForbiddenWithoutElevation_WhenCallerLacksPermission()
    {
        var invoiceId = Guid.NewGuid();
        _idEncryption.TryDecrypt("enc-inv").Returns(invoiceId);

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.IsAuthenticated.Returns(true);
        currentUser.IsOperationalUser.Returns(true);
        currentUser.ClaimTenantId.Returns((Guid?)null);
        currentUser.HasPermission("commissions.waive").Returns(false);

        var elevation = Substitute.For<IRlsElevationScope>();
        var handler = new WaiveCommissionInvoiceCommandHandler(
            _invoiceRepo,
            _ledgerRepo,
            _unitOfWork,
            _idEncryption,
            currentUser,
            elevation
        );

        var result = await handler.Handle(
            new WaiveCommissionInvoiceCommand("enc-inv", "goodwill"),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        elevation.DidNotReceiveWithAnyArgs().Begin(default, default!);
        await _invoiceRepo.DidNotReceiveWithAnyArgs().GetByIdAsync(default, default);
    }

    [Fact]
    public async Task Handle_ShouldNotOpenPlatformCrossTenantElevation_ForTenantScopedUser()
    {
        var invoiceId = Guid.NewGuid();
        _idEncryption.TryDecrypt("enc-inv").Returns(invoiceId);

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.IsAuthenticated.Returns(true);
        currentUser.IsOperationalUser.Returns(true);
        currentUser.ClaimTenantId.Returns(Guid.NewGuid());
        currentUser.HasPermission("commissions.waive").Returns(true);

        var elevation = Substitute.For<IRlsElevationScope>();
        var handler = new WaiveCommissionInvoiceCommandHandler(
            _invoiceRepo,
            _ledgerRepo,
            _unitOfWork,
            _idEncryption,
            currentUser,
            elevation
        );

        var result = await handler.Handle(
            new WaiveCommissionInvoiceCommand("enc-inv", "goodwill"),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.NotFound);
        elevation.DidNotReceiveWithAnyArgs().Begin(default, default!);
    }

    [Fact]
    public async Task Handle_ShouldOpenAndDisposePlatformCrossTenantElevation_ForAuthorizedPlatformUser()
    {
        var invoiceId = Guid.NewGuid();
        _idEncryption.TryDecrypt("enc-inv").Returns(invoiceId);
        _invoiceRepo
            .GetByIdAsync(invoiceId, Arg.Any<CancellationToken>())
            .Returns(
                new CommissionInvoice
                {
                    Id = invoiceId,
                    TenantId = Guid.NewGuid(),
                    Status = CommissionInvoiceStatus.Pending,
                }
            );
        _ledgerRepo
            .GetByInvoiceAsync(invoiceId, Arg.Any<CancellationToken>())
            .Returns(Array.Empty<CommissionLedgerEntry>());

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.IsAuthenticated.Returns(true);
        currentUser.IsOperationalUser.Returns(true);
        currentUser.ClaimTenantId.Returns((Guid?)null);
        currentUser.HasPermission("commissions.waive").Returns(true);

        var elevation = Substitute.For<IRlsElevationScope>();
        var handle = Substitute.For<IDisposable>();
        elevation.Begin(RlsElevationReason.PlatformCrossTenant, Arg.Any<string>()).Returns(handle);

        var handler = new WaiveCommissionInvoiceCommandHandler(
            _invoiceRepo,
            _ledgerRepo,
            _unitOfWork,
            _idEncryption,
            currentUser,
            elevation
        );

        var result = await handler.Handle(
            new WaiveCommissionInvoiceCommand("enc-inv", "goodwill"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        elevation
            .Received(1)
            .Begin(
                RlsElevationReason.PlatformCrossTenant,
                "WaiveCommissionInvoiceCommandHandler.Handle"
            );
        handle.Received(1).Dispose();
    }
}
