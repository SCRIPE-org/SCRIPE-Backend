using Core.Application.Common;
using Core.Application.Messaging;
using Core.Application.Abstractions;
using Core.Domain.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Site;

public sealed class UpdateSiteCommandHandler : ICommandHandler<UpdateSiteCommand, bool>
{
    private readonly ISiteRepository _siteRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IUnitOfWork _unitOfWork;

    public UpdateSiteCommandHandler(
        ISiteRepository siteRepository,
        IIdEncryptionService idEncryption,
        IUnitOfWork unitOfWork)
    {
        _siteRepository = siteRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<bool>> Handle(UpdateSiteCommand request, CancellationToken ct)
    {
        var id = _idEncryption.TryDecrypt(request.Id);
        if (!id.HasValue)
            return Error.NotFound("Site not found");

        var site = await _siteRepository.GetByIdAsync(id.Value, ct);
        if (site == null)
            return Error.NotFound("Site not found");

        site.Name = request.Name;
        site.Description = request.Description;
        site.Address = request.Address;
        site.IsActive = request.IsActive;
        site.ModifiedAt = DateTime.UtcNow;

        await _unitOfWork.SaveChangesAsync(ct);

        return true;
    }
}
