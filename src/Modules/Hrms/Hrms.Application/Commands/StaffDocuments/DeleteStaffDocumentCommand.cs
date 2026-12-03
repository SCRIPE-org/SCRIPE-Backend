using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using Hrms.Application.Abstractions;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Commands.StaffDocuments;

public sealed record DeleteStaffDocumentCommand(string Id)
    : ICommand<bool>,
        IRequireFeature,
        IIdempotentCommand
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

public sealed class DeleteStaffDocumentCommandHandler
    : IRequestHandler<DeleteStaffDocumentCommand, Result<bool>>
{
    private readonly IStaffDocumentRepository _documentRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IHrmsUnitOfWork _unitOfWork;

    public DeleteStaffDocumentCommandHandler(
        IStaffDocumentRepository documentRepository,
        IIdEncryptionService idEncryption,
        IHrmsUnitOfWork unitOfWork
    )
    {
        _documentRepository = documentRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<bool>> Handle(DeleteStaffDocumentCommand command, CancellationToken ct)
    {
        var docId = _idEncryption.TryDecrypt(command.Id);
        if (!docId.HasValue || docId == Guid.Empty)
        {
            return Error.Validation("InvalidId", "Invalid document ID.");
        }

        var doc = await _documentRepository.GetByIdAsync(docId.Value, ct);
        if (doc is null)
        {
            return Error.NotFound("DocumentNotFound", "Document not found.");
        }

        _documentRepository.Delete(doc);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success(true);
    }
}
