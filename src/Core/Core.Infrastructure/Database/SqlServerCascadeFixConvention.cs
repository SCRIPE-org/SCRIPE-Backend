using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Metadata.Conventions;

namespace Core.Infrastructure.Database;

/// <summary>
/// EF Core model finalizing convention that fixes SQL Server cascade/SetNull conflicts.
///
/// SQL Server does NOT allow CASCADE or SET NULL on:
///   1. Self-referencing foreign keys (Table → same Table)
///   2. Multiple cascade paths to the same target table
///
/// PostgreSQL and Oracle handle these natively — no fix needed.
///
/// This convention runs at the VERY END of model building, AFTER all
/// IEntityTypeConfiguration classes are applied, so it cannot be overwritten.
///
/// Entity configurations should always use the desired behavior (e.g. SetNull).
/// This convention will automatically downgrade to Restrict for SQL Server only.
/// </summary>
public class SqlServerCascadeFixConvention : IModelFinalizingConvention
{
    public void ProcessModelFinalizing(
        IConventionModelBuilder modelBuilder,
        IConventionContext<IConventionModelBuilder> context
    )
    {
        var allForeignKeys = modelBuilder
            .Metadata.GetEntityTypes()
            .SelectMany(e => e.GetForeignKeys())
            .ToList();

        // ── 1. Self-referencing FKs ────────────────────────────────────
        // e.g. Editions.FallbackEditionId → Editions.Id
        foreach (var fk in allForeignKeys)
        {
            if (
                fk.DeclaringEntityType == fk.PrincipalEntityType
                && fk.DeleteBehavior is DeleteBehavior.Cascade or DeleteBehavior.SetNull
            )
            {
                fk.SetDeleteBehavior(DeleteBehavior.Restrict);
            }
        }

        // ── 2. Multiple cascade paths to the same target table ─────────
        // e.g. TenantSubscription has EditionId + DowngradedFromEditionId → Editions
        var grouped = allForeignKeys
            .GroupBy(fk =>
                (Source: fk.DeclaringEntityType.Name, Target: fk.PrincipalEntityType.Name)
            )
            .Where(g => g.Count() > 1);

        foreach (var group in grouped)
        {
            var cascadingFks = group
                .Where(fk => fk.DeleteBehavior is DeleteBehavior.Cascade or DeleteBehavior.SetNull)
                .ToList();

            // If 2+ cascading actions to the same target, keep the first, downgrade the rest
            if (cascadingFks.Count > 1)
            {
                foreach (var fk in cascadingFks.Skip(1))
                {
                    fk.SetDeleteBehavior(DeleteBehavior.Restrict);
                }
            }
        }
    }
}
