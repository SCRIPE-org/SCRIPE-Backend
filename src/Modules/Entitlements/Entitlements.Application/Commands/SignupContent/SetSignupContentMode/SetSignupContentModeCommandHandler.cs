using AstraFlow.Mediator;
using Core.Application.Common;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Commands.SignupContent.SetSignupContentMode;

public sealed class SetSignupContentModeCommandHandler
    : IRequestHandler<SetSignupContentModeCommand, Result>
{
    private static readonly HashSet<string> ValidModes =
        new(StringComparer.OrdinalIgnoreCase) { "Seeded", "Live" };

    private readonly ISignupContentSettingsRepository _settingsRepo;
    private readonly IEntitlementsUnitOfWork _unitOfWork;

    public SetSignupContentModeCommandHandler(
        ISignupContentSettingsRepository settingsRepo,
        IEntitlementsUnitOfWork unitOfWork)
    {
        _settingsRepo = settingsRepo;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result> Handle(SetSignupContentModeCommand request, CancellationToken ct)
    {
        if (!ValidModes.Contains(request.Mode))
            return Error.Validation("invalid_mode",
                $"ContentMode must be 'Seeded' or 'Live'. Got: '{request.Mode}'.");

        await _settingsRepo.UpsertAsync(request.Mode, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
