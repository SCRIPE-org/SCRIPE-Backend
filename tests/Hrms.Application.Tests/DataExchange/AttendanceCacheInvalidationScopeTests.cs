using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.DataExchange;
using Core.Infrastructure.Database;
using Hrms.Application.Services;
using Hrms.Domain.Entities;
using Hrms.Infrastructure.DataExchange;
using Hrms.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using NSubstitute;

namespace Hrms.Application.Tests.DataExchange;

/// <summary>
/// Negative cross-tenant cache isolation tests for
/// <see cref="HrmsAttendanceDataExchangeProvider"/> post-import cache invalidation.
/// </summary>
public sealed class AttendanceCacheInvalidationScopeTests
{
    [Fact]
    public async Task ExecuteChunk_AttendanceImport_InvalidatesTenantScopedPrefix_NeverBareAttendancePrefix()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var actorId = Guid.NewGuid();

        var actor = Substitute.For<ICurrentUser>();
        actor.Id.Returns(actorId);
        actor.TenantId.Returns(tenantA);
        actor.EffectiveTenantId.Returns(tenantA);
        actor.IsAuthenticated.Returns(true);
        actor.IsSystemProtectedAdmin.Returns(true);
        actor.CanAccessTenant(Arg.Any<Guid>()).Returns(ci => ci.Arg<Guid>() == tenantA);

        var scopeResolver = Substitute.For<IOperationalScopeAccessResolver>();
        scopeResolver
            .HasTenantWideScopeAsync(
                tenantA,
                HrmsBranchScopeHelper.BranchOverridePermission,
                Arg.Any<CancellationToken>()
            )
            .Returns(true);

        var options = new DbContextOptionsBuilder<PostgreSqlHrmsDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        await using var db = new PostgreSqlHrmsDbContext(
            options,
            new DatabaseOptions { Mode = "Single", Provider = "PostgreSql" },
            actor
        );

        db.StaffMembers.Add(
            new StaffMember
            {
                Id = Guid.NewGuid(),
                TenantId = tenantA,
                EmployeeCode = "EMP-CACHE-01",
                FirstName = "Omar",
                LastName = "Adel",
                IsActive = true,
            }
        );
        await db.SaveChangesAsync();

        var cacheService = Substitute.For<ICacheService>();
        var provider = new HrmsAttendanceDataExchangeProvider(
            db,
            actor,
            scopeResolver,
            cacheService: cacheService
        );

        var rows = new[]
        {
            new DataExchangeRowPayload(
                "Data",
                2,
                null,
                new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
                {
                    ["EmployeeCode"] = "EMP-CACHE-01",
                    ["Date"] = "2026-06-10",
                    ["CheckInTime"] = "09:00",
                    ["CheckOutTime"] = "17:00",
                    ["Timezone"] = "UTC",
                },
                new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase)
            ),
        };

        var context = new DataExchangeExecutionContext(
            TenantId: tenantA,
            ActorUserId: actorId,
            JobId: Guid.NewGuid(),
            Mode: DataExchangeImportMode.Insert,
            MappedFields: new HashSet<string>(
                ["EmployeeCode", "Date", "CheckInTime", "CheckOutTime", "Timezone"],
                StringComparer.OrdinalIgnoreCase
            ),
            OnboardingMode: DataExchangeIdentityOnboardingMode.StagedPendingInvite,
            AllowCreateMissingLookups: false,
            TimeZoneId: "UTC",
            CancellationToken: CancellationToken.None
        );

        var result = await provider.ExecuteChunkAsync(rows, context);

        result.ConfirmedNewCount.Should().Be(1);
        await cacheService
            .Received(1)
            .RemoveByPrefixAsync($"t={tenantA:N}:Attendance:", Arg.Any<CancellationToken>());
        await cacheService
            .DidNotReceive()
            .RemoveByPrefixAsync("Attendance:", Arg.Any<CancellationToken>());
        await cacheService
            .DidNotReceive()
            .RemoveByPrefixAsync($"t={tenantB:N}:Attendance:", Arg.Any<CancellationToken>());
    }
}
