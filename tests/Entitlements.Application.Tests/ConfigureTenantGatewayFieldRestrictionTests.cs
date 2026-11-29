using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Enums;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Billing.ConfigureTenantGateway;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using NSubstitute;
using TestCommon.Helpers;

namespace Entitlements.Application.Tests;

/// <summary>
/// Proves the P0 write-path fix for <c>ConfigureTenantGatewayCommandHandler</c>
/// (<c>SCRIPE_FieldLevelSecurity_Write_Path_Finding.md</c> §10's highest-severity named target:
/// live payment-gateway secrets writable by a caller forbidden to read them back).
///
/// Exercises the REAL <see cref="ConfigureTenantGatewayCommandHandler"/> wrapped by the REAL
/// <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/> -- only
/// <see cref="IRestrictedFieldsResolver"/>, <see cref="ILocalizer"/>, and the handler's own
/// repository/unit-of-work/encryption dependencies are mocked. When a field is restricted, the
/// behavior must block <c>next()</c> before the handler ever runs, so the tracked
/// <see cref="TenantPaymentGateway"/> entity's encrypted value is never reassigned and
/// <see cref="ITenantPaymentGatewayRepository.Update"/> is never called -- the effect is asserted
/// directly, not just the returned error code, per the programme's own repeated lesson that a
/// guard is only proven by asserting the effect was NOT applied.
/// </summary>
public sealed class ConfigureTenantGatewayFieldRestrictionTests
{
    private const string Resource = "tenantpaymentgateways";

    private static ILocalizer BuildLocalizer()
    {
        var localizer = Substitute.For<ILocalizer>();
        localizer[Arg.Any<string>(), Arg.Any<object>()]
            .Returns("Field is restricted for this resource");
        return localizer;
    }

    private static IRestrictedFieldsResolver BuildResolver(params string[] restrictedFields)
    {
        var resolver = Substitute.For<IRestrictedFieldsResolver>();
        var set = new HashSet<string>(restrictedFields, StringComparer.OrdinalIgnoreCase);
        resolver
            .GetRestrictedFieldsAsync(Resource, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(set));
        return resolver;
    }

    private sealed class Fixture
    {
        public required TenantPaymentGateway ExistingConfig { get; init; }
        public required ITenantPaymentGatewayRepository Repository { get; init; }
        public required IIdEncryptionService Encryption { get; init; }
        public required ConfigureTenantGatewayCommandHandler Handler { get; init; }
    }

    private static Fixture BuildFixture(
        Guid tenantId,
        string originalApiKey,
        string originalSecretKey,
        string? originalWebhookSecret
    )
    {
        var existingConfig = new TenantPaymentGateway
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Gateway = PaymentGatewayType.PayPal,
            IsEnabled = true,
            IsDefault = true,
            IsVerified = true,
            EncryptedApiKey = originalApiKey,
            EncryptedSecretKey = originalSecretKey,
            EncryptedWebhookSecret = originalWebhookSecret,
            MerchantId = "original-merchant",
            DisplayLabel = "Original Label",
            IsTestMode = false,
        };

        var repository = Substitute.For<ITenantPaymentGatewayRepository>();
        repository
            .GetByTenantAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new List<TenantPaymentGateway> { existingConfig }));

        var encryption = Substitute.For<IIdEncryptionService>();
        encryption
            .EncryptString(Arg.Any<string>())
            .Returns(call => "encrypted:" + call.Arg<string>());

        var uow = Substitute.For<IEntitlementsUnitOfWork>();

        var handler = new ConfigureTenantGatewayCommandHandler(
            repository,
            uow,
            encryption,
            Substitute.For<ILogger<ConfigureTenantGatewayCommandHandler>>()
        );

        return new Fixture
        {
            ExistingConfig = existingConfig,
            Repository = repository,
            Encryption = encryption,
            Handler = handler,
        };
    }

    private static ConfigureTenantGatewayCommand BuildCommand(
        Guid tenantId,
        string apiKey,
        string secretKey,
        string? webhookSecret
    ) =>
        new(
            tenantId,
            PaymentGatewayType.PayPal,
            apiKey,
            secretKey,
            webhookSecret,
            MerchantId: "new-merchant",
            DisplayLabel: "New Label",
            IsTestMode: true
        );

    // ──────────────────────────────────────────────
    // (a) Field NOT restricted → update succeeds normally, unchanged behavior from today
    // ──────────────────────────────────────────────

    [Fact]
    public async Task Handle_NoFieldRestricted_UpdatesApiKeySuccessfully()
    {
        var tenantId = Guid.NewGuid();
        var fixture = BuildFixture(
            tenantId,
            originalApiKey: "encrypted:old-api-key",
            originalSecretKey: "encrypted:old-secret",
            originalWebhookSecret: "encrypted:old-webhook"
        );
        var resolver =
            BuildResolver( /* nothing restricted */
            );
        var behavior = new FieldRestrictionEnforcementBehavior<
            ConfigureTenantGatewayCommand,
            Result<Guid>
        >(resolver, BuildLocalizer());

        var command = BuildCommand(
            tenantId,
            apiKey: "new-real-api-key",
            secretKey: "new-real-secret",
            webhookSecret: "new-real-webhook"
        );

        var result = await behavior.Handle(
            command,
            () => fixture.Handler.Handle(command, CancellationToken.None),
            CancellationToken.None
        );

        result.ShouldBeSuccess();
        fixture
            .ExistingConfig.EncryptedApiKey.Should()
            .Be(
                "encrypted:new-real-api-key",
                "with nothing restricted, the write must go through exactly as before this fix"
            );
        fixture.Repository.Received(1).Update(fixture.ExistingConfig);
    }

    // ──────────────────────────────────────────────
    // (b) ApiKey restricted → Forbidden, persisted ApiKey unchanged
    // ──────────────────────────────────────────────

    [Fact]
    public async Task Handle_ApiKeyRestricted_ReturnsForbiddenAndLeavesPersistedApiKeyUnchanged()
    {
        var tenantId = Guid.NewGuid();
        const string originalApiKey = "encrypted:old-api-key";
        var fixture = BuildFixture(
            tenantId,
            originalApiKey: originalApiKey,
            originalSecretKey: "encrypted:old-secret",
            originalWebhookSecret: "encrypted:old-webhook"
        );
        var resolver = BuildResolver("ApiKey");
        var behavior = new FieldRestrictionEnforcementBehavior<
            ConfigureTenantGatewayCommand,
            Result<Guid>
        >(resolver, BuildLocalizer());

        var command = BuildCommand(
            tenantId,
            apiKey: "attacker-supplied-api-key",
            secretKey: "new-real-secret",
            webhookSecret: "new-real-webhook"
        );

        var result = await behavior.Handle(
            command,
            () => fixture.Handler.Handle(command, CancellationToken.None),
            CancellationToken.None
        );

        var error = result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        error.Type.Should().Be(ErrorType.Forbidden);

        fixture
            .ExistingConfig.EncryptedApiKey.Should()
            .Be(
                originalApiKey,
                "a caller forbidden to read ApiKey must not be able to overwrite it either -- the whole write is refused before the handler runs"
            );
        fixture.Repository.DidNotReceiveWithAnyArgs().Update(default!);
        fixture.Encryption.DidNotReceiveWithAnyArgs().EncryptString(default!);
    }

    // ──────────────────────────────────────────────
    // (c) SecretKey restricted, independently → Forbidden, persisted SecretKey unchanged
    // ──────────────────────────────────────────────

    [Fact]
    public async Task Handle_SecretKeyRestricted_ReturnsForbiddenAndLeavesPersistedSecretKeyUnchanged()
    {
        var tenantId = Guid.NewGuid();
        const string originalSecretKey = "encrypted:old-secret";
        var fixture = BuildFixture(
            tenantId,
            originalApiKey: "encrypted:old-api-key",
            originalSecretKey: originalSecretKey,
            originalWebhookSecret: "encrypted:old-webhook"
        );
        var resolver = BuildResolver("SecretKey");
        var behavior = new FieldRestrictionEnforcementBehavior<
            ConfigureTenantGatewayCommand,
            Result<Guid>
        >(resolver, BuildLocalizer());

        var command = BuildCommand(
            tenantId,
            apiKey: "new-real-api-key",
            secretKey: "attacker-supplied-secret-key",
            webhookSecret: "new-real-webhook"
        );

        var result = await behavior.Handle(
            command,
            () => fixture.Handler.Handle(command, CancellationToken.None),
            CancellationToken.None
        );

        var error = result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        error.Type.Should().Be(ErrorType.Forbidden);

        fixture
            .ExistingConfig.EncryptedSecretKey.Should()
            .Be(
                originalSecretKey,
                "a caller forbidden to read SecretKey must not be able to overwrite it either -- proven independently of the ApiKey guard"
            );
        fixture.Repository.DidNotReceiveWithAnyArgs().Update(default!);
    }

    // ──────────────────────────────────────────────
    // (c) WebhookSecret restricted, independently → Forbidden, persisted WebhookSecret unchanged
    // ──────────────────────────────────────────────

    [Fact]
    public async Task Handle_WebhookSecretRestricted_ReturnsForbiddenAndLeavesPersistedWebhookSecretUnchanged()
    {
        var tenantId = Guid.NewGuid();
        const string originalWebhookSecret = "encrypted:old-webhook";
        var fixture = BuildFixture(
            tenantId,
            originalApiKey: "encrypted:old-api-key",
            originalSecretKey: "encrypted:old-secret",
            originalWebhookSecret: originalWebhookSecret
        );
        var resolver = BuildResolver("WebhookSecret");
        var behavior = new FieldRestrictionEnforcementBehavior<
            ConfigureTenantGatewayCommand,
            Result<Guid>
        >(resolver, BuildLocalizer());

        var command = BuildCommand(
            tenantId,
            apiKey: "new-real-api-key",
            secretKey: "new-real-secret",
            webhookSecret: "attacker-supplied-webhook-secret"
        );

        var result = await behavior.Handle(
            command,
            () => fixture.Handler.Handle(command, CancellationToken.None),
            CancellationToken.None
        );

        var error = result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        error.Type.Should().Be(ErrorType.Forbidden);

        fixture
            .ExistingConfig.EncryptedWebhookSecret.Should()
            .Be(
                originalWebhookSecret,
                "a caller forbidden to read WebhookSecret must not be able to overwrite it either -- proven independently of the other two guards"
            );
        fixture.Repository.DidNotReceiveWithAnyArgs().Update(default!);
    }
}
