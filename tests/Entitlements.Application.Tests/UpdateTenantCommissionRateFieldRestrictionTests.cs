using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.Localization;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Connect.UpdateTenantCommissionRate;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using NSubstitute;
using TestCommon.Helpers;
using Xunit;

namespace Entitlements.Application.Tests;

/// <summary>
/// FLS write-path Tier 2: <see cref="UpdateTenantCommissionRateCommand"/>'s <c>Rate</c> is
/// nullable, and <c>null</c> is a genuine "clear the override" business state -- not merely
/// "omitted" -- so it implements <see cref="IBlanketRestrictedWrite"/> rather than the precise
/// per-property <see cref="IHasRestrictableFields"/> check -- see the command's own remarks.
///
/// Wires the real <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/> in front
/// of the real <see cref="UpdateTenantCommissionRateCommandHandler.Handle"/> (only
/// <see cref="IRestrictedFieldsResolver"/> and the handler's own repository/unit-of-work
/// dependencies are mocked), so a rejection here means the handler genuinely never ran and the
/// tenant's stored commission rate override genuinely never changed.
/// </summary>
public sealed class UpdateTenantCommissionRateFieldRestrictionTests
{
    private readonly ITenantStripeAccountRepository _accountRepo =
        Substitute.For<ITenantStripeAccountRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IEntitlementsUnitOfWork _unitOfWork =
        Substitute.For<IEntitlementsUnitOfWork>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly ITenantInfoResolver _tenantInfoResolver =
        Substitute.For<ITenantInfoResolver>();
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver =
        Substitute.For<IRestrictedFieldsResolver>();

    private readonly UpdateTenantCommissionRateCommandHandler _handler;
    private readonly FieldRestrictionEnforcementBehavior<
        UpdateTenantCommissionRateCommand,
        Result
    > _behavior;
    private readonly TenantStripeAccount _account;

    private static readonly Guid TenantId = Guid.NewGuid();
    private const string EncodedTenantId = "encrypted-tenant-id";
    private const decimal OriginalRate = 0.08m;

    public UpdateTenantCommissionRateFieldRestrictionTests()
    {
        _localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        _localizer[Arg.Any<string>(), Arg.Any<object>()].Returns(ci => ci.ArgAt<string>(0));

        _idEncryption.TryDecrypt(EncodedTenantId).Returns(TenantId);

        _account = new TenantStripeAccount
        {
            Id = Guid.NewGuid(),
            TenantId = TenantId,
            StripeAccountId = "acct_original",
            CommissionRate = OriginalRate,
        };
        _accountRepo.GetByTenantIdAsync(TenantId, Arg.Any<CancellationToken>()).Returns(_account);
        _accountRepo.GetByIdAsync(_account.Id, Arg.Any<CancellationToken>()).Returns(_account);
        _tenantInfoResolver
            .GetByIdAsync(TenantId, Arg.Any<CancellationToken>())
            .Returns(new TenantBasicInfo(TenantId, "Test Club", "TEST", IsInternal: false));

        _handler = new UpdateTenantCommissionRateCommandHandler(
            _accountRepo,
            _idEncryption,
            _unitOfWork,
            _localizer,
            _tenantInfoResolver,
            Substitute.For<ILogger<UpdateTenantCommissionRateCommandHandler>>()
        );

        _behavior = new FieldRestrictionEnforcementBehavior<
            UpdateTenantCommissionRateCommand,
            Result
        >(_restrictedFieldsResolver, _localizer);
    }

    private void SetRestrictedFields(string resource, params string[] fields)
    {
        var set = new HashSet<string>(fields, StringComparer.OrdinalIgnoreCase);
        _restrictedFieldsResolver
            .GetRestrictedFieldsAsync(resource, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(set));
    }

    private Task<Result> RunThroughBehavior(UpdateTenantCommissionRateCommand command) =>
        _behavior.Handle(
            command,
            () => _handler.Handle(command, CancellationToken.None),
            CancellationToken.None
        );

    [Fact]
    public void Command_ImplementsBlanketRestrictedWrite_ForStripeConnectResource()
    {
        var command = new UpdateTenantCommissionRateCommand(EncodedTenantId, 0.2m);

        command.Should().BeAssignableTo<IBlanketRestrictedWrite>();
        ((IBlanketRestrictedWrite)command).RestrictableResource.Should().Be("stripeconnect");
    }

    // (a) ANY field restricted on "stripeconnect", real Rate sent -> Forbidden, account unchanged,
    // no SaveChanges, no Update call.
    [Fact]
    public async Task Handle_AnyFieldRestrictedOnStripeConnect_RealRateSent_ReturnsForbidden_AndLeavesRateUnchanged()
    {
        SetRestrictedFields("stripeconnect", "SomeUnrelatedRestrictedField");

        var command = new UpdateTenantCommissionRateCommand(EncodedTenantId, 0.2m);

        var result = await RunThroughBehavior(command);

        var error = result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        error.Type.Should().Be(ErrorType.Forbidden);
        _account.CommissionRate.Should().Be(OriginalRate);
        _accountRepo.DidNotReceive().Update(Arg.Any<TenantStripeAccount>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // Restricted + Rate=null ("clear the override") -> STILL Forbidden. This is the exact scenario
    // IBlanketRestrictedWrite exists to cover: a precise per-property check would see null and
    // treat it as "not sent", letting a restricted admin silently clear a protective override.
    [Fact]
    public async Task Handle_AnyFieldRestrictedOnStripeConnect_RateClearedToNull_StillReturnsForbidden()
    {
        SetRestrictedFields("stripeconnect", "SomeUnrelatedRestrictedField");

        var command = new UpdateTenantCommissionRateCommand(EncodedTenantId, null);

        var result = await RunThroughBehavior(command);

        var error = result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        error.Type.Should().Be(ErrorType.Forbidden);
        _account.CommissionRate.Should().Be(OriginalRate);
        _accountRepo.DidNotReceive().Update(Arg.Any<TenantStripeAccount>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (b) nothing restricted on "stripeconnect" -> regression-safety passthrough, rate updates.
    [Fact]
    public async Task Handle_NothingRestrictedOnStripeConnect_UpdatesRate()
    {
        SetRestrictedFields("stripeconnect"); // nothing restricted

        var command = new UpdateTenantCommissionRateCommand(EncodedTenantId, 0.2m);

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _account.CommissionRate.Should().Be(0.2m);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (c) restriction configured on a DIFFERENT resource key -> unaffected passthrough.
    [Fact]
    public async Task Handle_RestrictionOnDifferentResource_DoesNotAffectStripeConnectWrite()
    {
        SetRestrictedFields("commissions", "Rate");
        SetRestrictedFields("stripeconnect"); // nothing restricted for this resource

        var command = new UpdateTenantCommissionRateCommand(EncodedTenantId, 0.2m);

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _account.CommissionRate.Should().Be(0.2m);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
