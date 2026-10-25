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
    public PartyKernelUnitOfWork(PartyKernelDbContext context) : base(context)
    {
        _context = context;
    }

    private readonly PartyKernelDbContext _context;

    public async Task<PartyCreateSaveOutcome> SavePartyCreateChangesAsync(CancellationToken ct = default)
    {
        try
        {
            await _context.SaveChangesAsync(ct);
            return PartyCreateSaveOutcome.Saved;
        }
        catch (DbUpdateConcurrencyException exception)
            when (exception.Entries.Count > 0
                && exception.Entries.All(entry => entry.Entity is PartyTenantUsage))
        {
            // The save's relational transaction has rolled back the root, subtype, receipt and
            // usage update together. Do not translate mixed/unrelated concurrency conflicts.
            return PartyCreateSaveOutcome.QuotaChangedConcurrently;
        }
    }

    public async Task<PartyUpdateSaveOutcome> SavePartyUpdateChangesAsync(CancellationToken ct = default)
    {
        try
        {
            await _context.SaveChangesAsync(ct);
            return PartyUpdateSaveOutcome.Saved;
        }
        catch (DbUpdateConcurrencyException exception)
            when (exception.Entries.Any(entry =>
                entry.Entity is Party or PartyPerson or PartyOrganization))
        {
            // EF can report the stale token on either the Party row or its Person/Organization
            // profile row. The relational save transaction rolls the aggregate update back.
            return PartyUpdateSaveOutcome.ConcurrencyConflict;
        }
    }
}
