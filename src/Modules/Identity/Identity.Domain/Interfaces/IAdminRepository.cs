using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Interfaces;

/// <summary>
/// Admin repository interface
/// </summary>
public interface IAdminRepository : IRepository<Admin, Guid>
{
    Task<Admin?> GetByUsernameAsync(string username, CancellationToken ct = default);
    Task<Admin?> GetByEmailAsync(string email, CancellationToken ct = default);
    Task<bool> UsernameExistsAsync(string username, Guid? excludeId = null, CancellationToken ct = default);
    Task<Admin?> GetWithRolesAsync(Guid id, CancellationToken ct = default);
}
