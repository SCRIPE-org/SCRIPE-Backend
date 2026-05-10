// Global using directives for Compliance.Application
global using AstraFlow.Mediator;
global using Core.Application.Cqrs;              // ICommand, ICommand<T>, IQuery<T>, ICommandHandler, IQueryHandler
global using Core.Application.Common;           // Result, Result<T>
global using Core.Domain.Primitives;            // AuditableEntity, Entity<T>
global using Core.Domain.Abstractions;          // IRepository<TEntity, TId>
global using Compliance.Application.Abstractions; // IComplianceUnitOfWork
