using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using Hrms.Application.Abstractions;
using Hrms.Application.Services;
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
    private readonly IStaffMemberRepository? _staffRepository;
    private readonly ICurrentUser? _currentUser;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;

    public DeleteStaffDocumentCommandHandler(
        IStaffDocumentRepository documentRepository,
        IIdEncryptionService idEncryption,
        IHrmsUnitOfWork unitOfWork,
        IStaffMemberRepository? staffRepository = null,
        ICurrentUser? currentUser = null,
        IOperationalScopeAccessResolver? scopeResolver = null
    )
    {
        _documentRepository = documentRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _staffRepository = staffRepository;
        _currentUser = currentUser;
        _scopeResolver = scopeResolver;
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

        var accessResult = await HrmsBranchScopeHelper.EnsureCanAccessStaffByIdAsync(
            _staffRepository,
            _scopeResolver,
            _currentUser,
            doc.StaffMemberId,
            ct,
            "StaffNotFound",
            "Operational branch scope denies deleting this staff document."
        );
        if (accessResult.IsFailure)
        {
            return accessResult.Error;
        }

        _documentRepository.Delete(doc);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success(true);
    }
}
