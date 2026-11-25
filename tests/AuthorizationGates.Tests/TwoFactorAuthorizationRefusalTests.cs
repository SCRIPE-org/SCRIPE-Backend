using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Auth;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using NSubstitute;
using TestCommon.Authorization;

namespace AuthorizationGates.Tests;

/// <summary>
/// Refusal coverage for <see cref="Disable2FACommandHandler"/> covering non-self permission checks
/// (<c>admins.manage</c>) and cross-tenant delegation isolation (<c>HasPermissionForTenant</c>).
/// </summary>
public sealed class TwoFactorAuthorizationRefusalTests
{
    private static readonly Guid TenantA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid TenantB = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
    private static readonly Guid CallerId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid TargetAdminId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private readonly PassthroughLocalizer _l = new();
    private readonly IPasswordHasher _hasher = Substitute.For<IPasswordHasher>();
    private readonly ITfaService _tfa = Substitute.For<ITfaService>();
    private readonly IIdentityUnitOfWork _uow = Substitute.For<IIdentityUnitOfWork>();
    private readonly IAuditService _audit = Substitute.For<IAuditService>();
    private readonly ISudoService _sudo = Substitute.For<ISudoService>();

    [Fact]
    [AuthorizationRefusal(
        typeof(Disable2FACommandHandler),
        "disabling another admin's 2FA without admins.manage is refused with Forbidden before repository access"
    )]
    public async Task Disable2FA_ShouldRefuse_WhenCallerTargetsAnotherAdminWithoutManagePermission()
    {
        var admins = Substitute.For<IAdminRepository>();
        var caller = FakeCurrentUser
            .Authenticated()
            .WithId(CallerId)
            .ForTenant(TenantA)
            .WithPermissions("admins.view", "admins.update");

        var result = await BuildHandler(caller, admins)
            .Handle(new Disable2FACommand(TargetAdminId, "pw", "123456"), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
        result.Error.Message.Should().Be("auth.forbidden");
        await admins.DidNotReceiveWithAnyArgs().GetWithRolesAsync(default, default);
        await admins.DidNotReceiveWithAnyArgs().GetByIdTrackedIgnoreFiltersAsync(default, default);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(Disable2FACommandHandler),
        "disabling 2FA for an admin in another tenant without HasPermissionForTenant is refused and masked as NotFound"
    )]
    public async Task Disable2FA_ShouldRefuse_WhenDelegatedCallerLacksTenantPermissionForTargetAdmin()
    {
        var admins = Substitute.For<IAdminRepository>();
        admins
            .GetWithRolesAsync(TargetAdminId, Arg.Any<CancellationToken>())
            .Returns(
                new Admin
                {
                    Id = TargetAdminId,
                    TenantId = TenantB,
                    Username = "target",
                    Email = "target@tenantb.test",
                    IsActive = true,
                    IsAccountActivated = true,
                    IsTwoFactorEnabled = true,
                }
            );

        // Has admins.manage in TenantA, NOT in TenantB — must fail closed without touching tracked state.
        var caller = FakeCurrentUser
            .Authenticated()
            .WithId(CallerId)
            .ForTenant(TenantA)
            .WithPermissions("admins.manage");

        var result = await BuildHandler(caller, admins)
            .Handle(new Disable2FACommand(TargetAdminId, "pw", "123456"), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await admins.DidNotReceiveWithAnyArgs().GetByIdTrackedIgnoreFiltersAsync(default, default);
        admins.DidNotReceiveWithAnyArgs().Update(default!);
    }

    [Fact]
    public async Task Disable2FA_ShouldReachPastAuthorizationGate_WhenCallerHoldsTenantPermission()
    {
        var admins = Substitute.For<IAdminRepository>();
        var target = new Admin
        {
            Id = TargetAdminId,
            TenantId = TenantB,
            Username = "target",
            Email = "target@tenantb.test",
            PasswordHash = "stored-hash",
            IsActive = true,
            IsAccountActivated = true,
            IsTwoFactorEnabled = true,
        };
        admins.GetWithRolesAsync(TargetAdminId, Arg.Any<CancellationToken>()).Returns(target);
        admins.GetByIdTrackedIgnoreFiltersAsync(TargetAdminId, Arg.Any<CancellationToken>()).Returns(target);
        _hasher.Verify("wrong-pw", "stored-hash").Returns(false);
        _sudo
            .ValidateCurrentSessionElevationAsync(CallerId, null, Arg.Any<CancellationToken>())
            .Returns(
                new SudoValidationOutcome(
                    false,
                    "Identity.SudoRequired",
                    "Fresh Sudo elevation is required.",
                    null,
                    null
                )
            );

        var caller = FakeCurrentUser
            .Authenticated()
            .WithId(CallerId)
            .ForTenant(TenantB)
            .WithPermissions("admins.manage");

        var result = await BuildHandler(caller, admins)
            .Handle(new Disable2FACommand(TargetAdminId, "wrong-pw", "123456"), CancellationToken.None);

        await admins.Received(1).GetByIdTrackedIgnoreFiltersAsync(TargetAdminId, Arg.Any<CancellationToken>());
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("Identity.SudoRequired");
    }

    private Disable2FACommandHandler BuildHandler(ICurrentUser caller, IAdminRepository admins) =>
        new(admins, _hasher, _tfa, _uow, _audit, _l, currentUser: caller, sudoService: _sudo);
}
