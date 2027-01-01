using AstraFlow.Assertions;
using Core.Domain.Enums;
using Core.Infrastructure.Architecture;
using Core.Infrastructure.Database;
using Finance.Domain.Entities;
using Finance.Infrastructure.Persistence;
using Finance.Infrastructure.Persistence.Seeding;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace API.UnitTests.Seeding;

public sealed class FinanceScopedDevDataSeederTests
{
    private static readonly DatabaseOptions TestDbOptions = new()
    {
        Mode = "Single",
        Provider = "PostgreSql",
    };

    [Fact]
    public async Task SeedDevAsync_SeedsConsolidatedEnterpriseSettlementIdempotently_AcrossBranches()
    {
        var dbName = $"FinanceScopedSeed_{Guid.NewGuid():N}";
        var options = new DbContextOptionsBuilder<PostgreSqlFinanceDbContext>()
            .UseInMemoryDatabase(dbName)
            .Options;

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddScoped<FinanceDbContext>(_ => new PostgreSqlFinanceDbContext(
            options,
            TestDbOptions
        ));

        await using var sp = services.BuildServiceProvider();
        var seeder = new FinanceDevDataSeeder();

        await seeder.SeedDevAsync(sp);
        await seeder.SeedDevAsync(sp);

        await using var verify = new PostgreSqlFinanceDbContext(options, TestDbOptions);
        var tenantId = DevSeedConstants.AhlyTenantId;
        var utcNow = DateTime.UtcNow;

        var consolInvoices = await verify
            .CustomerInvoices.IgnoreQueryFilters()
            .Where(i => i.TenantId == tenantId && i.InvoiceNumber == "INV-AHLY-2026-CONSOL-001")
            .ToListAsync();
        consolInvoices.Should().HaveCount(1);

        var consol = consolInvoices[0];
        consol.ReservationId.Should().BeNull();
        consol.Source.Should().Be("ManualEnterpriseOrder");
        consol.ScopeLevel.Should().Be(OperationalScopeLevel.Consolidated);
        consol.TotalAmount.Should().Be(5000m);
        consol.PaidAmount.Should().Be(2900m);
        consol.IssuedAtUtc.Year.Should().Be(utcNow.Year);
        consol.IssuedAtUtc.Month.Should().Be(utcNow.Month);

        var consolLines = await verify
            .CustomerInvoiceLines.IgnoreQueryFilters()
            .Where(l => l.TenantId == tenantId && l.InvoiceId == consol.Id)
            .OrderBy(l => l.SortOrder)
            .ToListAsync();
        consolLines.Should().HaveCount(2);
        consolLines[0].BranchId.Should().Be(DevSeedConstants.AhlyMainBranchId);
        consolLines[0].SiteId.Should().Be(DevSeedConstants.AhlyMainSiteId);
        consolLines[0].DepartmentId.Should().Be(DevSeedConstants.AhlyCoachingDeptId);
        consolLines[0].AllocatedAmount.Should().Be(2500m);
        consolLines[0].RefundedAmount.Should().Be(400m);

        consolLines[1].BranchId.Should().Be(DevSeedConstants.AhlyEastBranchId);
        consolLines[1].SiteId.Should().Be(DevSeedConstants.AhlyEastSiteId);
        consolLines[1].DepartmentId.Should().Be(DevSeedConstants.AhlyFinanceDeptId);
        consolLines[1].AllocatedAmount.Should().Be(1000m);
        consolLines[1].RefundedAmount.Should().Be(200m);

        var payments = await verify
            .RecordedPayments.IgnoreQueryFilters()
            .Where(p => p.TenantId == tenantId && p.PaymentNumber == "PAY-AHLY-2026-CONSOL-001")
            .ToListAsync();
        payments.Should().HaveCount(1);
        payments[0].AllocatedAmount.Should().Be(2900m);
        payments[0].BranchId.Should().Be(DevSeedConstants.AhlyMainBranchId);

        var allocs = await verify
            .PaymentAllocations.IgnoreQueryFilters()
            .Where(a => a.TenantId == tenantId && a.InvoiceId == consol.Id)
            .ToListAsync();
        allocs.Should().HaveCount(1);

        var allocLines = await verify
            .PaymentAllocationLines.IgnoreQueryFilters()
            .Where(al => al.TenantId == tenantId && al.PaymentAllocationId == allocs[0].Id)
            .ToListAsync();
        allocLines.Should().HaveCount(2);
        allocLines.Select(x => x.BranchId).Should().Contain(DevSeedConstants.AhlyMainBranchId);
        allocLines.Select(x => x.BranchId).Should().Contain(DevSeedConstants.AhlyEastBranchId);

        var refunds = await verify
            .PaymentRefunds.IgnoreQueryFilters()
            .Where(r => r.TenantId == tenantId && r.CustomerInvoiceId == consol.Id)
            .ToListAsync();
        refunds.Should().HaveCount(1);
        refunds[0].Amount.Should().Be(600m);

        var refundLines = await verify
            .PaymentRefundLines.IgnoreQueryFilters()
            .Where(rl => rl.TenantId == tenantId && rl.PaymentRefundId == refunds[0].Id)
            .ToListAsync();
        refundLines.Should().HaveCount(2);
        refundLines.Select(x => x.Amount).Sum().Should().Be(600m);

        var ahlyInvoices = await verify
            .CustomerInvoices.IgnoreQueryFilters()
            .Where(i => i.TenantId == tenantId)
            .ToListAsync();
        ahlyInvoices
            .Should()
            .OnlyContain(i =>
                i.ScopeLevel == OperationalScopeLevel.Consolidated || i.BranchId.HasValue
            );
        ahlyInvoices
            .Should()
            .Contain(i =>
                i.IssuedAtUtc.Year == utcNow.Year
                && i.IssuedAtUtc.Month == utcNow.Month
                && (i.Status == InvoiceStatus.Paid || i.Status == InvoiceStatus.PartiallyPaid)
            );
    }

    [Fact]
    public async Task SeedDevAsync_BackfillsUnscopedAhlySeedRecords_WithoutTouchingUserData()
    {
        var dbName = $"FinanceBackfillSeed_{Guid.NewGuid():N}";
        var options = new DbContextOptionsBuilder<PostgreSqlFinanceDbContext>()
            .UseInMemoryDatabase(dbName)
            .Options;

        var tenantId = DevSeedConstants.AhlyTenantId;
        var customInvId = Guid.NewGuid();
        var legacyInvId = Guid.NewGuid();
        var legacyPayId = Guid.NewGuid();

        await using (var seedCtx = new PostgreSqlFinanceDbContext(options, TestDbOptions))
        {
            seedCtx.CustomerInvoices.AddRange(
                new CustomerInvoice
                {
                    Id = legacyInvId,
                    TenantId = tenantId,
                    InvoiceNumber = "INV-AHLY-2026-001",
                    Status = InvoiceStatus.Paid,
                    CustomerContactId = DevSeedConstants.AthleteOmarContactId,
                    PayerContactId = DevSeedConstants.ParentFaroukContactId,
                    CurrencyCode = "EGP",
                    SubtotalAmount = 4500m,
                    TotalAmount = 4500m,
                    PaidAmount = 4500m,
                    IssuedAtUtc = DateTime.UtcNow.AddDays(-10),
                },
                new CustomerInvoice
                {
                    Id = customInvId,
                    TenantId = tenantId,
                    InvoiceNumber = "INV-CUSTOM-USER-001",
                    Status = InvoiceStatus.Issued,
                    CustomerContactId = DevSeedConstants.AthleteOmarContactId,
                    PayerContactId = DevSeedConstants.ParentFaroukContactId,
                    CurrencyCode = "EGP",
                    SubtotalAmount = 999m,
                    TotalAmount = 999m,
                    PaidAmount = 0m,
                    IssuedAtUtc = DateTime.UtcNow.AddDays(-1),
                }
            );
            seedCtx.RecordedPayments.Add(
                new RecordedPayment
                {
                    Id = legacyPayId,
                    TenantId = tenantId,
                    PaymentNumber = "PAY-AHLY-2026-001",
                    Status = PaymentStatus.Allocated,
                    Method = PaymentMethod.Card,
                    CurrencyCode = "EGP",
                    Amount = 4500m,
                    AllocatedAmount = 4500m,
                    PayerContactId = DevSeedConstants.ParentFaroukContactId,
                    RecordedAtUtc = DateTime.UtcNow.AddDays(-9),
                    RecordedByActorId = DevSeedConstants.AhlySuperUserId,
                    IdempotencyKey = "seed-pay-ahly-001",
                }
            );
            await seedCtx.SaveChangesAsync();
        }

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddScoped<FinanceDbContext>(_ => new PostgreSqlFinanceDbContext(
            options,
            TestDbOptions
        ));

        await using var sp = services.BuildServiceProvider();
        var seeder = new FinanceDevDataSeeder();
        await seeder.SeedDevAsync(sp);
        await seeder.SeedDevAsync(sp);

        await using var verify = new PostgreSqlFinanceDbContext(options, TestDbOptions);
        var backfilledInv = await verify
            .CustomerInvoices.IgnoreQueryFilters()
            .SingleAsync(i => i.Id == legacyInvId);
        backfilledInv.ScopeLevel.Should().Be(OperationalScopeLevel.Branch);
        backfilledInv.BranchId.Should().Be(DevSeedConstants.AhlyMainBranchId);

        var backfilledPay = await verify
            .RecordedPayments.IgnoreQueryFilters()
            .SingleAsync(p => p.Id == legacyPayId);
        backfilledPay.ScopeLevel.Should().Be(OperationalScopeLevel.Branch);
        backfilledPay.BranchId.Should().Be(DevSeedConstants.AhlyMainBranchId);

        var customInv = await verify
            .CustomerInvoices.IgnoreQueryFilters()
            .SingleAsync(i => i.Id == customInvId);
        customInv.ScopeLevel.Should().Be(OperationalScopeLevel.Tenant);
        customInv.BranchId.Should().BeNull();
    }

    [Fact]
    public void ClampToCurrentUtcMonth_PreventsNewYearMidnightRolloverAndPreservesMidMonth()
    {
        var newYearMidnight = new DateTime(2027, 1, 1, 0, 0, 44, DateTimeKind.Utc);
        var expectedMonthStart = new DateTime(2027, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        FinanceDevDataSeeder
            .ClampToCurrentUtcMonth(newYearMidnight.AddHours(-3), newYearMidnight)
            .Should()
            .Be(expectedMonthStart);

        var midMonth = new DateTime(2027, 1, 15, 12, 0, 0, DateTimeKind.Utc);
        var expectedMidMonth = new DateTime(2027, 1, 15, 9, 0, 0, DateTimeKind.Utc);

        FinanceDevDataSeeder
            .ClampToCurrentUtcMonth(midMonth.AddHours(-3), midMonth)
            .Should()
            .Be(expectedMidMonth);
    }
}
