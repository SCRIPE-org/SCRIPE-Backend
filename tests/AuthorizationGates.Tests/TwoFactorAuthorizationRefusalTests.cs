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
    public async Task Disable2FA_ShouldRefuse_WhenCallerTargetsAnotherAdminWithoutManagePermission()
    {
        var admins = Substitute.For<IUserRepository>();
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
    public async Task Disable2FA_ShouldRefuse_WhenCallerTargetsAnotherAdminEvenWithManagePermission()
    {
        var admins = Substitute.For<IUserRepository>();
        var caller = FakeCurrentUser
            .Authenticated()
            .WithId(CallerId)
            .ForTenant(TenantB)
            .WithPermissions("admins.manage", "admins.update");

        var result = await BuildHandler(caller, admins)
            .Handle(new Disable2FACommand(TargetAdminId, "pw", "123456"), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
        await admins.DidNotReceiveWithAnyArgs().GetByIdTrackedIgnoreFiltersAsync(default, default);
        admins.DidNotReceiveWithAnyArgs().Update(default!);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(Identity.Application.Commands.User.ResetUserMfaCommandHandler),
        "delegated ResetAdminMfa refuses cross-tenant target without tenant scope access"
    )]
    public async Task ResetAdminMfa_ShouldRefuse_WhenTargetIsOutsideCallerDataScope()
    {
        var admins = Substitute.For<IUserRepository>();
        var enc = Substitute.For<IIdEncryptionService>();
        enc.TryDecrypt("enc-target").Returns(TargetAdminId);
        admins
            .GetWithRolesAsync(TargetAdminId, Arg.Any<CancellationToken>())
            .Returns(
                new global::Identity.Domain.Entities.User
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
        var scope = Substitute.For<IDataScopeService>();
        scope
            .GetAccessibleTenantIdsAsync("admins.update", Arg.Any<CancellationToken>())
            .Returns([TenantA]);
        var caller = FakeCurrentUser
            .Authenticated()
            .WithId(CallerId)
            .ForTenant(TenantA)
            .WithPermissions("admins.update");
        var emailSender = Substitute.For<IEmailSender>();
        emailSender.ForRole(Arg.Any<Core.Domain.Enums.EmailSenderRole>()).Returns(emailSender);

        var handler = new Identity.Application.Commands.User.ResetUserMfaCommandHandler(
            admins,
            enc,
            scope,
            Substitute.For<IAdminSecurityService>(),
            Substitute.For<IRefreshTokenRepository>(),
            Substitute.For<IAccountRevocationCache>(),
            Substitute.For<IAuditHubSubscriptionRegistry>(),
            _uow,
            _audit,
            emailSender,
            caller,
            _l,
            Microsoft
                .Extensions
                .Logging
                .Abstractions
                .NullLogger<Identity.Application.Commands.User.ResetUserMfaCommandHandler>
                .Instance
        );

        var result = await handler.Handle(
            new Identity.Application.Commands.User.ResetUserMfaCommand(
                "enc-target",
                "Audit reason"
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await admins.DidNotReceiveWithAnyArgs().GetByIdTrackedIgnoreFiltersAsync(default, default);
        admins.DidNotReceiveWithAnyArgs().Update(default!);
    }

    private Disable2FACommandHandler BuildHandler(ICurrentUser caller, IUserRepository admins) =>
        new(admins, _hasher, _tfa, _uow, _audit, _l, currentUser: caller, sudoService: _sudo);
}
