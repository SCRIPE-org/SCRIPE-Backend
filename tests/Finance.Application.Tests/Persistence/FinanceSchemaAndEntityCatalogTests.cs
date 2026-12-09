using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Services;
using Core.Domain.Enums;
using Core.Infrastructure.Database;
using Finance.Application;
using Finance.Domain.Entities;
using Finance.Domain.Interfaces;
using Finance.Infrastructure;
using Finance.Infrastructure.Persistence;
using Finance.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.DependencyInjection;

namespace Finance.Application.Tests.Persistence;

/// <summary>
/// Structural and repository verification for multi-provider Finance operational scope,
/// provenance, and line-level allocation/refund attributions
/// (<see cref="CustomerInvoice"/>, <see cref="CustomerInvoiceLine"/>, <see cref="RecordedPayment"/>,
/// <see cref="PaymentAllocationLine"/>, <see cref="PaymentRefundLine"/>) and
/// <see cref="FinanceEntityTypeCatalog"/>.
/// </summary>
public sealed class FinanceSchemaAndEntityCatalogTests
{
    public static IEnumerable<object[]> AllProviderContexts()
    {
        yield return
        [
            "SqlServer",
            (Func<FinanceDbContext>)(
                () => new SqlServerFinanceDbContextFactory().CreateDbContext([])
            ),
        ];
        yield return
        [
            "PostgreSql",
            (Func<FinanceDbContext>)(
                () => new PostgreSqlFinanceDbContextFactory().CreateDbContext([])
            ),
        ];
        yield return
        [
            "Oracle",
            (Func<FinanceDbContext>)(() => new OracleFinanceDbContextFactory().CreateDbContext([])),
        ];
    }

    [Theory]
    [MemberData(nameof(AllProviderContexts))]
    public void AllThreeProviders_CompileFinanceModel_WithScopeProvenanceAndLineAttributions(
        string _,
        Func<FinanceDbContext> createContext
    )
    {
        using var db = createContext();
        var model = db.Model;

        var invoice = model.FindEntityType(typeof(CustomerInvoice))!;
        AssertMaxLengthAndScope(invoice);

        var invoiceLine = model.FindEntityType(typeof(CustomerInvoiceLine))!;
        AssertMaxLengthAndScope(invoiceLine);
        AssertPrecision(invoiceLine, nameof(CustomerInvoiceLine.AllocatedAmount), 18, 4);
        AssertPrecision(invoiceLine, nameof(CustomerInvoiceLine.RefundedAmount), 18, 4);
        invoiceLine
            .FindProperty(nameof(CustomerInvoiceLine.FacilityResourceProfileId))
            .Should()
            .NotBeNull();
        invoiceLine.FindProperty(nameof(CustomerInvoiceLine.NetSettledAmount)).Should().BeNull();
        invoiceLine.FindProperty(nameof(CustomerInvoiceLine.OutstandingAmount)).Should().BeNull();

        var payment = model.FindEntityType(typeof(RecordedPayment))!;
        AssertMaxLengthAndScope(payment);

        var allocationLine = model.FindEntityType(typeof(PaymentAllocationLine))!;
        AssertPrecision(allocationLine, nameof(PaymentAllocationLine.Amount), 18, 4);
        AssertScopeColumns(allocationLine);
        allocationLine
            .FindProperty(nameof(PaymentAllocationLine.FacilityResourceProfileId))
            .Should()
            .NotBeNull();
        AssertForeignKeyBehavior(
            allocationLine,
            nameof(PaymentAllocationLine.PaymentAllocationId),
            DeleteBehavior.Cascade
        );
        AssertForeignKeyBehavior(
            allocationLine,
            nameof(PaymentAllocationLine.CustomerInvoiceLineId),
            DeleteBehavior.Restrict
        );

        var refundLine = model.FindEntityType(typeof(PaymentRefundLine))!;
        AssertPrecision(refundLine, nameof(PaymentRefundLine.Amount), 18, 4);
        AssertScopeColumns(refundLine);
        refundLine
            .FindProperty(nameof(PaymentRefundLine.FacilityResourceProfileId))
            .Should()
            .NotBeNull();
        AssertForeignKeyBehavior(
            refundLine,
            nameof(PaymentRefundLine.PaymentRefundId),
            DeleteBehavior.Cascade
        );
        AssertForeignKeyBehavior(
            refundLine,
            nameof(PaymentRefundLine.CustomerInvoiceLineId),
            DeleteBehavior.Restrict
        );
    }

    [Fact]
    public void CustomerInvoiceLine_ComputedNetSettledAndOutstandingAmounts_ClampCorrectly()
    {
        var line = new CustomerInvoiceLine
        {
            TotalAmount = 250m,
            AllocatedAmount = 150m,
            RefundedAmount = 50m,
        };

        line.NetSettledAmount.Should().Be(100m);
        line.OutstandingAmount.Should().Be(150m);

        line.RefundedAmount = 200m;
        line.NetSettledAmount.Should().Be(0m);
        line.OutstandingAmount.Should().Be(250m);

        line.AllocatedAmount = 400m;
        line.RefundedAmount = 0m;
        line.NetSettledAmount.Should().Be(400m);
        line.OutstandingAmount.Should().Be(0m);
    }

    [Fact]
    public void FinanceEntityTypeCatalog_RegistersFourCanonicalKeysAndResolvesFromDi()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IEntityTypeRegistry, EntityTypeRegistry>();
        services.AddFinanceApplication();

        using var provider = services.BuildServiceProvider();
        var catalogs = provider.GetServices<IEntityTypeCatalog>().ToArray();
        var registry = provider.GetRequiredService<IEntityTypeRegistry>();
        foreach (var catalog in catalogs)
            catalog.Register(registry);

        Assert.True(registry.IsRegistered(FinanceEntityTypeCatalog.CustomerInvoiceKey));
        Assert.True(registry.IsRegistered(FinanceEntityTypeCatalog.RecordedPaymentKey));
        Assert.True(registry.IsRegistered(FinanceEntityTypeCatalog.PaymentReceiptKey));
        Assert.True(registry.IsRegistered(FinanceEntityTypeCatalog.PaymentRefundKey));
    }

    [Fact]
    public async Task FinanceSchemaRepositories_ReturnEmptySafelyForEmptyBatches()
    {
        var options = new DbContextOptionsBuilder<PostgreSqlFinanceDbContext>()
            .UseNpgsql("Host=localhost;Database=unused;Username=unused;Password=unused")
            .Options;
        await using var context = new PostgreSqlFinanceDbContext(options, new DatabaseOptions());

        ICustomerInvoiceLineRepository lines = new CustomerInvoiceLineRepository(context);
        IPaymentAllocationLineRepository allocLines = new PaymentAllocationLineRepository(context);
        IPaymentRefundLineRepository refundLines = new PaymentRefundLineRepository(context);

        (await lines.GetByInvoiceIdsAsync([])).Should().BeEmpty();
        (await allocLines.GetByAllocationIdsAsync([])).Should().BeEmpty();
        (await refundLines.GetByRefundIdsAsync([])).Should().BeEmpty();
    }

    private static void AssertMaxLengthAndScope(IEntityType entityType)
    {
        AssertScopeColumns(entityType);
        var sourceKey = entityType.FindProperty("SourceEntityTypeKey");
        sourceKey.Should().NotBeNull();
        sourceKey!.GetMaxLength().Should().Be(128);
        entityType.FindProperty("SourceEntityId").Should().NotBeNull();
    }

    private static void AssertScopeColumns(IEntityType entityType)
    {
        var scopeLevel = entityType.FindProperty("ScopeLevel");
        scopeLevel.Should().NotBeNull();
        scopeLevel!.GetDefaultValue().Should().Be(OperationalScopeLevel.Tenant);
        entityType.FindProperty("BranchId").Should().NotBeNull();
        entityType.FindProperty("SiteId").Should().NotBeNull();
        entityType.FindProperty("DepartmentId").Should().NotBeNull();
    }

    private static void AssertPrecision(
        IEntityType entityType,
        string propertyName,
        int precision,
        int scale
    )
    {
        var prop = entityType.FindProperty(propertyName);
        prop.Should().NotBeNull();
        prop!.GetPrecision().Should().Be(precision);
        prop.GetScale().Should().Be(scale);
    }

    private static void AssertForeignKeyBehavior(
        IEntityType entityType,
        string fkPropertyName,
        DeleteBehavior expectedBehavior
    )
    {
        var fk = entityType
            .GetForeignKeys()
            .SingleOrDefault(f => f.Properties.Any(p => p.Name == fkPropertyName));
        fk.Should().NotBeNull();
        fk!.DeleteBehavior.Should().Be(expectedBehavior);
    }
}
