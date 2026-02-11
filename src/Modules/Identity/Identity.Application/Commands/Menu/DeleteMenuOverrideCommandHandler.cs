using Core.Application.Common;
using Core.Application.Messaging;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Menu;

public sealed class DeleteMenuOverrideCommandHandler : ICommandHandler<DeleteMenuOverrideCommand>
{
    private readonly ITenantMenuOverrideRepository _overrideRepository;

    public DeleteMenuOverrideCommandHandler(ITenantMenuOverrideRepository overrideRepository)
    {
        _overrideRepository = overrideRepository;
    }

    public async Task<Result> Handle(DeleteMenuOverrideCommand request, CancellationToken ct)
    {
        var existing = await _overrideRepository.GetByIdAsync(request.Id, ct);
        if (existing == null)
            return Error.NotFound("TenantMenuOverride", request.Id);

        _overrideRepository.Remove(existing);
        return Result.Success();
    }
}
