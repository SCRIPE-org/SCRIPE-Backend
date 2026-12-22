using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Domain.Enums;
using Identity.Application.Abstractions;
using Identity.Application.Behaviors;
using Identity.Application.Queries.Account;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using NSubstitute;

namespace Identity.Application.Tests.Account;

/// <summary>
/// Unit tests verifying Account Plan adaptation and pure read-query isolation when optional rows are absent.
/// </summary>
public sealed class SovereignAccountPlanAndPurityTests
{
    private readonly SovereignAccountTestContext _ctx = new();

    /// <summary>
    /// Verifies Account Plan adapts cleanly for platform sovereign administrators without persisting state.
    /// </summary>
    [Fact]
    public async Task GetAccountPlan_ShouldAdaptBetweenPlatformSovereignAndTenantAdmin()
    {
        var adminId = Guid.NewGuid();
        _ctx.CurrentUser.Id.Returns(adminId);

        var platformAdmin = new global::Identity.Domain.Entities.User
        {
            Id = adminId,
            TenantId = null,
            IsSuperAdmin = true,
            Username = "superadmin",
            Email = "root@scripe.org",
            PasswordHash = "hash",
        };

        _ctx.AdminRepo.GetWithRolesAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(platformAdmin);
        _ctx.SovereignRepo.GetSecurityProfileReadOnlyAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(
                new UserSecurityProfile
                {
                    Id = Guid.NewGuid(),
                    AdminId = adminId,
                    SupportVerificationPin = "991-204",
                }
            );
        _ctx.SovereignRepo.GetResourceUsageCountsAsync(
                adminId,
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new TenantResourceUsageCounts(4, 6, 3, 2));

        var handler = new GetAccountPlanQueryHandler(
            _ctx.CurrentUser,
            _ctx.AdminRepo,
            _ctx.SovereignRepo,
            _ctx.Mapper,
            _ctx.Localizer
        );

        var result = await handler.Handle(new GetAccountPlanQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.True(result.Value.IsPlatformSovereign);
        Assert.Equal("Platform Sovereign Control Plane", result.Value.EditionDisplayName);
        Assert.Null(result.Value.SupportVerificationPin);
        Assert.Contains(result.Value.Quotas, q =>
            q.QuotaCode == "Identity.Admins.MaxPerTenant" && q.IsUnlimited
        );
        await _ctx.UnitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Verifies Account read queries remain purely side-effect-free when optional preference/profile rows are absent.
    /// </summary>
    [Fact]
    public async Task AccountReadQueries_ShouldPerformZeroWrites_AndReturnSafeDefaultsWhenRowsAbsent()
    {
        var adminId = Guid.NewGuid();
        _ctx.CurrentUser.Id.Returns(adminId);
        var admin = new global::Identity.Domain.Entities.User
        {
            Id = adminId,
            Username = "ops",
            Email = "ops@scripe.org",
            PasswordHash = "h",
        };
        _ctx.AdminRepo.GetByIdAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);
        _ctx.AdminRepo.GetWithRolesAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);
        _ctx.SovereignRepo.GetPreferenceReadOnlyAsync(adminId, Arg.Any<CancellationToken>())
            .Returns((UserPreference?)null);
        _ctx.SovereignRepo.GetSecurityProfileReadOnlyAsync(adminId, Arg.Any<CancellationToken>())
            .Returns((UserSecurityProfile?)null);

        var prefHandler = new GetAccountPreferencesQueryHandler(
            _ctx.CurrentUser,
            _ctx.SovereignRepo,
            _ctx.Localizer
        );
        var secHandler = new GetAccountSecurityQueryHandler(
            _ctx.CurrentUser,
            _ctx.AdminRepo,
            _ctx.PasskeyRepo,
            _ctx.SovereignRepo,
            new SovereignAccountSecurityEvaluator(_ctx.SovereignRepo),
            _ctx.SudoService,
            _ctx.IdEncryption,
            _ctx.Localizer
        );

        var prefResult = await prefHandler.Handle(
            new GetAccountPreferencesQuery(),
            CancellationToken.None
        );
        var secResult = await secHandler.Handle(
            new GetAccountSecurityQuery(),
            CancellationToken.None
        );

        Assert.True(prefResult.IsSuccess);
        Assert.Null(prefResult.Value.RowVersion);
        Assert.Equal("top-right", prefResult.Value.ToastPosition);
        Assert.True(secResult.IsSuccess);
        Assert.Null(secResult.Value.RowVersion);
        await _ctx
            .SovereignRepo.DidNotReceive()
            .GetOrCreatePreferenceAsync(
                Arg.Any<Guid>(),
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>()
            );
        await _ctx
            .SovereignRepo.DidNotReceive()
            .GetOrCreateSecurityProfileAsync(
                Arg.Any<Guid>(),
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>()
            );
        await _ctx.UnitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
