using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Localization;
using CustomFields.Application.Abstractions;
using CustomFields.Application.Commands;
using CustomFields.Application.DTOs;
using CustomFields.Application.Queries;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;
using NSubstitute;
using TestCommon.Authorization;

namespace AuthorizationGates.Tests;

public sealed class CustomFieldsKeyManagementRefusalTests
{
    private static readonly Guid TenantA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid TenantB = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");

    private readonly PassthroughLocalizer _l = new();
    private readonly FakeIdEncryptionService _enc = new();
    private readonly ITenantInfoResolver _tenants = Substitute.For<ITenantInfoResolver>();
    private readonly IKeyManagementProvider _keyProvider = Substitute.For<IKeyManagementProvider>();

    public CustomFieldsKeyManagementRefusalTests()
    {
        _tenants
            .GetByCodeAsync("tenant-b", Arg.Any<CancellationToken>())
            .Returns(new TenantBasicInfo(TenantB, "Tenant B", "tenant-b"));
        _keyProvider.GetKeyCatalog().Returns(new Dictionary<int, string>());
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(GetPlatformKeyringStatusQueryHandler),
        "only a Super Admin may view the platform keyring status"
    )]
    public async Task GetPlatformKeyringStatus_ShouldRefuse_WhenCallerIsNotSuperAdmin()
    {
        var caller = FakeCurrentUser.Authenticated().ForTenant(TenantA);
        var handler = new GetPlatformKeyringStatusQueryHandler(_keyProvider, caller, _l);

        var result = await handler.Handle(
            new GetPlatformKeyringStatusQuery(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
    }

    [Fact]
    public async Task GetPlatformKeyringStatus_ShouldSucceed_ForASuperAdmin()
    {
        var caller = FakeCurrentUser.SuperAdmin();
        var handler = new GetPlatformKeyringStatusQueryHandler(_keyProvider, caller, _l);

        var result = await handler.Handle(
            new GetPlatformKeyringStatusQuery(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(InitializeTenantEncryptionKeyCommandHandler),
        "only a Super Admin may initialize another tenant's encryption key"
    )]
    public async Task InitializeKey_ShouldRefuse_WhenCallerIsNotSuperAdmin()
    {
        var caller = FakeCurrentUser.Authenticated().ForTenant(TenantA);
        var handler = new InitializeTenantEncryptionKeyCommandHandler(
            Substitute.For<ITenantEncryptionKeyRepository>(),
            Substitute.For<IFieldEncryptionService>(),
            _keyProvider,
            _tenants,
            caller,
            _enc,
            Substitute.For<ICustomFieldsUnitOfWork>(),
            _l
        );

        var result = await handler.Handle(
            new InitializeTenantEncryptionKeyCommand("tenant-b"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
    }

    [Fact]
    public async Task InitializeKey_ShouldReachPastTheGate_ForASuperAdmin()
    {
        var caller = FakeCurrentUser.SuperAdmin().ForTenant(TenantA);
        var handler = new InitializeTenantEncryptionKeyCommandHandler(
            Substitute.For<ITenantEncryptionKeyRepository>(),
            Substitute.For<IFieldEncryptionService>(),
            _keyProvider,
            _tenants,
            caller,
            _enc,
            Substitute.For<ICustomFieldsUnitOfWork>(),
            _l
        );

        var result = await handler.Handle(
            new InitializeTenantEncryptionKeyCommand("tenant-b"),
            CancellationToken.None
        );

        result.Error.Code.Should().NotBe(ErrorCodes.Forbidden);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(RotateTenantEncryptionKeyCommandHandler),
        "only a Super Admin may rotate another tenant's encryption key"
    )]
    public async Task RotateKey_ShouldRefuse_WhenCallerIsNotSuperAdmin()
    {
        var caller = FakeCurrentUser.Authenticated().ForTenant(TenantA);
        var handler = new RotateTenantEncryptionKeyCommandHandler(
            Substitute.For<ITenantEncryptionKeyRepository>(),
            Substitute.For<IMigrationSessionRepository>(),
            Substitute.For<IFieldEncryptionService>(),
            _keyProvider,
            _tenants,
            caller,
            _enc,
            Substitute.For<ICustomFieldsUnitOfWork>(),
            _l
        );

        var result = await handler.Handle(
            new RotateTenantEncryptionKeyCommand("tenant-b"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
    }

    [Fact]
    public async Task RotateKey_ShouldReachPastTheGate_ForASuperAdmin()
    {
        var caller = FakeCurrentUser.SuperAdmin().ForTenant(TenantA);
        var handler = new RotateTenantEncryptionKeyCommandHandler(
            Substitute.For<ITenantEncryptionKeyRepository>(),
            Substitute.For<IMigrationSessionRepository>(),
            Substitute.For<IFieldEncryptionService>(),
            _keyProvider,
            _tenants,
            caller,
            _enc,
            Substitute.For<ICustomFieldsUnitOfWork>(),
            _l
        );

        var result = await handler.Handle(
            new RotateTenantEncryptionKeyCommand("tenant-b"),
            CancellationToken.None
        );

        result.Error.Code.Should().NotBe(ErrorCodes.Forbidden);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(RevokeTenantEncryptionKeyCommandHandler),
        "only a Super Admin may revoke another tenant's encryption key"
    )]
    public async Task RevokeKey_ShouldRefuse_WhenCallerIsNotSuperAdmin()
    {
        var caller = FakeCurrentUser.Authenticated().ForTenant(TenantA);
        var handler = new RevokeTenantEncryptionKeyCommandHandler(
            Substitute.For<ITenantEncryptionKeyRepository>(),
            _tenants,
            caller,
            Substitute.For<ICustomFieldsUnitOfWork>(),
            _l
        );

        var result = await handler.Handle(
            new RevokeTenantEncryptionKeyCommand("tenant-b"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
    }

    [Fact]
    public async Task RevokeKey_ShouldReachPastTheGate_ForASuperAdmin()
    {
        var caller = FakeCurrentUser.SuperAdmin().ForTenant(TenantA);
        var handler = new RevokeTenantEncryptionKeyCommandHandler(
            Substitute.For<ITenantEncryptionKeyRepository>(),
            _tenants,
            caller,
            Substitute.For<ICustomFieldsUnitOfWork>(),
            _l
        );

        var result = await handler.Handle(
            new RevokeTenantEncryptionKeyCommand("tenant-b"),
            CancellationToken.None
        );

        result.Error.Code.Should().NotBe(ErrorCodes.Forbidden);
    }
}
