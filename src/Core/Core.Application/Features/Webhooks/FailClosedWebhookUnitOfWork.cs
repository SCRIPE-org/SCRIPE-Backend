using System.Data;
using Core.Domain.Abstractions;

namespace Core.Application.Features.Webhooks;

/// <summary>
/// Fail-closed fallback <see cref="IWebhookUnitOfWork"/> registered when the Integrations module is
/// not loaded so DI container validation (<c>ValidateOnBuild</c>) succeeds in split hosts while any
/// accidental webhook persistence attempt fails loudly.
/// </summary>
internal sealed class FailClosedWebhookUnitOfWork : IWebhookUnitOfWork
{
    private static InvalidOperationException MissingIntegrationsStoreException() =>
        new(
            "Webhook persistence requires IntegrationsDbContext (IWebhookUnitOfWork registered by Integrations.Infrastructure)."
        );

    public Task<int> SaveChangesAsync(CancellationToken ct = default) =>
        throw MissingIntegrationsStoreException();

    public Task BeginTransactionAsync(CancellationToken ct = default) =>
        throw MissingIntegrationsStoreException();

    public Task BeginTransactionAsync(IsolationLevel isolationLevel, CancellationToken ct = default) =>
        throw MissingIntegrationsStoreException();

    public Task CommitTransactionAsync(CancellationToken ct = default) =>
        throw MissingIntegrationsStoreException();

    public Task RollbackTransactionAsync(CancellationToken ct = default) =>
        throw MissingIntegrationsStoreException();

    public Task ExecuteInTransactionAsync(
        Func<CancellationToken, Task> operation,
        CancellationToken ct = default
    ) => throw MissingIntegrationsStoreException();

    public Task<T> ExecuteInTransactionAsync<T>(
        Func<CancellationToken, Task<T>> operation,
        CancellationToken ct = default
    ) => throw MissingIntegrationsStoreException();

    public void Dispose() { }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
