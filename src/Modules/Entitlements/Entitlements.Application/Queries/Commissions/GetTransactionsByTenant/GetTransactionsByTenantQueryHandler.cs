using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.Commissions.GetTransactionsByTenant;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries.Commissions.GetTransactionsByTenant;

/// <summary>
/// Returns paginated payment transactions for a tenant.
/// </summary>
public sealed class GetTransactionsByTenantQueryHandler
    : IRequestHandler<GetTransactionsByTenantQuery, Result<PagedResult<PaymentTransactionResponse>>>
{
    private readonly IPaymentTransactionRepository _transactionRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IMapper _mapper;

    public GetTransactionsByTenantQueryHandler(
        IPaymentTransactionRepository transactionRepo,
        IIdEncryptionService idEncryption,
        IMapper mapper
    )
    {
        _transactionRepo = transactionRepo;
        _idEncryption = idEncryption;
        _mapper = mapper;
    }

    public async Task<Result<PagedResult<PaymentTransactionResponse>>> Handle(
        GetTransactionsByTenantQuery request,
        CancellationToken ct
    )
    {
        // Decrypt optional tenant ID filter
        Guid? tenantId = null;
        if (!string.IsNullOrWhiteSpace(request.TenantId))
        {
            var decryptedId = _idEncryption.TryDecrypt(request.TenantId);
            if (decryptedId is null || decryptedId == Guid.Empty)
                return Error.Validation(ErrorCodes.InvalidId, "Invalid tenant ID.");
            var id = decryptedId.Value;
            tenantId = id;
        }

        var (items, totalCount) = await _transactionRepo.GetPagedByTenantAsync(
            tenantId,
            request.Page,
            request.PageSize,
            ct
        );

        return new PagedResult<PaymentTransactionResponse>(
            _mapper.Map<List<PaymentTransactionResponse>>(items),
            totalCount,
            request.Page,
            request.PageSize
        );
    }
}
