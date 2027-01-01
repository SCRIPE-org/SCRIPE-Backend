using Core.Domain.Abstractions;
using Core.Infrastructure.Persistence;
using Integrations.Application.Abstractions;

namespace Integrations.Infrastructure.Persistence;

/// <summary>
/// Integrations-specific Unit of Work.
/// Extends the core UnitOfWork to strictly inject and wrap IntegrationsDbContext.
/// </summary>
public sealed class IntegrationsUnitOfWork
    : UnitOfWork,
        IIntegrationsUnitOfWork,
        IWebhookUnitOfWork
{
    public IntegrationsUnitOfWork(IntegrationsDbContext context)
        : base(context) { }
}
