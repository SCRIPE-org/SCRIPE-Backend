using Academy.Infrastructure.Persistence;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;

namespace Academy.Application.Tests.Attendance;

public sealed class AttendanceModelTests
{
    [Fact]
    public void Model_enforces_one_effective_attendance_mark_per_athlete_per_session()
    {
        using var db = OpenModel();
        var model = db.Model.FindEntityType("Academy.Domain.Entities.SessionAttendance");

        Assert.NotNull(model);
        Assert.Contains(
            model.GetIndexes(),
            index =>
                index.IsUnique
                && index
                    .Properties.Select(property => property.Name)
                    .SequenceEqual(new[] { "TenantId", "SessionId", "AthleteId" })
        );
        Assert.True(model.FindProperty("RowVersion")?.IsConcurrencyToken);
    }

    [Fact]
    public void Model_registers_core_idempotency_receipt_and_retires_legacy_attendance_bulk_receipt()
    {
        using var db = OpenModel();
        var retired = db.Model.FindEntityType("Academy.Domain.Entities.AttendanceBulkReceipt");
        var coreReceipt = db.Model.FindEntityType("Core.Domain.Entities.ModuleIdempotencyReceipt");

        Assert.Null(retired);
        Assert.NotNull(coreReceipt);
    }

    private static PostgreSqlAcademyDbContext OpenModel() =>
        new(
            new DbContextOptionsBuilder<PostgreSqlAcademyDbContext>()
                .UseNpgsql("Host=127.0.0.1;Database=model_only")
                .Options,
            new DatabaseOptions { Provider = "PostgreSql", Schema = "academy" }
        );
}
