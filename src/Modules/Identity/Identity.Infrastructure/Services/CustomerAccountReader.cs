using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Domain.Interfaces;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Default <see cref="ICustomerAccountReader"/>: delegates to <see cref="ICustomerAccountRepository"/>,
/// which is already tenant-filtered at the DbContext level. The explicit
/// <c>account.TenantId != tenantId</c> check below is defense in depth — the loaded row's
/// tenant is verified rather than trusted as the only authorization, so a caller-supplied
/// <paramref name="tenantId"/>/<c>userId</c> mismatch can never appear valid even if the
/// ambient query filter were ever bypassed.
/// </summary>
public sealed class CustomerAccountReader : ICustomerAccountReader
{
    private readonly ICustomerAccountRepository _repository;

    /// <summary>
    /// Initializes a new instance of <see cref="CustomerAccountReader"/>.
    /// </summary>
    public CustomerAccountReader(ICustomerAccountRepository repository)
    {
        _repository = repository;
    }

    /// <inheritdoc />
    public async Task<Result<CustomerAccountSummary>> GetByIdAsync(
        Guid tenantId,
        Guid customerAccountId,
        CancellationToken ct = default
    )
    {
        var account = await _repository.GetByIdAsync(customerAccountId, ct);

        // Identical outcome for "does not exist" and "exists in a different tenant" —
        // never let a foreign reference be distinguishable from an absent one.
        if (account is null || account.TenantId != tenantId)
        {
            return Error.NotFound(
                ErrorCodes.NotFound,
                "The referenced customer account was not found."
            );
        }

        return new CustomerAccountSummary(account.Id, tenantId, account.Username, account.Email);
    }
}
