using Core.Application.Common;
using Core.Application.Messaging;
using Core.Application.Abstractions;
using Core.Domain.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Site;

public sealed class CreateSiteCommandHandler : ICommandHandler<CreateSiteCommand, string>
{
    private readonly ISiteRepository _siteRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IUnitOfWork _unitOfWork;

    public CreateSiteCommandHandler(
        ISiteRepository siteRepository,
        IIdEncryptionService idEncryption,
        IUnitOfWork unitOfWork)
    {
        _siteRepository = siteRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<string>> Handle(CreateSiteCommand request, CancellationToken ct)
    {
        var code = request.Code.ToUpperInvariant();

        if (await _siteRepository.CodeExistsAsync(code, null, ct))
        {
            return Error.Conflict($"Site with code '{code}' already exists");
        }

        Guid? parentSiteId = null;
        int hierarchyLevel = 0;
        string hierarchyPath = "/";

        if (!string.IsNullOrEmpty(request.ParentSiteId))
        {
            parentSiteId = _idEncryption.TryDecrypt(request.ParentSiteId);
            if (!parentSiteId.HasValue)
                return Error.NotFound("Parent site not found");

            var parentSite = await _siteRepository.GetByIdAsync(parentSiteId.Value, ct);
            if (parentSite == null)
                return Error.NotFound("Parent site not found");

            hierarchyLevel = parentSite.HierarchyLevel + 1;
            hierarchyPath = $"{parentSite.HierarchyPath}{parentSite.Id}/";
        }

        var site = new Identity.Domain.Entities.Site
        {
            Id = Guid.NewGuid(),
            Name = request.Name,
            Code = code,
            ParentSiteId = parentSiteId,
            HierarchyLevel = hierarchyLevel,
            HierarchyPath = hierarchyPath,
            Description = request.Description,
            Address = request.Address,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        site.HierarchyPath = $"{hierarchyPath}{site.Id}/";

        await _siteRepository.AddAsync(site, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return _idEncryption.Encrypt(site.Id);
    }
}
