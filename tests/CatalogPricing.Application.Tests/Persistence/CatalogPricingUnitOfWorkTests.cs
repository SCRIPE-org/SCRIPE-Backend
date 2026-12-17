using AstraFlow.Assertions;
using CatalogPricing.Application.Tests.TestSupport;
using CatalogPricing.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CatalogPricing.Application.Tests.Persistence;

/// <summary>
/// Verifies <see cref="CatalogPricingUnitOfWork"/> translates EF Core persistence exceptions
/// behind the module's persistence-agnostic unit-of-work abstraction.
/// </summary>
public sealed class CatalogPricingUnitOfWorkTests
{
    [Fact]
    public void IsConcurrencyConflict_RecognizesDbUpdateConcurrencyExceptionOnly()
    {
        using var context = CatalogPricingTestDbContextFactory.Create(Guid.NewGuid());
        var unitOfWork = new CatalogPricingUnitOfWork(context);

        unitOfWork
            .IsConcurrencyConflict(new DbUpdateConcurrencyException("stale"))
            .Should()
            .BeTrue();
        unitOfWork.IsConcurrencyConflict(new DbUpdateException("write")).Should().BeFalse();
        unitOfWork.IsConcurrencyConflict(new InvalidOperationException("other")).Should().BeFalse();
    }

    [Fact]
    public void IsWriteConflict_RecognizesDbUpdateExceptionOnly()
    {
        using var context = CatalogPricingTestDbContextFactory.Create(Guid.NewGuid());
        var unitOfWork = new CatalogPricingUnitOfWork(context);

        unitOfWork.IsWriteConflict(new DbUpdateException("write")).Should().BeTrue();
        unitOfWork.IsWriteConflict(new DbUpdateConcurrencyException("stale")).Should().BeTrue();
        unitOfWork.IsWriteConflict(new InvalidOperationException("other")).Should().BeFalse();
    }
}
