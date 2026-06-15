using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Commands.SignupContent.CreateSignupCustomerLogo;

public sealed class CreateSignupCustomerLogoCommandHandler
    : IRequestHandler<CreateSignupCustomerLogoCommand, Result<string>>
{
    private readonly ISignupCustomerLogoRepository _repo;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryption;

    public CreateSignupCustomerLogoCommandHandler(
        ISignupCustomerLogoRepository repo,
        IEntitlementsUnitOfWork unitOfWork,
        IIdEncryptionService idEncryption)
    {
        _repo = repo;
        _unitOfWork = unitOfWork;
        _idEncryption = idEncryption;
    }

    public async Task<Result<string>> Handle(
        CreateSignupCustomerLogoCommand request, CancellationToken ct)
    {
        var existing = await _repo.GetByKeyAsync(request.Key.Trim().ToLowerInvariant(), ct);
        if (existing is not null)
            return Error.Conflict("logo_key_exists",
                $"A customer logo with key '{request.Key}' already exists.");

        var currentMax = (await _repo.GetActiveAsync(realDataOnly: false, ct))
            .Select(l => l.SortOrder)
            .DefaultIfEmpty(0)
            .Max();

        var logo = new SignupCustomerLogo
        {
            Id = Guid.NewGuid(),
            Key = request.Key.Trim().ToLowerInvariant(),
            Name = request.Name.Trim(),
            AssetUrl = request.AssetUrl.Trim(),
            SortOrder = currentMax + 10,
            IsSystem = false,
            IsRealData = request.IsRealData,
        };

        await _repo.AddAsync(logo, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result<string>.Success(_idEncryption.Encrypt(logo.Id));
    }
}
