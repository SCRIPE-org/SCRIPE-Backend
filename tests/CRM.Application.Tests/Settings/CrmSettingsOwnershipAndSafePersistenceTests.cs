using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Localization;
using Core.Infrastructure.Database;
using CRM.Application.Commands.Settings;
using CRM.Application.Queries.Settings;
using CRM.Domain.Entities;
using CRM.Domain.Interfaces;
using CRM.Infrastructure.Persistence;
using CRM.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using NSubstitute;

namespace CRM.Application.Tests.Settings;

/// <summary>
/// Workspace-scope settings ownership, impersonation write-guard, and zero-write GET hydration tests (SCRIPE-826).
/// </summary>
public sealed class CrmSettingsOwnershipAndSafePersistenceTests
{
    private sealed class SaveChangesCounterInterceptor : SaveChangesInterceptor
    {
        public int SaveChangesCallCount { get; private set; }

        public override InterceptionResult<int> SavingChanges(
            DbContextEventData eventData,
            InterceptionResult<int> result
        )
        {
            SaveChangesCallCount++;
            return base.SavingChanges(eventData, result);
        }

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default
        )
        {
            SaveChangesCallCount++;
            return base.SavingChangesAsync(eventData, result, cancellationToken);
        }
    }

    [Fact]
    public async Task UpdateCrmUserPreferences_ShouldRejectActiveImpersonation_With403AndZeroWrites()
    {
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();

        var repo = Substitute.For<ICrmSettingsRepository>();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.EffectiveTenantId.Returns(tenantId);
        currentUser.Id.Returns(userId);
        currentUser.IsImpersonating.Returns(true);
        currentUser.HasPermission("crm.overview.read").Returns(true);

        var handler = new UpdateCrmUserPreferencesCommandHandler(repo, currentUser);
        var result = await handler.Handle(
            new UpdateCrmUserPreferencesCommand(
                OverrideCurrencyCode: "USD",
                DefaultDealViewMode: "Table",
                DefaultPipelineCode: "default",
                CardDensity: "Compact",
                AutoConvertAmountsOverride: true,
                ShowDualCurrencyBadgesOverride: true,
                DailyDigestEnabled: true,
                StageMoveNotificationsEnabled: true
            ),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.ImpersonationWriteForbidden);
        await repo.DidNotReceive()
            .UpdateUserPreferencesAsync(
                Arg.Any<CrmUserPreferenceSettings>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task GetCrmSettings_OnMissingRows_ShouldExecuteZeroDatabaseWrites_AndReturnDefaults()
    {
        var interceptor = new SaveChangesCounterInterceptor();
        var options = new DbContextOptionsBuilder<SqlServerCRMDbContext>()
            .UseInMemoryDatabase($"crm-settings-zero-write-{Guid.NewGuid():N}")
            .AddInterceptors(interceptor)
            .Options;
        await using var readDb = new SqlServerCRMDbContext(options, new DatabaseOptions());

        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.EffectiveTenantId.Returns(tenantId);
        currentUser.Id.Returns(userId);
        currentUser.HasPermission("crm.overview.read").Returns(true);

        var repo = new CrmSettingsRepository(readDb);
        var handler = new GetCrmSettingsQueryHandler(repo, currentUser);

        var result = await handler.Handle(new GetCrmSettingsQuery(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        interceptor.SaveChangesCallCount.Should().Be(0);
        readDb.ChangeTracker.HasChanges().Should().BeFalse();
        (await readDb.TenantSettings.IgnoreQueryFilters().CountAsync()).Should().Be(0);
        (await readDb.UserPreferences.IgnoreQueryFilters().CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task UpdateCrmUserPreferences_ShouldRejectMissingPermissionAndLockedCurrencyOverride()
    {
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var repo = Substitute.For<ICrmSettingsRepository>();

        var unauthorizedUser = Substitute.For<ICurrentUser>();
        unauthorizedUser.EffectiveTenantId.Returns(tenantId);
        unauthorizedUser.Id.Returns(userId);
        unauthorizedUser.IsImpersonating.Returns(false);
        unauthorizedUser.HasPermission(Arg.Any<string>()).Returns(false);

        var forbiddenHandler = new UpdateCrmUserPreferencesCommandHandler(repo, unauthorizedUser);
        var forbiddenRes = await forbiddenHandler.Handle(
            new UpdateCrmUserPreferencesCommand(
                null,
                "Kanban",
                "default",
                "Comfortable",
                null,
                null,
                true,
                true
            ),
            CancellationToken.None
        );
        forbiddenRes.IsFailure.Should().BeTrue();
        forbiddenRes.Error.Code.Should().Be("CRM_FORBIDDEN");

        var authorizedUser = Substitute.For<ICurrentUser>();
        authorizedUser.EffectiveTenantId.Returns(tenantId);
        authorizedUser.Id.Returns(userId);
        authorizedUser.IsImpersonating.Returns(false);
        authorizedUser.HasPermission("crm.overview.read").Returns(true);

        repo.GetOrCreateTenantSettingsAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(
                new CrmTenantSettings { TenantId = tenantId, AllowUserCurrencyOverride = false }
            );

        var lockedHandler = new UpdateCrmUserPreferencesCommandHandler(repo, authorizedUser);
        var lockedRes = await lockedHandler.Handle(
            new UpdateCrmUserPreferencesCommand(
                "USD",
                "Kanban",
                "default",
                "Comfortable",
                null,
                null,
                true,
                true
            ),
            CancellationToken.None
        );
        lockedRes.IsFailure.Should().BeTrue();
        lockedRes.Error.Code.Should().Be("CRM_CURRENCY_OVERRIDE_LOCKED");
    }
}
