using Core.Application.Common;
using Core.Application.Messaging;
using Core.Application.Abstractions;
using Core.Domain.Abstractions;
using Identity.Application.DTOs.Site;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using FluentValidation;

namespace Identity.Application.Commands.Site;

/// <summary>
/// Create site command
/// </summary>
public sealed record CreateSiteCommand(
    string Name,
    string Code,
    string? ParentSiteId,  // Encrypted
    string? Description,
    string? Address
) : ICommand<string>;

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

        // Check code uniqueness
        if (await _siteRepository.CodeExistsAsync(code, null, ct))
        {
            return Error.Conflict($"Site with code '{code}' already exists");
        }

        // Handle parent site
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

        // Append self to hierarchy path
        site.HierarchyPath = $"{hierarchyPath}{site.Id}/";

        await _siteRepository.AddAsync(site, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return _idEncryption.Encrypt(site.Id);
    }
}

/// <summary>
/// Update site command
/// </summary>
public sealed record UpdateSiteCommand(
    string Id,
    string Name,
    string? Description,
    string? Address,
    bool IsActive
) : ICommand<bool>;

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

public sealed class CreateSiteCommandValidator : AbstractValidator<CreateSiteCommand>
{
    public CreateSiteCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Code).NotEmpty().MaximumLength(50)
            .Matches("^[A-Za-z0-9_]+$").WithMessage("Code must be alphanumeric");
    }
}
