using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Abstractions;
using Core.Domain.Abstractions;
using Integrations.Application.Abstractions;
using Integrations.Domain.Entities;

namespace Integrations.Application.Commands;

public record RevokeApiKeyCommand(Guid TenantId, Guid KeyId) : ICommand;

public sealed class RevokeApiKeyCommandHandler : IRequestHandler<RevokeApiKeyCommand, Result>
{
    private readonly IRepository<ApiKey, Guid> _repository;
    private readonly IIntegrationsUnitOfWork _unitOfWork;

    public RevokeApiKeyCommandHandler(IRepository<ApiKey, Guid> repository, IIntegrationsUnitOfWork unitOfWork)
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result> Handle(RevokeApiKeyCommand request, CancellationToken ct)
    {
        var key = await _repository.GetByIdAsync(request.KeyId, ct);
        if (key == null || key.TenantId != request.TenantId)
        {
            return Result.Failure(Error.NotFound("API Key not found."));
        }

        if (key.RevokedAt.HasValue)
        {
            return Result.Failure(Error.Validation("API Key is already revoked."));
        }

        key.RevokedAt = DateTime.UtcNow;
        key.ModifiedAt = DateTime.UtcNow;

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}
