using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Tenant;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using NSubstitute;

namespace Identity.Application.Tests.Security;

/// <summary>
/// Regression tests verifying that impersonated administrator sessions cannot publish, discard,
/// reset, roll back, or mutate tenant or global system branding/customization settings or Safe Mode.
/// Every guarded handler must fail closed with <see cref="ErrorCodes.ImpersonationWriteForbidden"/>
/// before loading entities, decrypting target identifiers, or persisting state.
/// </summary>
public sealed class BrandingImpersonationContainmentTests
{
    private static readonly Guid AdminId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid TenantId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");

    private static ICurrentUser CreateImpersonatingCaller(Guid? tenantId, bool isSystemAdmin)
    {
        var caller = Substitute.For<ICurrentUser>();
        caller.IsAuthenticated.Returns(true);
        caller.IsAdmin.Returns(true);
        caller.IsImpersonating.Returns(true);
        caller.Id.Returns(AdminId);
        caller.TenantId.Returns(tenantId);
        caller.EffectiveTenantId.Returns(tenantId);
        caller.ContextTenantId.Returns((Guid?)null);
        caller.IsSystemProtectedAdmin.Returns(isSystemAdmin);
        caller.HasPermission(Arg.Any<string>()).Returns(true);
        caller.CanAccessTenant(Arg.Any<Guid>()).Returns(true);
        return caller;
    }

    private static ILocalizer CreateLocalizer()
    {
        var loc = Substitute.For<ILocalizer>();
        loc[Arg.Any<string>()].Returns(ci => ci.ArgAt<string>(0));
        loc[Arg.Any<string>(), Arg.Any<object[]>()].Returns(ci => ci.ArgAt<string>(0));
        return loc;
    }

    private static void AssertImpersonationForbidden(Result result)
    {
        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        result.Error.Code.Should().Be(ErrorCodes.ImpersonationWriteForbidden);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task PublishTenantBranding_WhenImpersonating_Returns403WithoutMutating(
        bool isTenantScoped
    )
    {
        var tenantRepo = Substitute.For<ITenantRepository>();
        var customRepo = Substitute.For<ICustomizationRepository>();
        var uow = Substitute.For<IIdentityUnitOfWork>();
        var caller = CreateImpersonatingCaller(
            isTenantScoped ? TenantId : null,
            isSystemAdmin: !isTenantScoped
        );

        var result = await new PublishTenantBrandingCommandHandler(
            tenantRepo,
            customRepo,
            uow,
            caller,
            CreateLocalizer()
        ).Handle(new PublishTenantBrandingCommand(ExpectedVersion: 1), CancellationToken.None);

        AssertImpersonationForbidden(result);
        await tenantRepo.DidNotReceiveWithAnyArgs().GetByIdAsync(default, null!, default);
        await customRepo.DidNotReceive().GetSystemSettingsAsync(Arg.Any<CancellationToken>());
        await customRepo
            .DidNotReceive()
            .AddAuditLogAsync(Arg.Any<SettingsAuditLog>(), Arg.Any<CancellationToken>());
        await uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task DiscardDraftBranding_WhenImpersonating_Returns403WithoutMutating(
        bool isTenantScoped
    )
    {
        var tenantRepo = Substitute.For<ITenantRepository>();
        var customRepo = Substitute.For<ICustomizationRepository>();
        var uow = Substitute.For<IIdentityUnitOfWork>();
        var caller = CreateImpersonatingCaller(
            isTenantScoped ? TenantId : null,
            isSystemAdmin: !isTenantScoped
        );

        var result = await new DiscardDraftBrandingCommandHandler(
            tenantRepo,
            customRepo,
            uow,
            caller,
            CreateLocalizer()
        ).Handle(new DiscardDraftBrandingCommand(), CancellationToken.None);

        AssertImpersonationForbidden(result);
        await tenantRepo.DidNotReceiveWithAnyArgs().GetByIdAsync(default, null!, default);
        await customRepo.DidNotReceive().GetSystemSettingsAsync(Arg.Any<CancellationToken>());
        await customRepo
            .DidNotReceive()
            .AddAuditLogAsync(Arg.Any<SettingsAuditLog>(), Arg.Any<CancellationToken>());
        await uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RollbackTenantSettings_WhenImpersonating_Returns403WithoutMutating(
        bool isTenantScoped
    )
    {
        var tenantRepo = Substitute.For<ITenantRepository>();
        var customRepo = Substitute.For<ICustomizationRepository>();
        var uow = Substitute.For<IIdentityUnitOfWork>();
        var caller = CreateImpersonatingCaller(
            isTenantScoped ? TenantId : null,
            isSystemAdmin: !isTenantScoped
        );

        var result = await new RollbackTenantSettingsCommandHandler(
            tenantRepo,
            customRepo,
            uow,
            caller,
            CreateLocalizer()
        ).Handle(new RollbackTenantSettingsCommand(TargetVersion: 1), CancellationToken.None);

        AssertImpersonationForbidden(result);
        await tenantRepo.DidNotReceiveWithAnyArgs().GetByIdAsync(default, null!, default);
        await customRepo
            .DidNotReceive()
            .GetAuditLogByVersionAsync(
                Arg.Any<Guid>(),
                Arg.Any<int>(),
                Arg.Any<CancellationToken>()
            );
        await uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task UpdateCurrentTenantSettings_WhenImpersonating_Returns403WithoutMutating(
        bool isTenantScoped
    )
    {
        var tenantRepo = Substitute.For<ITenantRepository>();
        var customRepo = Substitute.For<ICustomizationRepository>();
        var uow = Substitute.For<IIdentityUnitOfWork>();
        var caller = CreateImpersonatingCaller(
            isTenantScoped ? TenantId : null,
            isSystemAdmin: !isTenantScoped
        );

        var result = await new UpdateCurrentTenantSettingsCommandHandler(
            tenantRepo,
            customRepo,
            caller,
            uow,
            CreateLocalizer()
        ).Handle(
            new UpdateCurrentTenantSettingsCommand(CompanyName: "Impersonated Club"),
            CancellationToken.None
        );

        AssertImpersonationForbidden(result);
        await tenantRepo
            .DidNotReceive()
            .GetByIdWithSettingsAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await customRepo.DidNotReceive().GetSystemSettingsAsync(Arg.Any<CancellationToken>());
        await customRepo
            .DidNotReceive()
            .UpsertSystemSettingsAsync(Arg.Any<SystemSettings>(), Arg.Any<CancellationToken>());
        await uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ResetBrandingToDefault_WhenImpersonating_Returns403WithoutMutating(
        bool isTenantScoped
    )
    {
        var tenantRepo = Substitute.For<ITenantRepository>();
        var customRepo = Substitute.For<ICustomizationRepository>();
        var themeRepo = Substitute.For<ILoginThemeRepository>();
        var uow = Substitute.For<IIdentityUnitOfWork>();
        var caller = CreateImpersonatingCaller(
            isTenantScoped ? TenantId : null,
            isSystemAdmin: !isTenantScoped
        );

        var result = await new ResetBrandingToDefaultCommandHandler(
            tenantRepo,
            customRepo,
            themeRepo,
            uow,
            caller,
            CreateLocalizer()
        ).Handle(new ResetBrandingToDefaultCommand(ResetType.Published), CancellationToken.None);

        AssertImpersonationForbidden(result);
        await tenantRepo.DidNotReceiveWithAnyArgs().GetByIdAsync(default, null!, default);
        await customRepo.DidNotReceive().GetSystemSettingsAsync(Arg.Any<CancellationToken>());
        await themeRepo
            .DidNotReceive()
            .GetBySlugAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
        await uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ToggleSafeMode_WhenImpersonating_Returns403BeforeDecryptOrMutate()
    {
        var tenantRepo = Substitute.For<ITenantRepository>();
        var customRepo = Substitute.For<ICustomizationRepository>();
        var idEncryption = Substitute.For<IIdEncryptionService>();
        var uow = Substitute.For<IIdentityUnitOfWork>();
        var caller = CreateImpersonatingCaller(tenantId: null, isSystemAdmin: true);

        var result = await new ToggleSafeModeCommandHandler(
            tenantRepo,
            customRepo,
            idEncryption,
            uow,
            caller,
            CreateLocalizer()
        ).Handle(new ToggleSafeModeCommand("enc-tenant-id", Enable: true), CancellationToken.None);

        AssertImpersonationForbidden(result);
        idEncryption.DidNotReceive().TryDecrypt(Arg.Any<string>());
        await tenantRepo
            .DidNotReceive()
            .GetByIdWithSettingsAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await customRepo
            .DidNotReceive()
            .AddAuditLogAsync(Arg.Any<SettingsAuditLog>(), Arg.Any<CancellationToken>());
        await uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpdateSystemSettings_WhenImpersonating_Returns403WithoutMutating()
    {
        var customRepo = Substitute.For<ICustomizationRepository>();
        var uow = Substitute.For<IIdentityUnitOfWork>();
        var caller = CreateImpersonatingCaller(tenantId: null, isSystemAdmin: true);

        var result = await new UpdateSystemSettingsCommandHandler(customRepo, uow, caller).Handle(
            new UpdateSystemSettingsCommand(DefaultCompanyName: "Impersonated Platform"),
            CancellationToken.None
        );

        AssertImpersonationForbidden(result);
        await customRepo.DidNotReceive().GetSystemSettingsAsync(Arg.Any<CancellationToken>());
        await customRepo
            .DidNotReceive()
            .UpsertSystemSettingsAsync(Arg.Any<SystemSettings>(), Arg.Any<CancellationToken>());
        await uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
