using Core.Application.Abstractions;
using Core.Application.Common;
using AstraFlow.Mediator;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Scriban;

namespace Core.Application.Features.MessageTemplates.Commands;


public sealed class DeleteMessageTemplateCommandHandler
    : IRequestHandler<DeleteMessageTemplateCommand, Result>
{
    private readonly IMessageTemplateRepository _repo;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryption;

    public DeleteMessageTemplateCommandHandler(
        IMessageTemplateRepository repo,
        IUnitOfWork unitOfWork,
        IIdEncryptionService idEncryption
    )
    {
        _repo = repo;
        _unitOfWork = unitOfWork;
        _idEncryption = idEncryption;
    }

    public async Task<Result> Handle(DeleteMessageTemplateCommand request, CancellationToken cancellationToken)
    {
        var decryptedId = _idEncryption.TryDecrypt(request.Id);
        if (decryptedId is null)
            return Error.Validation("Invalid template ID.");
        var id = decryptedId.Value;

        var template = await _repo.GetByIdAsync(id, cancellationToken);
        if (template == null)
            return Error.NotFound("Template not found.");

        await _repo.DeleteAsync(template, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
