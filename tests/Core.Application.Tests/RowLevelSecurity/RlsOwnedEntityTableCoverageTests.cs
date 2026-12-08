using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.Database;
using Core.Infrastructure.RowLevelSecurity;
using Core.Infrastructure.RowLevelSecurity.Provisioning;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace Core.Application.Tests.RowLevelSecurity;

/// <summary>
/// Verifies that EF Core separate-table owned entities (<c>OwnsMany</c> and <c>OwnsOne().ToTable(...)</c>)
/// are automatically discovered, classified, and protected across PostgreSQL, SQL Server, and Oracle,
/// while table-split <c>OwnsOne</c> value objects sharing their owner's physical table remain skipped.
/// </summary>
public sealed class RlsOwnedEntityTableCoverageTests
{
    private static readonly (DatabaseProvider Provider, string Prefix)[] AllProviders =
    [
        (DatabaseProvider.PostgreSql, "PostgreSql"),
        (DatabaseProvider.SqlServer, "SqlServer"),
        (DatabaseProvider.Oracle, "Oracle"),
    ];

    private static RlsPolicyProvisioner CreateProvisioner() =>
        new(
            new RlsPolicyRegistry(),
            new RlsDbContextRegistry([]),
            Microsoft.Extensions.Options.Options.Create(new DatabaseOptions()),
            NullLogger<RlsPolicyProvisioner>.Instance
        );

    [Fact]
    public void Venue_FacilityResourceUsageType_IsProtectedAcrossAllThreeProviders_AndTableSplitOwnsOneRemainSkipped()
    {
        var registry = new RlsPolicyRegistry();
        var provisioner = CreateProvisioner();
        var factories = RlsTableTaxonomyCoverageTests.DiscoverAllModuleDesignTimeFactories();

        foreach (var (provider, prefix) in AllProviders)
        {
            var factoryType = RlsTableTaxonomyCoverageTests.ResolveFactoryType(
                factories,
                "Venue",
                prefix
            );
            Assert.NotNull(factoryType);

            using var ctx = RlsTableTaxonomyCoverageTests.CreateDbContextFromFactory(factoryType!);
            var resolved = registry.ResolveAllFromModel(ctx.Model, "Venue");

            // 18 Venue domain tables (including FacilityResourceUsageType) + 3 shared infra = 21
            Assert.Equal(21, resolved.Count);

            var usageSpec = Assert.Single(resolved, r =>
                r.Spec.EntityClrName == "FacilityResourceUsageType"
            );
            Assert.Equal(RlsTableTier.ChildParentScoped, usageSpec.Spec.Tier);
            Assert.True(usageSpec.RequiresRlsPolicy);
            Assert.Single(usageSpec.ParentChain);
            Assert.Equal("FacilityResourceProfile", usageSpec.ParentChain[0].ParentEntityClrName);
            Assert.False(string.IsNullOrWhiteSpace(usageSpec.FkColumnName));
            Assert.False(string.IsNullOrWhiteSpace(usageSpec.ParentTableName));

            // Table-split OwnsOne value objects must NEVER appear as separate physical tables
            Assert.DoesNotContain(resolved, r => r.Spec.EntityClrName == "OperatingPolicy");
            Assert.DoesNotContain(resolved, r => r.Spec.EntityClrName == "BookingSlotPolicy");
            Assert.DoesNotContain(resolved, r => r.Spec.EntityClrName == "CapacityPolicy");

            // Verify generated DDL protects FacilityResourceUsageType on every provider
            var plan = provisioner.BuildModulePlan(
                ctx.Model,
                "Venue",
                provider,
                RlsEnforcementMode.Enforce
            );
            Assert.Equal(21, plan.ProtectedTableCount);

            switch (provider)
            {
                case DatabaseProvider.PostgreSql:
                {
                    var stmt = Assert.Single(plan.Statements, s =>
                        s.TargetObject.Contains(
                            usageSpec.TableName,
                            StringComparison.OrdinalIgnoreCase
                        )
                    );
                    Assert.Contains(
                        "ENABLE ROW LEVEL SECURITY;",
                        stmt.Sql,
                        StringComparison.Ordinal
                    );
                    Assert.Contains(
                        "FORCE ROW LEVEL SECURITY;",
                        stmt.Sql,
                        StringComparison.Ordinal
                    );
                    Assert.Contains(
                        $"EXISTS (SELECT 1 FROM \"{usageSpec.ParentSchema}\".\"{usageSpec.ParentTableName}\" p0",
                        stmt.Sql,
                        StringComparison.Ordinal
                    );
                    Assert.Contains(
                        $"\"{usageSpec.Schema}\".\"{usageSpec.TableName}\".\"{usageSpec.FkColumnName}\"",
                        stmt.Sql,
                        StringComparison.Ordinal
                    );
                    break;
                }

                case DatabaseProvider.SqlServer:
                {
                    var bind = Assert.Single(plan.Statements, s =>
                        s.Category == "SecurityPolicy"
                        && s.TargetObject.Contains(
                            usageSpec.TableName,
                            StringComparison.OrdinalIgnoreCase
                        )
                    );
                    Assert.Contains("ADD FILTER PREDICATE", bind.Sql, StringComparison.Ordinal);
                    Assert.Contains("ADD BLOCK PREDICATE", bind.Sql, StringComparison.Ordinal);
                    Assert.Contains(
                        $"[{usageSpec.FkColumnName}]",
                        bind.Sql,
                        StringComparison.Ordinal
                    );
                    break;
                }

                case DatabaseProvider.Oracle:
                {
                    var policy = Assert.Single(plan.Statements, s =>
                        s.Category == "SecurityPolicy"
                        && s.TargetObject.Contains(
                            usageSpec.TableName,
                            StringComparison.OrdinalIgnoreCase
                        )
                    );
                    Assert.Contains("DBMS_RLS.ADD_POLICY", policy.Sql, StringComparison.Ordinal);
                    Assert.Contains("CONTEXT_SENSITIVE", policy.Sql, StringComparison.Ordinal);
                    break;
                }
            }
        }
    }

    [Theory]
    [InlineData(DatabaseProvider.PostgreSql)]
    [InlineData(DatabaseProvider.SqlServer)]
    [InlineData(DatabaseProvider.Oracle)]
    public void UnregisteredFutureOwnedSeparateTables_AreAutomaticallyProtectedAcrossAllProviders(
        DatabaseProvider provider
    )
    {
        var registry = new RlsPolicyRegistry();
        var provisioner = CreateProvisioner();

        using var ctx = CreateSyntheticOwnedModelContext(provider);
        var resolved = registry.ResolveAllFromModel(ctx.Model, "Venue");

        // Expected distinct physical tables:
        // 1. Reservation (registered HybridStrict root)
        // 2. SyntheticOwnedSlot (unregistered direct OwnsMany)
        // 3. SyntheticOwnedSubTag (unregistered nested OwnsMany inside SyntheticOwnedSlot)
        // 4. SyntheticOwnedSeparateConfig (unregistered OwnsOne().ToTable(...))
        // 5. SyntheticOwnedFromSplitRule (unregistered OwnsMany nested inside table-split OwnsOne)
        // 6. OperationalAlert (registered PlatformOnly root)
        // 7. SyntheticPlatformOwnedDetail (unregistered OwnsMany owned by PlatformOnly root)
        // Table-split SyntheticTableSplitPolicy MUST NOT appear.
        Assert.Equal(7, resolved.Count);
        Assert.DoesNotContain(resolved, r =>
            r.Spec.EntityClrName == nameof(SyntheticTableSplitPolicy)
        );

        var directChild = Assert.Single(resolved, r =>
            r.Spec.EntityClrName == nameof(SyntheticOwnedSlot)
        );
        Assert.Equal(RlsTableTier.ChildParentScoped, directChild.Spec.Tier);
        Assert.Single(directChild.ParentChain);
        Assert.Equal("Reservation", directChild.ParentChain[0].ParentEntityClrName);

        var nestedGrandchild = Assert.Single(resolved, r =>
            r.Spec.EntityClrName == nameof(SyntheticOwnedSubTag)
        );
        Assert.Equal(RlsTableTier.ChildParentScoped, nestedGrandchild.Spec.Tier);
        Assert.Equal(2, nestedGrandchild.ParentChain.Count);
        Assert.Equal(
            nameof(SyntheticOwnedSlot),
            nestedGrandchild.ParentChain[0].ParentEntityClrName
        );
        Assert.Equal("Reservation", nestedGrandchild.ParentChain[1].ParentEntityClrName);

        var separateOwnsOne = Assert.Single(resolved, r =>
            r.Spec.EntityClrName == nameof(SyntheticOwnedSeparateConfig)
        );
        Assert.Equal(RlsTableTier.ChildParentScoped, separateOwnsOne.Spec.Tier);
        Assert.Single(separateOwnsOne.ParentChain);
        Assert.Equal("Reservation", separateOwnsOne.ParentChain[0].ParentEntityClrName);

        var splitOwnedChild = Assert.Single(resolved, r =>
            r.Spec.EntityClrName == nameof(SyntheticOwnedFromSplitRule)
        );
        Assert.Equal(RlsTableTier.ChildParentScoped, splitOwnedChild.Spec.Tier);
        Assert.Single(splitOwnedChild.ParentChain);
        Assert.Equal("Reservation", splitOwnedChild.ParentChain[0].ParentEntityClrName);

        var platformOwned = Assert.Single(resolved, r =>
            r.Spec.EntityClrName == nameof(SyntheticPlatformOwnedDetail)
        );
        Assert.Equal(RlsTableTier.PlatformOnly, platformOwned.Spec.Tier);

        // Full DDL provisioning must succeed cleanly with all 7 tables protected
        var plan = provisioner.BuildModulePlan(
            ctx.Model,
            "Venue",
            provider,
            RlsEnforcementMode.Enforce
        );
        Assert.Equal(7, plan.ProtectedTableCount);
        Assert.NotEmpty(plan.Statements);

        if (provider == DatabaseProvider.PostgreSql)
        {
            Assert.Equal(7, plan.Statements.Count);
            var grandStmt = Assert.Single(plan.Statements, s =>
                s.TargetObject.Contains("synthetic_owned_sub_tags", StringComparison.Ordinal)
            );
            Assert.Contains("INNER JOIN", grandStmt.Sql, StringComparison.Ordinal);
            Assert.Contains("reservations", grandStmt.Sql, StringComparison.Ordinal);
        }
    }

    private static SyntheticOwnedModelDbContext CreateSyntheticOwnedModelContext(
        DatabaseProvider provider
    )
    {
        var builder = new DbContextOptionsBuilder<SyntheticOwnedModelDbContext>();
        switch (provider)
        {
            case DatabaseProvider.PostgreSql:
                builder.UseNpgsql(
                    "Host=localhost;Database=synthetic_rls_test;Username=u;Password=p"
                );
                break;
            case DatabaseProvider.SqlServer:
                builder.UseSqlServer(
                    "Server=localhost;Database=synthetic_rls_test;User Id=sa;Password=TestPassword123!;TrustServerCertificate=True"
                );
                break;
            case DatabaseProvider.Oracle:
                builder.UseOracle("User Id=test;Password=test;Data Source=localhost:1521/XEPDB1");
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(provider), provider, null);
        }

        return new SyntheticOwnedModelDbContext(builder.Options);
    }

    private sealed class SyntheticOwnedModelDbContext(
        DbContextOptions<SyntheticOwnedModelDbContext> options
    ) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.HasDefaultSchema("venue");

            modelBuilder.Entity<Reservation>(b =>
            {
                b.ToTable("reservations", "venue");
                b.HasKey(e => e.Id);
                b.Property(e => e.Id).HasColumnName("id");
                b.Property(e => e.TenantId).HasColumnName("tenant_id");

                // Table-split OwnsOne (must be skipped) containing a separate-table OwnsMany (must be protected!)
                b.OwnsOne(
                    e => e.SplitPolicy,
                    sp =>
                    {
                        sp.Property(x => x.MaxHours).HasColumnName("max_hours");
                        sp.OwnsMany(
                            x => x.Rules,
                            r =>
                            {
                                r.ToTable("synthetic_split_rules", "venue");
                                r.WithOwner().HasForeignKey("ReservationId");
                                r.Property<int>("Id").HasColumnName("id");
                                r.HasKey("Id");
                                r.Property(x => x.Code).HasColumnName("code");
                            }
                        );
                    }
                );

                // Separate-table OwnsOne().ToTable(...)
                b.OwnsOne(
                    e => e.SeparateConfig,
                    sc =>
                    {
                        sc.ToTable("synthetic_separate_configs", "venue");
                        sc.WithOwner().HasForeignKey("ReservationId");
                        sc.HasKey("ReservationId");
                        sc.Property(x => x.Notes).HasColumnName("notes");
                    }
                );

                // Direct OwnsMany + nested OwnsMany grandchild
                b.OwnsMany(
                    e => e.Slots,
                    sl =>
                    {
                        sl.ToTable("synthetic_owned_slots", "venue");
                        sl.WithOwner().HasForeignKey("ReservationId");
                        sl.Property<Guid>("Id").HasColumnName("id");
                        sl.HasKey("Id");
                        sl.Property(x => x.Label).HasColumnName("label");

                        sl.OwnsMany(
                            x => x.SubTags,
                            st =>
                            {
                                st.ToTable("synthetic_owned_sub_tags", "venue");
                                st.WithOwner().HasForeignKey("SlotId");
                                st.Property<int>("Id").HasColumnName("id");
                                st.HasKey("Id");
                                st.Property(x => x.Tag).HasColumnName("tag");
                            }
                        );
                    }
                );
            });

            modelBuilder.Entity<OperationalAlert>(b =>
            {
                b.ToTable("operational_alerts", "venue");
                b.HasKey(e => e.Id);
                b.Property(e => e.Id).HasColumnName("id");

                b.OwnsMany(
                    e => e.Details,
                    d =>
                    {
                        d.ToTable("synthetic_platform_owned_details", "venue");
                        d.WithOwner().HasForeignKey("OperationalAlertId");
                        d.Property<int>("Id").HasColumnName("id");
                        d.HasKey("Id");
                        d.Property(x => x.Key).HasColumnName("key");
                    }
                );
            });
        }
    }

    // Named to match already-registered RlsPolicyRegistry entries ("Reservation" -> HybridStrict, "OperationalAlert" -> PlatformOnly)
    private sealed class Reservation
    {
        public Guid Id { get; set; }
        public Guid TenantId { get; set; }
        public SyntheticTableSplitPolicy SplitPolicy { get; set; } = new();
        public SyntheticOwnedSeparateConfig? SeparateConfig { get; set; }
        public List<SyntheticOwnedSlot> Slots { get; set; } = [];
    }

    private sealed class SyntheticTableSplitPolicy
    {
        public int MaxHours { get; set; }
        public List<SyntheticOwnedFromSplitRule> Rules { get; set; } = [];
    }

    private sealed class SyntheticOwnedFromSplitRule
    {
        public string Code { get; set; } = string.Empty;
    }

    private sealed class SyntheticOwnedSeparateConfig
    {
        public string Notes { get; set; } = string.Empty;
    }

    private sealed class SyntheticOwnedSlot
    {
        public string Label { get; set; } = string.Empty;
        public List<SyntheticOwnedSubTag> SubTags { get; set; } = [];
    }

    private sealed class SyntheticOwnedSubTag
    {
        public string Tag { get; set; } = string.Empty;
    }

    private sealed class OperationalAlert
    {
        public Guid Id { get; set; }
        public List<SyntheticPlatformOwnedDetail> Details { get; set; } = [];
    }

    private sealed class SyntheticPlatformOwnedDetail
    {
        public string Key { get; set; } = string.Empty;
    }
}
