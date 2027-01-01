namespace Core.Domain.Abstractions;

/// <summary>
/// Unit of work boundary bound exclusively to the Integrations webhook persistence store
/// (<c>IntegrationsDbContext</c>), preventing ambient <see cref="IUnitOfWork"/> overrides in
/// shared hosts from silently persisting webhook changes against the wrong database context.
/// </summary>
public interface IWebhookUnitOfWork : IUnitOfWork { }
