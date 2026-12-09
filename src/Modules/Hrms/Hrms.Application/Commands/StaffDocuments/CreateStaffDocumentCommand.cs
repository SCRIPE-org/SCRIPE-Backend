using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using FluentValidation;
using Hrms.Application.Abstractions;
using Hrms.Application.DTOs;
using Hrms.Application.Mapping;
using Hrms.Application.Services;
using Hrms.Domain.Entities;
using Hrms.Domain.Enums;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Commands.StaffDocuments;

public sealed record CreateStaffDocumentCommand(CreateStaffDocumentRequest Request)
    : ICommand<StaffDocumentResponse>,
        IRequireFeature,
        IIdempotentCommand
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

public sealed class CreateStaffDocumentCommandValidator
    : AbstractValidator<CreateStaffDocumentCommand>
{
    public CreateStaffDocumentCommandValidator()
    {
        RuleFor(x => x.Request.StaffMemberId)
            .NotEmpty()
            .WithMessage("Staff member ID is required.");

        RuleFor(x => x.Request.Title)
            .NotEmpty()
            .WithMessage("Document title is required.")
            .MaximumLength(200)
            .WithMessage("Title cannot exceed 200 characters.");

        RuleFor(x => x.Request.DocumentMediaId)
            .NotEmpty()
            .WithMessage("Media reference is required.");

        RuleFor(x => x.Request.FileName)
            .NotEmpty()
            .WithMessage("File name is required.")
            .MaximumLength(255)
            .WithMessage("File name cannot exceed 255 characters.");

        RuleFor(x => x.Request.DocumentType)
            .NotEmpty()
            .WithMessage("Document type is required.")
            .Must(type => Enum.TryParse<StaffDocumentType>(type, true, out _))
            .WithMessage("Invalid document type.");

        When(
            x => x.Request.ExpiryDate.HasValue && x.Request.IssueDate.HasValue,
            () =>
            {
                RuleFor(x => x.Request.ExpiryDate!.Value)
                    .GreaterThanOrEqualTo(x => x.Request.IssueDate!.Value)
                    .WithMessage("Expiry date must be on or after issue date.");
            }
        );
    }
}

public sealed class CreateStaffDocumentCommandHandler
    : IRequestHandler<CreateStaffDocumentCommand, Result<StaffDocumentResponse>>
{
    private readonly IStaffMemberRepository _staffRepository;
    private readonly IStaffDocumentRepository _documentRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IHrmsUnitOfWork _unitOfWork;
    private readonly SecureIdMapper _ids;
    private readonly ICurrentUser? _currentUser;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;

    public CreateStaffDocumentCommandHandler(
        IStaffMemberRepository staffRepository,
        IStaffDocumentRepository documentRepository,
        IIdEncryptionService idEncryption,
        IHrmsUnitOfWork unitOfWork,
        SecureIdMapper ids,
        ICurrentUser? currentUser = null,
        IOperationalScopeAccessResolver? scopeResolver = null
    )
    {
        _staffRepository = staffRepository;
        _documentRepository = documentRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _ids = ids;
        _currentUser = currentUser;
        _scopeResolver = scopeResolver;
    }

    public async Task<Result<StaffDocumentResponse>> Handle(
        CreateStaffDocumentCommand command,
        CancellationToken ct
    )
    {
        var req = command.Request;
        var staffId = _idEncryption.TryDecrypt(req.StaffMemberId);
        if (!staffId.HasValue || staffId == Guid.Empty)
        {
            return Error.Validation("InvalidId", "Invalid staff member ID.");
        }

        var staff = await _staffRepository.GetByIdAsync(staffId.Value, ct);
        if (staff is null)
        {
            return Error.NotFound("StaffNotFound", "Staff member not found.");
        }

        var accessError = await HrmsBranchScopeHelper.EnsureCanAccessLoadedStaffAsync(
            staff,
            _scopeResolver,
            _currentUser,
            ct,
            "Operational branch scope denies adding documents for this staff member."
        );
        if (accessError is not null)
        {
            return accessError;
        }

        if (!Enum.TryParse<StaffDocumentType>(req.DocumentType, true, out var documentType))
        {
            documentType = StaffDocumentType.Other;
        }

        var doc = new StaffDocument
        {
            StaffMemberId = staff.Id,
            TenantId = staff.TenantId,
            DocumentType = documentType,
            Title = req.Title.Trim(),
            DocumentMediaId = req.DocumentMediaId.Trim(),
            FileName = req.FileName.Trim(),
            FileSize = req.FileSize,
            MimeType = req.MimeType,
            IssueDate = req.IssueDate,
            ExpiryDate = req.ExpiryDate,
            IsConfidential = req.IsConfidential,
            Notes = req.Notes,
        };

        await _documentRepository.AddAsync(doc, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        var dto = doc.ToResponse(_ids);
        return Result.Success(dto);
    }
}
