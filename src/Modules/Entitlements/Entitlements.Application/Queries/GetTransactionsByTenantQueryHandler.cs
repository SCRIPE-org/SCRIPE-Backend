using AutoMapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Messaging;
using Entitlements.Application.DTOs;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries;


// â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
//  GetTransactionsByTenantQueryHandler
// â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

/// <summary>
/// Returns paginated payment transactions for a tenant.
/// </summary>
public sealed class GetTransactionsByTenantQueryHandler
    : IQueryHandler<GetTransactionsByTenantQuery, PagedResult<PaymentTransactionResponse>>
{
    private readonly IPaymentTransactionRepository _transactionRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IMapper _mapper;

    public GetTransactionsByTenantQueryHandler(
        IPaymentTransactionRepository transactionRepo,
        IIdEncryptionService idEncryption,
        IMapper mapper)
    {
        _transactionRepo = transactionRepo;
        _idEncryption = idEncryption;
        _mapper = mapper;
    }

    public async Task<Result<PagedResult<PaymentTransactionResponse>>> Handle(
        GetTransactionsByTenantQuery request, CancellationToken ct)
    {
        // Decrypt optional tenant ID filter
        Guid? tenantId = null;
        if (!string.IsNullOrWhiteSpace(request.TenantId))
        {
            var id = _idEncryption.Decrypt(request.TenantId);
            if (id == Guid.Empty)
                return Error.Validation(ErrorCodes.InvalidId, "Invalid tenant ID.");
            tenantId = id;
        }

        var (items, totalCount) = await _transactionRepo.GetPagedByTenantAsync(
            tenantId, request.Page, request.PageSize, ct);

        return new PagedResult<PaymentTransactionResponse>(
            _mapper.Map<List<PaymentTransactionResponse>>(items),
            totalCount,
            request.Page,
            request.PageSize);
    }
}
