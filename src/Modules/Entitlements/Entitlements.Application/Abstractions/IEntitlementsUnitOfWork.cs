
using Core.Domain.Abstractions;

namespace Entitlements.Application.Abstractions;

/// <summary>
/// Module-specific Unit of Work to prevent DI collisions in multi-database architectures.
/// Ensures that Entitlements module handlers strictly commit transactions to the EntitlementsDbContext.
/// </summary>
public interface IEntitlementsUnitOfWork : Core.Domain.Abstractions.IUnitOfWork { }
