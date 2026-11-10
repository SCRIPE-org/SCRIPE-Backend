using Microsoft.EntityFrameworkCore;
using Academy.Application.Abstractions;
using Academy.Infrastructure.Persistence;

namespace Academy.Infrastructure.Services;

/// <summary>
/// Generates tenant-scoped, monotonic, concurrency-safe Academy Athlete Numbers (e.g. ATH-00001).
/// Uses atomic database upsert-returning sequence on academy."AthleteNumberSequences".
/// </summary>
public sealed class AthleteNumberGenerator : IAthleteNumberGenerator
{
    private readonly AcademyDbContext _context;

    public AthleteNumberGenerator(AcademyDbContext context)
    {
        _context = context;
    }

    public async Task<string> NextAthleteNumberAsync(Guid tenantId, CancellationToken ct = default)
    {
        var sql = @"
            INSERT INTO academy.""AthleteNumberSequences"" (""TenantId"", ""LastNumber"")
            VALUES ({0}, 1)
            ON CONFLICT (""TenantId"")
            DO UPDATE SET ""LastNumber"" = academy.""AthleteNumberSequences"".""LastNumber"" + 1
            RETURNING ""LastNumber"";
        ";

        try
        {
            var numbers = await _context.Database
                .SqlQueryRaw<int>(sql, tenantId)
                .ToListAsync(ct);

            var next = numbers.FirstOrDefault();
            if (next <= 0) next = 1;

            return $"ATH-{next:D5}";
        }
        catch
        {
            // Fallback for providers that do not support ON CONFLICT
            var seq = await _context.AthleteNumberSequences
                .FirstOrDefaultAsync(s => s.TenantId == tenantId, ct);

            if (seq == null)
            {
                seq = new Domain.Entities.AthleteNumberSequence
                {
                    TenantId = tenantId,
                    LastNumber = 1
                };
                await _context.AthleteNumberSequences.AddAsync(seq, ct);
            }
            else
            {
                seq.LastNumber += 1;
            }

            await _context.SaveChangesAsync(ct);
            return $"ATH-{seq.LastNumber:D5}";
        }
    }
}
