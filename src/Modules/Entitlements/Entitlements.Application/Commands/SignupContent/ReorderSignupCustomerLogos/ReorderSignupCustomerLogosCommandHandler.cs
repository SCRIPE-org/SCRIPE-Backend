using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Commands.SignupContent.ReorderSignupCustomerLogos;

/// <summary>
/// Executes the business operations for processing the <see cref="ReorderSignupCustomerLogos"/> command.
/// Integrates with atomic database tracking changes, and ID parameter decryption checks to validate rules, update records, and persist changes.
/// </summary>
public sealed class ReorderSignupCustomerLogosCommandHandler
    : IRequestHandler<ReorderSignupCustomerLogosCommand, Result>
{
    private readonly ISignupCustomerLogoRepository _repo;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryption;

    public ReorderSignupCustomerLogosCommandHandler(
        ISignupCustomerLogoRepository repo,
        IEntitlementsUnitOfWork unitOfWork,
        IIdEncryptionService idEncryption
    )
    {
        _repo = repo;
        _unitOfWork = unitOfWork;
        _idEncryption = idEncryption;
    }

    public async Task<Result> Handle(
        ReorderSignupCustomerLogosCommand request,
        CancellationToken ct
    )
    {
        for (var i = 0; i < request.OrderedIds.Count; i++)
        {
            var id = _idEncryption.TryDecrypt(request.OrderedIds[i]);
            if (id is null || id == Guid.Empty)
                continue;

            var logo = await _repo.GetByIdAsync(id.Value, ct);
            if (logo is null)
                continue;

            logo.SortOrder = i;
        }

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}
