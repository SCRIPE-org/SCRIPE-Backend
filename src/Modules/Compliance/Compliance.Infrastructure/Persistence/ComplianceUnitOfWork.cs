using Compliance.Application.Abstractions;
using Core.Infrastructure.Persistence;

namespace Compliance.Infrastructure.Persistence;

/// <summary>
/// Compliance-specific Unit of Work.
/// Extends the core UnitOfWork to strictly inject and wrap ComplianceDbContext.
/// </summary>
public sealed class ComplianceUnitOfWork : UnitOfWork, IComplianceUnitOfWork
{
    public ComplianceUnitOfWork(ComplianceDbContext context)
        : base(context) { }
}
