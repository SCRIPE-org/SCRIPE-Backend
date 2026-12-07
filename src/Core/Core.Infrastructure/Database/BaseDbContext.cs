using System.Linq.Expressions;
using System.Text.Json;
using Core.Application.Abstractions;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Core.Domain.Primitives;
using Core.Infrastructure.Outbox;
using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Logging;

namespace Core.Infrastructure.Database;

/// <summary>
/// Base DbContext with common functionality for all modules.
/// Handles: Auditing (with user tracking), database conventions, and outbox event capture.
/// NOTE: Global query filters for soft delete are removed due to Oracle provider issues.
/// Soft delete must be handled at the repository level.
/// </summary>
public abstract class BaseDbContext : DbContext
{
    private readonly DatabaseOptions _databaseOptions;
    private readonly ICurrentUser? _currentUser;

    private static readonly JsonSerializerOptions OutboxJsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false,
    };

    protected BaseDbContext(
        DbContextOptions options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null
    )
        : base(options)
    {
        _databaseOptions = databaseOptions;
        _currentUser = currentUser;
    }

    // ══════════════════════════════════════════════════════════════
    // Outbox / Inbox / Idempotency DbSets — inherited by ALL module DbContexts
    // ══════════════════════════════════════════════════════════════

    /// <summary>
    /// Outbox messages for at-least-once domain event delivery.
    /// Populated automatically during SaveChangesAsync from domain events.
    /// </summary>
    public DbSet<OutboxMessage> OutboxMessages { get; set; } = null!;

    /// <summary>
    /// Inbox messages for idempotent event consumption.
    /// Prevents double-processing of the same integration event.
    /// </summary>
    public DbSet<InboxMessage> InboxMessages { get; set; } = null!;

    /// <summary>
    /// Durable idempotency receipts for at-most-once command execution and atomic snapshot replay.
    /// Schema-isolated per module with unique constraint on (TenantId, ActorKey, Operation, KeyHash).
    /// </summary>
    public DbSet<ModuleIdempotencyReceipt> IdempotencyReceipts { get; set; } = null!;

    /// <summary>
    /// The logical name of the module owning this DbContext (e.g., "Analytics", "Identity").
    /// Used for resolving module-specific options and schema defaults.
    /// </summary>
    protected virtual string? ModuleName => null;

    /// <summary>
    /// Whether EF migrations for this context create the outbox and inbox tables.
    /// In the dual-mode schema-isolated architecture, outbox/inbox tables are provisioned
    /// by OutboxTableInitializer unless a context explicitly overrides this to true.
    /// </summary>
    protected virtual bool IncludeOutboxInMigrations => false;

    /// <summary>
    /// Whether this context uses the shared database mode.
    /// </summary>
    internal bool UsesSingleDatabaseMode => _databaseOptions.IsSingleDatabase;

    /// <summary>
    /// Whether this context owns the outbox/inbox table migrations.
    /// </summary>
    internal bool OwnsOutboxMigrations => IncludeOutboxInMigrations;

    /// <summary>
    /// Exposes the logical module name for internal infrastructure orchestration
    /// (migrator DbContext factory, outbox initialization, and RLS write-guard lookups).
    /// </summary>
    internal string? ResolvedModuleName => ModuleName;

    /// <summary>
    /// Exposes the bound <see cref="DatabaseOptions"/> instance for internal infrastructure orchestration.
    /// </summary>
    internal DatabaseOptions ResolvedDatabaseOptions => _databaseOptions;

    // ══════════════════════════════════════════════════════════════
    // Provider & Schema Detection
    // ══════════════════════════════════════════════════════════════

    /// <summary>
    /// Get the current database provider.
    /// Detects from the actual EF Core provider to support per-module provider overrides.
    /// </summary>
    protected DatabaseProvider Provider => DetectProvider();

    /// <summary>
    /// Get the schema (if configured).
    /// Override in module DbContext if using per-module schema.
    /// </summary>
    protected virtual string? Schema => DetectSchema();

    /// <summary>
    /// Get current user ID for auditing
    /// </summary>
    protected Guid? CurrentUserId => _currentUser?.Id;

    /// <summary>
    /// Register model finalizing conventions.
    /// SQL Server cascade/SetNull fix runs AFTER all entity configurations.
    /// Global UTC DateTime converters ensure DateTimeKind.Utc consistency across PostgreSQL, SQL Server, and Oracle.
    /// </summary>
    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        base.ConfigureConventions(configurationBuilder);

        // Enforce DateTimeKind.Utc globally for all DateTime and DateTime? entity properties
        configurationBuilder
            .Properties<DateTime>()
            .HaveConversion<Core.Infrastructure.Database.Converters.UtcDateTimeConverter>();
        configurationBuilder
            .Properties<DateTime?>()
            .HaveConversion<Core.Infrastructure.Database.Converters.NullableUtcDateTimeConverter>();

        if (Provider == DatabaseProvider.SqlServer)
        {
            configurationBuilder.Conventions.Add(_ => new SqlServerCascadeFixConvention());
        }
    }

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        base.OnConfiguring(optionsBuilder);
        optionsBuilder.ConfigureWarnings(w =>
            w.Ignore(
                Microsoft
                    .EntityFrameworkCore
                    .Diagnostics
                    .RelationalEventId
                    .PendingModelChangesWarning
            )
        );
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Apply module-specific schema isolation across Single and Multi database modes per AGENTS.md.
        var effectiveSchema = Schema;

        if (!string.IsNullOrWhiteSpace(effectiveSchema))
        {
            modelBuilder.HasDefaultSchema(effectiveSchema);
        }

        // Apply entity configurations from the derived module's assembly
        ApplyConfigurations(modelBuilder);

        // Apply outbox/inbox entity configurations (from Core, not module assembly)
        ApplyOutboxConfigurations(modelBuilder, effectiveSchema);

        // Apply idempotency receipt entity configuration (from Core, schema-isolated per module)
        ApplyIdempotencyConfigurations(modelBuilder, effectiveSchema);

        // Apply database-specific conventions (handles Guid/DateTime/String naming)
        // Uses DetectProvider() which reads the ACTUAL EF provider, not shared config
        DatabaseConventions.ApplyConventions(modelBuilder, Provider, effectiveSchema);

        // NOTE: Global query filters for IsDeleted are intentionally NOT applied here.
        // The Oracle EF Core provider has issues with boolean handling in query filters.
        // Soft delete filtering must be done at the repository level.

        // Apply tenant isolation filters (optional - call from derived context if needed)
        // This is safe for Oracle because it uses Guid comparison, not boolean.
    }

    /// <summary>
    /// Configure OutboxMessage and InboxMessage entities.
    /// Each module maps outbox/inbox to its own isolated schema (e.g., identity.outbox_messages, analytics.outbox_messages),
    /// allowing independent migrations without table collisions across modules.
    /// </summary>
    private void ApplyOutboxConfigurations(ModelBuilder modelBuilder, string? schema)
    {
        modelBuilder.Entity<OutboxMessage>(entity =>
        {
            if (!string.IsNullOrWhiteSpace(schema))
            {
                entity.ToTable("outbox_messages", schema);
            }
            else
            {
                entity.ToTable("outbox_messages");
            }

            entity.HasKey(x => x.Id);
            entity.Property(x => x.Type).IsRequired().HasMaxLength(500);
            entity.Property(x => x.Content).IsRequired();
            entity.Property(x => x.OccurredOn).IsRequired();
            entity
                .HasIndex(x => x.ProcessedOn)
                .HasDatabaseName($"IX_{schema ?? "shared"}_OutboxMessages_ProcessedOn");
        });

        modelBuilder.Entity<InboxMessage>(entity =>
        {
            if (!string.IsNullOrWhiteSpace(schema))
            {
                entity.ToTable("inbox_messages", schema);
            }
            else
            {
                entity.ToTable("inbox_messages");
            }

            entity.HasKey(x => new { x.EventId, x.HandlerName });
            entity.Property(x => x.HandlerName).IsRequired().HasMaxLength(500);
            entity.Property(x => x.ProcessedOn).IsRequired();
            entity
                .HasIndex(x => x.ProcessedOn)
                .HasDatabaseName($"IX_{schema ?? "shared"}_InboxMessages_ProcessedOn");
        });
    }

    /// <summary>
    /// Configure ModuleIdempotencyReceipt entity.
    /// Maps idempotency_receipts into each module's isolated schema with compound unique index
    /// on (TenantId, ActorKey, Operation, KeyHash) and purge index on ExpiresAtUtc.
    /// Both index names are strictly &lt;= 30 chars for Oracle identifier compliance.
    /// </summary>
    private void ApplyIdempotencyConfigurations(ModelBuilder modelBuilder, string? schema)
    {
        modelBuilder.Entity<ModuleIdempotencyReceipt>(entity =>
        {
            if (!string.IsNullOrWhiteSpace(schema))
            {
                entity.ToTable("idempotency_receipts", schema);
            }
            else
            {
                entity.ToTable("idempotency_receipts");
            }

            entity.HasKey(x => x.Id);

            entity.Property(x => x.TenantId).IsRequired();
            entity.Property(x => x.ActorKey).IsRequired().HasMaxLength(64);
            entity.Property(x => x.Operation).IsRequired().HasMaxLength(128);
            entity.Property(x => x.KeyHash).IsRequired().HasMaxLength(64);
            entity.Property(x => x.PayloadHash).IsRequired().HasMaxLength(64);
            entity.Property(x => x.Status).IsRequired();
            entity.Property(x => x.SnapshotJson).IsUnicode(true);
            entity.Property(x => x.CreatedAtUtc).IsRequired();
            entity.Property(x => x.ExpiresAtUtc).IsRequired();

            // Oracle <= 30 char identifier limit:
            // "IX_idemp_rcpt_ten_act_op_key" = 28 chars (<= 30)
            entity
                .HasIndex(x => new
                {
                    x.TenantId,
                    x.ActorKey,
                    x.Operation,
                    x.KeyHash,
                })
                .IsUnique()
                .HasDatabaseName("IX_idemp_rcpt_ten_act_op_key");

            // "IX_idemp_rcpt_expires_at" = 23 chars (<= 30)
            entity.HasIndex(x => x.ExpiresAtUtc).HasDatabaseName("IX_idemp_rcpt_expires_at");
        });
    }

    // ══════════════════════════════════════════════════════════════
    // SaveChanges — Auditing + Outbox Capture (same transaction)
    // ══════════════════════════════════════════════════════════════

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) =>
        SaveChangesAsync(acceptAllChangesOnSuccess: true, cancellationToken);

    public override Task<int> SaveChangesAsync(
        bool acceptAllChangesOnSuccess,
        CancellationToken cancellationToken = default
    )
    {
        CaptureOutboxMessages();
        HandleAuditableEntities();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    public override int SaveChanges() => SaveChanges(acceptAllChangesOnSuccess: true);

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        CaptureOutboxMessages();
        HandleAuditableEntities();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    /// <summary>
    /// Captures domain events from all aggregate roots in the change tracker
    /// and adds them as <see cref="OutboxMessage"/> entities to the SAME context.
    /// Because this runs BEFORE <c>base.SaveChangesAsync()</c>, the outbox messages
    /// are included in the same database transaction — guaranteeing atomicity.
    /// </summary>
    private void CaptureOutboxMessages()
    {
        if (SeedingScope.IsActive)
        {
            var seededAggregates = ChangeTracker
                .Entries<Core.Domain.Primitives.IHasDomainEvents>()
                .Where(e => e.Entity.DomainEvents.Count > 0)
                .Select(e => e.Entity)
                .ToList();

            foreach (var aggregate in seededAggregates)
            {
                aggregate.ClearDomainEvents();
            }
            return;
        }

        var aggregatesWithEvents = ChangeTracker
            .Entries<Core.Domain.Primitives.IHasDomainEvents>()
            .Where(e => e.Entity.DomainEvents.Count > 0)
            .Select(e => e.Entity)
            .ToList();

        if (aggregatesWithEvents.Count == 0)
            return;

        foreach (var aggregate in aggregatesWithEvents)
        {
            foreach (var domainEvent in aggregate.DomainEvents)
            {
                OutboxMessages.Add(
                    new OutboxMessage
                    {
                        Id = domainEvent.EventId,
                        Type = domainEvent.GetType().AssemblyQualifiedName
                            ?? domainEvent.GetType().FullName!,
                        Content = JsonSerializer.Serialize(
                            domainEvent,
                            domainEvent.GetType(),
                            OutboxJsonOptions
                        ),
                        OccurredOn = domainEvent.OccurredOn,
                        ProcessedOn = null,
                        RetryCount = 0,
                        Error = null,
                    }
                );
            }

            // Clear domain events so they aren't published again
            aggregate.ClearDomainEvents();
        }
    }

    // ══════════════════════════════════════════════════════════════
    // Provider / Schema Detection
    // ══════════════════════════════════════════════════════════════

    /// <summary>
    /// Detect the actual database provider from EF Core's configured provider.
    /// This ensures per-module provider overrides (e.g. Orders on SqlServer, Identity on Oracle)
    /// get the correct conventions applied.
    /// </summary>
    private DatabaseProvider DetectProvider()
    {
        var providerName = Database.ProviderName;
        return providerName switch
        {
            not null when providerName.Contains("SqlServer", StringComparison.OrdinalIgnoreCase) =>
                DatabaseProvider.SqlServer,
            not null when providerName.Contains("Oracle", StringComparison.OrdinalIgnoreCase) =>
                DatabaseProvider.Oracle,
            not null when providerName.Contains("Npgsql", StringComparison.OrdinalIgnoreCase) =>
                DatabaseProvider.PostgreSql,
            not null when providerName.Contains("PostgreSQL", StringComparison.OrdinalIgnoreCase) =>
                DatabaseProvider.PostgreSql,
            _ => _databaseOptions.GetProvider(), // Fallback to config
        };
    }

    /// <summary>
    /// Detect the schema. Uses module-specific schema resolution from DatabaseOptions.
    /// </summary>
    private string? DetectSchema()
    {
        return _databaseOptions.GetSchema(ModuleName);
    }

    /// <summary>
    /// Ensure the dedicated schema for this DbContext exists in the database.
    /// Supports PostgreSQL (CREATE SCHEMA IF NOT EXISTS) and SQL Server.
    /// </summary>
    public async Task EnsureSchemaCreatedAsync(CancellationToken cancellationToken = default)
    {
        // DDL identifiers cannot be parameterized: allow-list validate before interpolating.
        var schema = SqlIdentifier.RequireOptional(Schema);

        if (string.IsNullOrWhiteSpace(schema))
            return;

        string? ddlSql = Provider switch
        {
            DatabaseProvider.PostgreSql => $"CREATE SCHEMA IF NOT EXISTS \"{schema}\";",
            DatabaseProvider.SqlServer => $"""
                IF NOT EXISTS (SELECT * FROM sys.schemas WHERE name = '{schema}')
                BEGIN
                    EXEC('CREATE SCHEMA [{schema}]')
                END
                """,
            _ => null,
        };

        if (string.IsNullOrWhiteSpace(ddlSql))
            return;

        // Prefer privileged MigrationConnectionString for DDL when configured so least-privilege
        // runtime roles (e.g., scripe_app) never need CREATE privilege on the database.
        var migrationConnStr = _databaseOptions.GetMigrationConnectionString(ModuleName);
        var runtimeConnStr = _databaseOptions.GetConnectionString(ModuleName);
        if (
            !string.IsNullOrWhiteSpace(migrationConnStr)
            && !string.Equals(migrationConnStr, runtimeConnStr, StringComparison.Ordinal)
        )
        {
            await using var conn =
                RowLevelSecurity.Provisioning.RlsPolicyProvisioner.CreatePrivilegedConnection(
                    Provider,
                    migrationConnStr
                );
            await conn.OpenAsync(cancellationToken);
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = ddlSql;
            await cmd.ExecuteNonQueryAsync(cancellationToken);
            return;
        }

        try
        {
#pragma warning disable EF1002 // schema validated by SqlIdentifier above
            await Database.ExecuteSqlRawAsync(ddlSql, cancellationToken);
#pragma warning restore EF1002
        }
        catch (Exception ex) when (IsLeastPrivilegeDdlDenied(ex))
        {
            // Runtime connects as a least-privilege RLS role without MigrationConnectionString;
            // schemas are expected to be pre-provisioned via migrations / DBA runbook.
        }
    }

    /// <summary>
    /// Executes an idempotent DDL statement using the module's privileged
    /// <see cref="DatabaseOptions.GetMigrationConnectionString"/> when configured and distinct from
    /// the runtime connection string, falling back to this context's database connection otherwise.
    /// </summary>
    public async Task ExecutePrivilegedDdlAsync(
        string ddlSql,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(ddlSql);

        var migrationConnStr = _databaseOptions.GetMigrationConnectionString(ModuleName);
        var runtimeConnStr = Database.IsRelational()
            ? Database.GetConnectionString() ?? _databaseOptions.GetConnectionString(ModuleName)
            : _databaseOptions.GetConnectionString(ModuleName);

        if (
            Database.IsRelational()
            && !string.IsNullOrWhiteSpace(migrationConnStr)
            && !string.Equals(migrationConnStr, runtimeConnStr, StringComparison.Ordinal)
            && !(Database.ProviderName?.Contains("Sqlite", StringComparison.OrdinalIgnoreCase) == true)
        )
        {
            await using var conn =
                RowLevelSecurity.Provisioning.RlsPolicyProvisioner.CreatePrivilegedConnection(
                    Provider,
                    migrationConnStr
                );
            await conn.OpenAsync(cancellationToken);
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = ddlSql;
            await cmd.ExecuteNonQueryAsync(cancellationToken);
            return;
        }

#pragma warning disable EF1002 // Callers supply vetted internal DDL statements (triggers, schemas, outbox tables)
        await Database.ExecuteSqlRawAsync(ddlSql, cancellationToken);
#pragma warning restore EF1002
    }

    public static bool IsLeastPrivilegeDdlDenied(Exception ex)
    {
        var current = ex;
        while (current is not null)
        {
            var msg = current.Message;
            if (
                msg.Contains("42501", StringComparison.OrdinalIgnoreCase)
                || msg.Contains("permission denied", StringComparison.OrdinalIgnoreCase)
                || msg.Contains("ORA-01031", StringComparison.OrdinalIgnoreCase)
                || msg.Contains("CREATE SCHEMA permission denied", StringComparison.OrdinalIgnoreCase)
                || msg.Contains("CREATE TABLE permission denied", StringComparison.OrdinalIgnoreCase)
            )
            {
                return true;
            }
            current = current.InnerException;
        }
        return false;
    }

    /// <summary>
    /// Get current user's tenant ID for filtering
    /// </summary>
    protected Guid? CurrentTenantId => _currentUser?.TenantId;

    // ══════════════════════════════════════════════════════════════
    // Tenant Isolation
    // ══════════════════════════════════════════════════════════════

    /// <summary>
    /// Apply tenant isolation filters to all entities with a Guid/Guid? TenantId property.
    /// Call this from derived context's OnModelCreating if tenant isolation is required.
    /// Note: Entities with TenantId = null will be visible to all (system/global data).
    ///
    /// IMPORTANT: System admins must use X-Tenant-Context (drill-down) to access tenant data.
    /// Without drill-down, they see only TenantId=null (system-level) records.
    /// This follows industry standards (AWS Root, Azure PIM) — no blanket data bypass.
    /// </summary>
    protected void ApplyTenantFilters(ModelBuilder modelBuilder)
    {
        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            var tenantIdProperty = entityType.FindProperty("TenantId");
            var tenantIdClrType = tenantIdProperty?.ClrType;

            if (tenantIdClrType == typeof(Guid) || tenantIdClrType == typeof(Guid?))
            {
                var method = typeof(BaseDbContext)
                    .GetMethod(
                        nameof(ApplyTenantFilterForEntity),
                        System.Reflection.BindingFlags.NonPublic
                            | System.Reflection.BindingFlags.Instance
                    )!
                    .MakeGenericMethod(entityType.ClrType);

                method.Invoke(this, new object[] { modelBuilder, tenantIdClrType });
            }
        }
    }

    /// <summary>
    /// Apply tenant filter for a specific entity type.
    /// Uses expression that references DbContext properties for runtime evaluation.
    /// No bypass for any admin — must drill-down to access tenant data.
    /// </summary>
    private void ApplyTenantFilterForEntity<TEntity>(
        ModelBuilder modelBuilder,
        Type tenantIdClrType
    )
        where TEntity : class
    {
        var entityBuilder = modelBuilder.Entity<TEntity>();
        var existingFilters = entityBuilder.Metadata.GetDeclaredQueryFilters().ToList();

        // If the entity already has an explicit query filter inspecting TenantId
        // (configured deliberately in a derived DbContext), honor it and do not overwrite.
        foreach (var existingFilter in existingFilters)
        {
            if (existingFilter.Expression?.ToString().Contains("TenantId") == true)
            {
                return;
            }
        }

        // This lambda references 'this.CurrentTenantId' which EF Core evaluates per-query.
        // System admins without drill-down context see only TenantId=null data.
        // With drill-down (X-Tenant-Context header), CurrentTenantId returns the context tenant.
        var parameter = Expression.Parameter(typeof(TEntity), "e");
        var tenantId = CreateTenantIdExpression(parameter, tenantIdClrType);
        var currentTenantId = Expression.Property(
            Expression.Constant(this),
            typeof(BaseDbContext).GetProperty(
                nameof(CurrentTenantId),
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic
            )!
        );

        // Check if entity has an explicit global availability flag (e.g. CustomField.IsGloballyAvailable)
        var globalProp = typeof(TEntity).GetProperty("IsGloballyAvailable")
            ?? typeof(TEntity).GetProperty("IsGlobal");

        var nullGuid = Expression.Constant(null, typeof(Guid?));
        Expression tenantMatch;

        if (globalProp != null && globalProp.PropertyType == typeof(bool))
        {
            // Entity supports global inheritance (e.g. CustomField):
            // In tenant scope: match entity's tenantId == currentTenantId OR (tenantId == null && isGlobal == true)
            var isGlobalExpr = Expression.Call(
                typeof(EF),
                nameof(EF.Property),
                new[] { typeof(bool) },
                parameter,
                Expression.Constant(globalProp.Name)
            );
            tenantMatch = Expression.OrElse(
                Expression.Equal(tenantId, currentTenantId),
                Expression.AndAlso(
                    Expression.Equal(tenantId, nullGuid),
                    Expression.Equal(isGlobalExpr, Expression.Constant(true))
                )
            );
        }
        else
        {
            // Strictly tenant-owned entity (e.g. Role, Admin, UserGroup, Invoice, etc.):
            // In tenant scope: ONLY match entity's tenantId == currentTenantId
            tenantMatch = Expression.Equal(tenantId, currentTenantId);
        }

        // Provider-agnostic relational logic:
        // Platform scope (CurrentTenantId == null) -> ONLY TenantId == null
        // Tenant scope (CurrentTenantId != null) -> tenantMatch
        var tenantFilterBody = Expression.OrElse(
            Expression.AndAlso(
                Expression.Equal(currentTenantId, nullGuid),
                Expression.Equal(tenantId, nullGuid)
            ),
            Expression.AndAlso(Expression.NotEqual(currentTenantId, nullGuid), tenantMatch)
        );

        foreach (var existingFilter in existingFilters)
        {
            var existingExpression = existingFilter.Expression;
            if (existingExpression is null)
            {
                continue;
            }

            var existingBody = new ParameterReplaceVisitor(
                existingExpression.Parameters[0],
                parameter
            ).Visit(existingExpression.Body)!;

            tenantFilterBody = Expression.AndAlso(existingBody, tenantFilterBody);
        }

        entityBuilder.HasQueryFilter(
            Expression.Lambda<Func<TEntity, bool>>(tenantFilterBody, parameter)
        );
    }

    private static Expression CreateTenantIdExpression(
        ParameterExpression parameter,
        Type tenantIdClrType
    )
    {
        var tenantId = Expression.Call(
            typeof(EF),
            nameof(EF.Property),
            new[] { tenantIdClrType },
            parameter,
            Expression.Constant("TenantId")
        );

        return tenantIdClrType == typeof(Guid)
            ? Expression.Convert(tenantId, typeof(Guid?))
            : tenantId;
    }

    private sealed class ParameterReplaceVisitor(ParameterExpression from, ParameterExpression to)
        : ExpressionVisitor
    {
        protected override Expression VisitParameter(ParameterExpression node)
        {
            return node == from ? to : base.VisitParameter(node);
        }
    }

    /// <summary>
    /// Get current user's department ID for row-level security filtering
    /// </summary>
    protected Guid? CurrentDepartmentId => _currentUser?.DepartmentId;

    /// <summary>
    /// Whether the current user has super-admin bypass for owner/department row filters
    /// </summary>
    protected bool IsSuperAdminUser => _currentUser?.IsSuperAdmin == true;

    /// <summary>
    /// Apply owner-level (<see cref="IOwnerScopedEntity"/>) and department-level (<see cref="IDepartmentScopedEntity"/>)
    /// row security query filters to matching entities in the model.
    /// Composes cleanly with existing tenant isolation filters.
    /// </summary>
    protected void ApplyRowSecurityFilters(ModelBuilder modelBuilder)
    {
        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            var clrType = entityType.ClrType;
            var isOwnerScoped = typeof(IOwnerScopedEntity).IsAssignableFrom(clrType);
            var isDeptScoped = typeof(IDepartmentScopedEntity).IsAssignableFrom(clrType);

            if (isOwnerScoped || isDeptScoped)
            {
                var method = typeof(BaseDbContext)
                    .GetMethod(
                        nameof(ApplyRowSecurityFilterForEntity),
                        System.Reflection.BindingFlags.NonPublic
                            | System.Reflection.BindingFlags.Instance
                    )!
                    .MakeGenericMethod(clrType);

                method.Invoke(this, new object[] { modelBuilder, isOwnerScoped, isDeptScoped });
            }
        }
    }

    private void ApplyRowSecurityFilterForEntity<TEntity>(
        ModelBuilder modelBuilder,
        bool isOwnerScoped,
        bool isDeptScoped
    )
        where TEntity : class
    {
        var entityBuilder = modelBuilder.Entity<TEntity>();
        var existingFilters = entityBuilder.Metadata.GetDeclaredQueryFilters().ToList();
        var parameter = Expression.Parameter(typeof(TEntity), "e");

        var isSuperAdminExpr = Expression.Property(
            Expression.Constant(this),
            typeof(BaseDbContext).GetProperty(
                nameof(IsSuperAdminUser),
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic
            )!
        );

        Expression? filterBody = null;

        if (isOwnerScoped)
        {
            var createdByProp = Expression.Call(
                typeof(EF),
                nameof(EF.Property),
                new[] { typeof(Guid?) },
                parameter,
                Expression.Constant(nameof(IOwnerScopedEntity.CreatedBy))
            );
            var currentUserIdExpr = Expression.Property(
                Expression.Constant(this),
                typeof(BaseDbContext).GetProperty(
                    nameof(CurrentUserId),
                    System.Reflection.BindingFlags.Instance
                        | System.Reflection.BindingFlags.NonPublic
                )!
            );
            var ownerMatch = Expression.OrElse(
                Expression.Equal(isSuperAdminExpr, Expression.Constant(true)),
                Expression.Equal(createdByProp, currentUserIdExpr)
            );
            filterBody = ownerMatch;
        }

        if (isDeptScoped)
        {
            var deptIdProp = Expression.Call(
                typeof(EF),
                nameof(EF.Property),
                new[] { typeof(Guid?) },
                parameter,
                Expression.Constant(nameof(IDepartmentScopedEntity.DepartmentId))
            );
            var currentDeptIdExpr = Expression.Property(
                Expression.Constant(this),
                typeof(BaseDbContext).GetProperty(
                    nameof(CurrentDepartmentId),
                    System.Reflection.BindingFlags.Instance
                        | System.Reflection.BindingFlags.NonPublic
                )!
            );
            var deptMatch = Expression.OrElse(
                Expression.Equal(isSuperAdminExpr, Expression.Constant(true)),
                Expression.Equal(deptIdProp, currentDeptIdExpr)
            );
            filterBody = filterBody is null ? deptMatch : Expression.AndAlso(filterBody, deptMatch);
        }

        if (filterBody is null)
            return;

        foreach (var existingFilter in existingFilters)
        {
            var existingExpression = existingFilter.Expression;
            if (existingExpression is null)
                continue;

            var existingBody = new ParameterReplaceVisitor(
                existingExpression.Parameters[0],
                parameter
            ).Visit(existingExpression.Body)!;

            filterBody = Expression.AndAlso(existingBody, filterBody);
        }

        entityBuilder.HasQueryFilter(Expression.Lambda<Func<TEntity, bool>>(filterBody, parameter));
    }

    /// <summary>
    /// Override in derived class to apply entity configurations
    /// </summary>
    protected virtual void ApplyConfigurations(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(GetType().Assembly);
    }

    // ══════════════════════════════════════════════════════════════
    // Auditing
    // ══════════════════════════════════════════════════════════════

    private void HandleAuditableEntities()
    {
        var entries = ChangeTracker
            .Entries()
            .Where(e =>
                e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted
            );

        var userId = CurrentUserId;

        foreach (var entry in entries)
        {
            // Handle audit timestamps using IAuditable interface (works for ANY ID type)
            if (entry.Entity is IAuditable auditable)
            {
                switch (entry.State)
                {
                    case EntityState.Added:
                        auditable.CreatedAt = DateTime.UtcNow;
                        auditable.CreatedBy = userId;
                        break;

                    case EntityState.Modified:
                        auditable.ModifiedAt = DateTime.UtcNow;
                        auditable.ModifiedBy = userId;
                        break;
                }
            }

            // Advance optimistic concurrency RowVersion token on Added or Modified entities
            if (
                entry.Entity is IConcurrencyAwareEntity concurrencyAware
                && entry.State is EntityState.Added or EntityState.Modified
            )
            {
                concurrencyAware.AdvanceRowVersion();
            }

            // Handle soft delete using ISoftDeletable interface (works for ANY ID type)
            if (entry.State == EntityState.Deleted && entry.Entity is ISoftDeletable softDeletable)
            {
                entry.State = EntityState.Modified;
                softDeletable.IsDeleted = true;
                softDeletable.DeletedAt = DateTime.UtcNow;
                softDeletable.DeletedBy = userId;
            }
        }
    }
}
