using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Commands.SignupContent.ReorderSignupCustomerLogos;

/// <summary>
/// Handles the execution of the <see cref="ReorderSignupCustomerLogos"/> command.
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
        IIdEncryptionService idEncryption)
    {
        _repo = repo;
        _unitOfWork = unitOfWork;
        _idEncryption = idEncryption;
    }

    public async Task<Result> Handle(ReorderSignupCustomerLogosCommand request, CancellationToken ct)
    {
        for (var i = 0; i < request.OrderedIds.Count; i++)
        {
            var id = _idEncryption.Decrypt(request.OrderedIds[i]);
            if (id == Guid.Empty) continue;

            var logo = await _repo.GetByIdAsync(id, ct);
            if (logo is null) continue;

            logo.SortOrder = i;
        }

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}
