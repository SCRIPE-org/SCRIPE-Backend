namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Change-tracker flush helper for <see cref="ScripeInternalTenantSeeder"/>.
/// </summary>
public static partial class ScripeInternalTenantSeeder
{
    private static async Task SaveAndClearAsync(IdentityDbContext context, CancellationToken ct)
    {
        if (context.ChangeTracker.HasChanges())
        {
            await context.SaveChangesAsync(ct);
        }

        context.ChangeTracker.Clear();
    }
}
