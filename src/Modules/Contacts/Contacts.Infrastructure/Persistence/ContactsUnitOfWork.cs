using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Contacts.Application.Abstractions;
using Contacts.Domain.Entities;

namespace Contacts.Infrastructure.Persistence;

/// <summary>
/// Contacts-specific Unit of Work.
/// Extends the core UnitOfWork to strictly inject and wrap ContactsDbContext.
/// </summary>
public sealed class ContactsUnitOfWork : UnitOfWork, IContactsUnitOfWork
{
    public ContactsUnitOfWork(ContactsDbContext context)
        : base(context)
    {
        _context = context;
    }

    private readonly ContactsDbContext _context;

    public async Task<ContactCreateSaveOutcome> SaveContactCreateChangesAsync(
        CancellationToken ct = default
    )
    {
        try
        {
            await _context.SaveChangesAsync(ct);
            return ContactCreateSaveOutcome.Saved;
        }
        catch (DbUpdateConcurrencyException exception)
            when (exception.Entries.Count > 0
                && exception.Entries.All(entry => entry.Entity is ContactTenantUsage)
            )
        {
            // The save's relational transaction has rolled back the root, subtype, receipt and
            // usage update together. Do not translate mixed/unrelated concurrency conflicts.
            return ContactCreateSaveOutcome.QuotaChangedConcurrently;
        }
    }

    public async Task<ContactUpdateSaveOutcome> SaveContactUpdateChangesAsync(
        CancellationToken ct = default
    )
    {
        try
        {
            await _context.SaveChangesAsync(ct);
            return ContactUpdateSaveOutcome.Saved;
        }
        catch (DbUpdateConcurrencyException exception)
            when (exception.Entries.Any(entry =>
                    entry.Entity is Contact or PersonProfile or OrganizationProfile
                )
            )
        {
            // EF can report the stale token on either the Contact row or its Person/Organization
            // profile row. The relational save transaction rolls the aggregate update back.
            return ContactUpdateSaveOutcome.ConcurrencyConflict;
        }
        catch (DbUpdateException)
        {
            // Concurrent name-index replacement can surface as a provider unique-key error
            // before EF reaches the Contact row's concurrency predicate. Translate it only when
            // a tracked Contact's persisted version proves another writer won this update race.
            foreach (
                var entry in _context
                    .ChangeTracker.Entries<Contact>()
                    .Where(entry =>
                        entry.State == EntityState.Modified
                        && entry.Property(contact => contact.RowVersion).IsModified
                    )
            )
            {
                var originalVersion = entry.Property(contact => contact.RowVersion).OriginalValue;
                var persistedValues = await entry.GetDatabaseValuesAsync(ct);
                if (persistedValues is null)
                    return ContactUpdateSaveOutcome.ConcurrencyConflict;

                var persistedVersion = persistedValues.GetValue<byte[]?>(nameof(Contact.RowVersion));
                if (
                    originalVersion is not null
                    && persistedVersion is not null
                    && !originalVersion.AsSpan().SequenceEqual(persistedVersion)
                )
                {
                    return ContactUpdateSaveOutcome.ConcurrencyConflict;
                }
            }

            throw;
        }
    }
}
