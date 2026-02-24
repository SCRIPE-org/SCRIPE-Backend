using Core.Domain.Abstractions;
using Identity.Application.Abstractions;

namespace Identity.Application.Abstractions;

/// <summary>
/// Module-specific Unit of Work to prevent DI collisions in multi-database architectures.
/// Ensures that Identity module handlers strictly commit transactions to the IdentityDbContext.
/// </summary>
public interface IIdentityUnitOfWork : Core.Domain.Abstractions.IUnitOfWork { }
