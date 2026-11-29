using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using PartyKernel.Application.Abstractions;
using PartyKernel.Domain.Entities;

namespace PartyKernel.Infrastructure.Persistence;

/// <summary>
/// PartyKernel-specific Unit of Work.
/// Extends the core UnitOfWork to strictly inject and wrap PartyKernelDbContext.
/// </summary>
public sealed class PartyKernelUnitOfWork : UnitOfWork, IPartyKernelUnitOfWork
{
    public PartyKernelUnitOfWork(PartyKernelDbContext context)
        : base(context)
    {
        _context = context;
    }

    private readonly PartyKernelDbContext _context;

    public async Task<PartyCreateSaveOutcome> SavePartyCreateChangesAsync(
        CancellationToken ct = default
    )
    {
        try
        {
            await _context.SaveChangesAsync(ct);
            return PartyCreateSaveOutcome.Saved;
        }
        catch (DbUpdateConcurrencyException exception)
            when (exception.Entries.Count > 0
                && exception.Entries.All(entry => entry.Entity is PartyTenantUsage)
            )
        {
            // The save's relational transaction has rolled back the root, subtype, receipt and
            // usage update together. Do not translate mixed/unrelated concurrency conflicts.
            return PartyCreateSaveOutcome.QuotaChangedConcurrently;
        }
    }

    public async Task<PartyUpdateSaveOutcome> SavePartyUpdateChangesAsync(
        CancellationToken ct = default
    )
    {
        try
        {
            await _context.SaveChangesAsync(ct);
            return PartyUpdateSaveOutcome.Saved;
        }
        catch (DbUpdateConcurrencyException exception)
            when (exception.Entries.Any(entry =>
                    entry.Entity is Party or PartyPerson or PartyOrganization
                )
            )
        {
            // EF can report the stale token on either the Party row or its Person/Organization
            // profile row. The relational save transaction rolls the aggregate update back.
            return PartyUpdateSaveOutcome.ConcurrencyConflict;
        }
        catch (DbUpdateException)
        {
            // Concurrent name-index replacement can surface as a provider unique-key error
            // before EF reaches the Party row's concurrency predicate. Translate it only when
            // a tracked Party's persisted version proves another writer won this update race.
            foreach (
                var entry in _context
                    .ChangeTracker.Entries<Party>()
                    .Where(entry =>
                        entry.State == EntityState.Modified
                        && entry.Property(party => party.RowVersion).IsModified
                    )
            )
            {
                var originalVersion = entry.Property(party => party.RowVersion).OriginalValue;
                var persistedValues = await entry.GetDatabaseValuesAsync(ct);
                if (persistedValues is null)
                    return PartyUpdateSaveOutcome.ConcurrencyConflict;

                var persistedVersion = persistedValues.GetValue<byte[]?>(nameof(Party.RowVersion));
                if (
                    originalVersion is not null
                    && persistedVersion is not null
                    && !originalVersion.AsSpan().SequenceEqual(persistedVersion)
                )
                {
                    return PartyUpdateSaveOutcome.ConcurrencyConflict;
                }
            }

            throw;
        }
    }
}
