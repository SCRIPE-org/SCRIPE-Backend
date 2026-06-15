using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Commands.SignupContent.CreateSignupTrustMark;

public sealed class CreateSignupTrustMarkCommandHandler
    : IRequestHandler<CreateSignupTrustMarkCommand, Result<string>>
{
    private readonly ISignupTrustMarkRepository _repo;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryption;

    public CreateSignupTrustMarkCommandHandler(
        ISignupTrustMarkRepository repo,
        IEntitlementsUnitOfWork unitOfWork,
        IIdEncryptionService idEncryption)
    {
        _repo = repo;
        _unitOfWork = unitOfWork;
        _idEncryption = idEncryption;
    }

    public async Task<Result<string>> Handle(
        CreateSignupTrustMarkCommand request, CancellationToken ct)
    {
        var existing = await _repo.GetByKeyAsync(request.Key.Trim().ToLowerInvariant(), ct);
        if (existing is not null)
            return Error.Conflict("trust_mark_key_exists",
                $"A trust mark with key '{request.Key}' already exists.");

        if (!Enum.TryParse<TrustMarkKind>(request.Kind, ignoreCase: true, out var kind))
            return Error.Validation("invalid_kind",
                $"Kind must be one of: {string.Join(", ", Enum.GetNames<TrustMarkKind>())}.");

        var currentMax = (await _repo.GetActiveAsync(realDataOnly: false, ct))
            .Select(t => t.SortOrder)
            .DefaultIfEmpty(0)
            .Max();

        var mark = new SignupTrustMark
        {
            Id = Guid.NewGuid(),
            Key = request.Key.Trim().ToLowerInvariant(),
            Kind = kind,
            LabelEn = request.LabelEn.Trim(),
            LabelAr = request.LabelAr.Trim(),
            IconKey = request.IconKey?.Trim(),
            AssetUrl = request.AssetUrl?.Trim(),
            SortOrder = currentMax + 10,
            IsSystem = false,
            IsRealData = request.IsRealData,
        };

        await _repo.AddAsync(mark, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result<string>.Success(_idEncryption.Encrypt(mark.Id));
    }
}
