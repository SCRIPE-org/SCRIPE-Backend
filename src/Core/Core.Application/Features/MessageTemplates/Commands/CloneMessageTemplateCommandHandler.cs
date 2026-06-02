using Core.Application.Abstractions;
using Core.Application.Common;
using AstraFlow.Mediator;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Scriban;

namespace Core.Application.Features.MessageTemplates.Commands;


public sealed class CloneMessageTemplateCommandHandler
    : IRequestHandler<CloneMessageTemplateCommand, Result<string>>
{
    private readonly IMessageTemplateRepository _repo;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryption;

    public CloneMessageTemplateCommandHandler(
        IMessageTemplateRepository repo,
        IUnitOfWork unitOfWork,
        IIdEncryptionService idEncryption
    )
    {
        _repo = repo;
        _unitOfWork = unitOfWork;
        _idEncryption = idEncryption;
    }

    public async Task<Result<string>> Handle(
        CloneMessageTemplateCommand request,
        CancellationToken cancellationToken
    )
    {
        var decryptedId = _idEncryption.TryDecrypt(request.Id);
        if (decryptedId is null)
            return Error.Validation("Invalid template ID.");
        var id = decryptedId.Value;

        var source = await _repo.GetByIdAsync(id, cancellationToken);
        if (source == null)
            return Error.NotFound("Source template not found.");

        var suffix = string.IsNullOrWhiteSpace(request.NewKeySuffix)
            ? "_copy"
            : $"_{request.NewKeySuffix}";

        var clone = new MessageTemplate
        {
            Id = Guid.NewGuid(),
            Key = $"{source.Key}{suffix}",
            Channel = source.Channel,
            Subject = source.Subject,
            Body = source.Body,
            Language = source.Language,
            IsActive = false, // Clones start inactive
            TenantId = source.TenantId,
            Description = $"Clone of {source.Key}: {source.Description}",
            PlaceholderSchema = source.PlaceholderSchema,
            DesignVariables = source.DesignVariables,
            Version = 1,
            Category = source.Category,
            Tags = source.Tags,
        };

        await _repo.AddAsync(clone, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return _idEncryption.Encrypt(clone.Id);
    }
}
