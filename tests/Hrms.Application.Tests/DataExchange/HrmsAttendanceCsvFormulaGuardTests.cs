using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.DataExchange;
using Core.Infrastructure.Database;
using Hrms.Application.Services;
using Hrms.Domain.Entities;
using Hrms.Domain.Enums;
using Hrms.Infrastructure.DataExchange;
using Hrms.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using NSubstitute;

namespace Hrms.Application.Tests.DataExchange;

public sealed class HrmsAttendanceCsvFormulaGuardTests
{
    [Fact]
    public async Task ExportRowsAsync_NeutralizesFormulaInjectionCells_AndPreservesNullAndPlainText()
    {
        var tenantId = Guid.NewGuid();
        var actor = Substitute.For<ICurrentUser>();
        actor.Id.Returns(Guid.NewGuid());
        actor.TenantId.Returns(tenantId);
        actor.EffectiveTenantId.Returns(tenantId);
        actor.IsAuthenticated.Returns(true);
        actor.IsSystemProtectedAdmin.Returns(true);
        actor.CanAccessTenant(Arg.Any<Guid>()).Returns(ci => ci.Arg<Guid>() == tenantId);

        var scopeResolver = Substitute.For<IOperationalScopeAccessResolver>();
        scopeResolver
            .HasTenantWideScopeAsync(
                tenantId,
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

        var staff = new StaffMember
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            EmployeeCode = "+EMP-01",
            FirstName = "  =cmd",
            LastName = "Calc",
            IsActive = true,
        };
        db.StaffMembers.Add(staff);
        db.AttendanceRecords.Add(
            new AttendanceRecord
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                StaffMemberId = staff.Id,
                Date = new DateOnly(2026, 6, 15),
                Timezone = "UTC",
                ExternalRowKey = "@risk-key",
                Notes = "=SUM(A1:A2)",
                Status = AttendanceStatus.Present,
                Source = AttendanceSource.Manual,
            }
        );
        db.AttendanceRecords.Add(
            new AttendanceRecord
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                StaffMemberId = staff.Id,
                Date = new DateOnly(2026, 6, 16),
                Timezone = "UTC",
                ExternalRowKey = null,
                Notes = "Normal attendance note",
                Status = AttendanceStatus.Present,
                Source = AttendanceSource.Manual,
            }
        );
        await db.SaveChangesAsync();

        var provider = new HrmsAttendanceDataExchangeProvider(db, actor, scopeResolver);
        var query = new DataExchangeExportQuery(
            tenantId,
            null,
            null,
            null,
            new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        );

        var rows = new List<IReadOnlyDictionary<string, string?>>();
        await foreach (var row in provider.ExportRowsAsync(query))
        {
            rows.Add(row);
        }

        rows.Should().HaveCount(2);

        var formulaRow = rows.Single(r => r["Date"] == "2026-06-15");
        formulaRow["EmployeeCode"].Should().Be("'+EMP-01");
        formulaRow["StaffMemberName"].Should().Be("'=cmd Calc");
        formulaRow["ExternalRowKey"].Should().Be("'@risk-key");
        formulaRow["Notes"].Should().Be("'=SUM(A1:A2)");

        var plainRow = rows.Single(r => r["Date"] == "2026-06-16");
        plainRow["ExternalRowKey"].Should().BeNull();
        plainRow["Notes"].Should().Be("Normal attendance note");
    }
}
