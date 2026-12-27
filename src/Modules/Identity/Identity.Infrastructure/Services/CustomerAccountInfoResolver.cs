using Core.Application.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Implementation of ICustomerAccountInfoResolver that uses Identity's ICustomerAccountRepository
/// to resolve basic customer account information for cross-module consumers.
///
/// Keeps Identity entities inside the module.
/// </summary>
public sealed class CustomerAccountInfoResolver : ICustomerAccountInfoResolver
{
    private readonly ICustomerAccountRepository _accountRepo;

    /// <summary>
    /// Initializes a new instance of <see cref="CustomerAccountInfoResolver"/>.
    /// </summary>
    public CustomerAccountInfoResolver(ICustomerAccountRepository accountRepo)
    {
        _accountRepo = accountRepo;
    }

    /// <inheritdoc />
    public async Task<CustomerAccountBasicInfo?> GetByIdAsync(
        Guid customerAccountId,
        CancellationToken ct = default
    )
    {
        var customerAccount = await _accountRepo.GetByIdAsync(customerAccountId, ct);
        if (customerAccount == null)
            return null;

        return new CustomerAccountBasicInfo(
            Name: BuildDisplayName(customerAccount.FirstName, customerAccount.LastName, customerAccount.Username),
            Email: customerAccount.Email ?? string.Empty
        );
    }

    /// <inheritdoc />
    public async Task<Dictionary<Guid, CustomerAccountBasicInfo>> GetByIdsAsync(
        IEnumerable<Guid> customerAccountIds,
        CancellationToken ct = default
    )
    {
        var ids = customerAccountIds.Distinct().ToList();
        if (ids.Count == 0)
            return new Dictionary<Guid, CustomerAccountBasicInfo>();

        var customerAccounts = await _accountRepo.FindAsync(u => ids.Contains(u.Id), ct);

        return customerAccounts.ToDictionary(
            u => u.Id,
            u => new CustomerAccountBasicInfo(
                Name: BuildDisplayName(u.FirstName, u.LastName, u.Username),
                Email: u.Email ?? string.Empty
            )
        );
    }

    /// <summary>
    /// Builds a human-readable display name from name components.
    /// Priority: "First Last" → "First" → "Username" → "Unknown"
    /// </summary>
    private static string BuildDisplayName(string? firstName, string? lastName, string? username)
    {
        if (!string.IsNullOrWhiteSpace(firstName) && !string.IsNullOrWhiteSpace(lastName))
            return $"{firstName} {lastName}";
        if (!string.IsNullOrWhiteSpace(firstName))
            return firstName;
        if (!string.IsNullOrWhiteSpace(username))
            return username;
        return "Unknown";
    }
}
