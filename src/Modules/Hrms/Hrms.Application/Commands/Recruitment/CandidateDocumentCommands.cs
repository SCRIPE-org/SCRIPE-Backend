using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Core.Application.Localization;
using FluentValidation;
using Hrms.Application.Abstractions;
using Hrms.Application.DTOs;
using Hrms.Application.Services;
using Hrms.Domain.Entities;
using Hrms.Domain.Enums;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Commands.Recruitment;

// ═══════════════════════════════════════════════════════════════════════════
//  Upload Candidate Document
// ═══════════════════════════════════════════════════════════════════════════

public sealed record UploadCandidateDocumentCommand(
    string CandidateId,
    Stream FileStream,
    string FileName,
    long FileSize,
    string? ContentType = null,
    CandidateDocumentType DocumentType = CandidateDocumentType.CV,
    string? Title = null,
    string? Notes = null
) : ICommand<CandidateDocumentResponse>, IInvalidatesCache, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Hrms.Enabled";
    public string[] CachePrefixesToInvalidate => ["Candidates:"];
}

public sealed class UploadCandidateDocumentCommandValidator
    : AbstractValidator<UploadCandidateDocumentCommand>
{
    private static readonly string[] AllowedExtensions =
    [
        ".pdf",
        ".doc",
        ".docx",
        ".png",
        ".jpg",
        ".jpeg",
        ".txt",
    ];
    public const long MaxFileSizeBytes = 10L * 1024L * 1024L;

    public UploadCandidateDocumentCommandValidator()
    {
        RuleFor(x => x.CandidateId).NotEmpty().WithMessage("Candidate ID is required.");
        RuleFor(x => x.FileName)
            .NotEmpty()
            .WithMessage("File name is required.")
            .MaximumLength(260)
            .WithMessage("File name cannot exceed 260 characters.")
            .Must(name => AllowedExtensions.Contains(Path.GetExtension(name).ToLowerInvariant()))
            .WithMessage(
                "Unsupported file extension. Allowed: .pdf, .doc, .docx, .png, .jpg, .jpeg, .txt."
            );
        RuleFor(x => x.FileSize)
            .GreaterThan(0)
            .WithMessage("Uploaded file cannot be empty.")
            .LessThanOrEqualTo(MaxFileSizeBytes)
            .WithMessage("File size must not exceed 10 MB.");
        RuleFor(x => x.DocumentType).IsInEnum().WithMessage("Invalid document type.");
        RuleFor(x => x.Title).MaximumLength(200).When(x => !string.IsNullOrWhiteSpace(x.Title));
        RuleFor(x => x.Notes).MaximumLength(1000).When(x => !string.IsNullOrWhiteSpace(x.Notes));
    }
}

public sealed class UploadCandidateDocumentCommandHandler
    : IRequestHandler<UploadCandidateDocumentCommand, Result<CandidateDocumentResponse>>
{
    private static readonly HashSet<string> AllowedExtensions = new(
        StringComparer.OrdinalIgnoreCase
    )
    {
        ".pdf",
        ".doc",
        ".docx",
        ".png",
        ".jpg",
        ".jpeg",
        ".txt",
    };

    private const long MaxFileSizeBytes = 10L * 1024L * 1024L;

    private readonly ICandidateRepository _candidateRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IHrmsUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;
    private readonly IFileService? _fileService;
    private readonly IMediaFileRegistrar? _mediaFileRegistrar;

    public UploadCandidateDocumentCommandHandler(
        ICandidateRepository candidateRepository,
        IIdEncryptionService idEncryption,
        IHrmsUnitOfWork unitOfWork,
        ILocalizer localizer,
        ICurrentUser currentUser,
        IFileService? fileService = null,
        IMediaFileRegistrar? mediaFileRegistrar = null
    )
    {
        _candidateRepository = candidateRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _currentUser = currentUser;
        _fileService = fileService;
        _mediaFileRegistrar = mediaFileRegistrar;
    }

    public async Task<Result<CandidateDocumentResponse>> Handle(
        UploadCandidateDocumentCommand request,
        CancellationToken ct
    )
    {
        var candidateId = _idEncryption.TryDecrypt(request.CandidateId);
        if (candidateId is null || candidateId == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = "Candidate" }]
            );
        }

        var candidate = await _candidateRepository.GetByIdAsync(candidateId.Value, ct);
        if (candidate == null || candidate.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, "Candidate not found.");
        }

        if (_currentUser.TenantId.HasValue)
        {
            if (candidate.TenantId != _currentUser.TenantId)
            {
                return Error.Forbidden(
                    ErrorCodes.TenantAccessDenied,
                    "Cross-tenant access forbidden."
                );
            }
        }
        else if (!_currentUser.IsSuperAdmin)
        {
            return Error.Forbidden(ErrorCodes.TenantAccessDenied, "Cross-tenant access forbidden.");
        }

        var ext = Path.GetExtension(request.FileName ?? string.Empty);
        if (string.IsNullOrWhiteSpace(ext) || !AllowedExtensions.Contains(ext))
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "Unsupported file extension. Allowed: .pdf, .doc, .docx, .png, .jpg, .jpeg, .txt."
            );
        }

        if (request.FileSize <= 0 || request.FileSize > MaxFileSizeBytes)
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "File size must be greater than 0 and at most 10 MB."
            );
        }

        if (_fileService is null)
        {
            return Error.Problem(
                "FileServiceUnavailable",
                "File storage service is not available."
            );
        }

        var safeOriginalName = Path.GetFileName(request.FileName!.Trim());
        string savedPath;
        try
        {
            savedPath = await _fileService.SaveFileAsync(
                request.FileStream,
                safeOriginalName,
                "hrms-candidate-doc",
                preferredFileName: null,
                cancellationToken: ct
            );
        }
        catch (InvalidOperationException ex)
        {
            return Error.Validation(ErrorCodes.ValidationFailed, ex.Message);
        }

        var resolvedContentType = !string.IsNullOrWhiteSpace(request.ContentType)
            ? request.ContentType.Trim()
            : _fileService.GetContentType(ext);

        if (_mediaFileRegistrar is not null)
        {
            await _mediaFileRegistrar.RegisterAsync(
                new MediaFileRegistration(
                    Name: Path.GetFileNameWithoutExtension(safeOriginalName),
                    FileName: Path.GetFileName(savedPath),
                    ContentType: resolvedContentType,
                    Size: request.FileSize,
                    StoragePath: savedPath,
                    PublicUrl: savedPath,
                    TenantId: candidate.TenantId,
                    Owner: new MediaFileOwner("hrms.candidate", candidate.Id)
                ),
                ct
            );
        }

        var title = string.IsNullOrWhiteSpace(request.Title)
            ? Path.GetFileNameWithoutExtension(safeOriginalName)
            : request.Title.Trim();

        var doc = new CandidateDocument
        {
            Id = Guid.NewGuid(),
            TenantId = candidate.TenantId,
            CandidateId = candidate.Id,
            DocumentType = request.DocumentType,
            Title = title,
            DocumentMediaId = savedPath,
            FileName = safeOriginalName,
            FileSize = request.FileSize,
            MimeType = resolvedContentType,
            Notes = request.Notes?.Trim(),
        };

        await _candidateRepository.AddDocumentAsync(doc, ct);

        await _candidateRepository.AddActivityAsync(
            new CandidateActivity
            {
                Id = Guid.NewGuid(),
                TenantId = candidate.TenantId,
                CandidateId = candidate.Id,
                ActivityType = "DocumentUploaded",
                PreviousStatus = candidate.Status,
                NewStatus = candidate.Status,
                Summary = $"Uploaded {doc.DocumentType} document '{doc.Title}'.",
                Details = doc.FileName,
                PerformedByUserId = _currentUser.Id,
                PerformedByName = _currentUser.Username,
                OccurredAtUtc = DateTime.UtcNow,
            },
            ct
        );

        await _unitOfWork.SaveChangesAsync(ct);

        return CandidateProjectionHelper.ToDocumentResponse(doc, _idEncryption);
    }
}

// ═══════════════════════════════════════════════════════════════════════════
//  Create Document Download Session
// ═══════════════════════════════════════════════════════════════════════════

public sealed record CreateCandidateDocumentDownloadSessionCommand(
    string CandidateId,
    string DocumentId
)
    : ICommand<CandidateDocumentDownloadSessionResponse>,
        IRequireFeature,
        IIdempotentCommand,
        IContainsSecretsInResponse
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

public sealed class CreateCandidateDocumentDownloadSessionCommandHandler
    : IRequestHandler<
        CreateCandidateDocumentDownloadSessionCommand,
        Result<CandidateDocumentDownloadSessionResponse>
    >
{
    private readonly ICandidateRepository _candidateRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IDownloadService _downloadService;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;

    public CreateCandidateDocumentDownloadSessionCommandHandler(
        ICandidateRepository candidateRepository,
        IIdEncryptionService idEncryption,
        IDownloadService downloadService,
        ILocalizer localizer,
        ICurrentUser currentUser
    )
    {
        _candidateRepository = candidateRepository;
        _idEncryption = idEncryption;
        _downloadService = downloadService;
        _l = localizer;
        _currentUser = currentUser;
    }

    public async Task<Result<CandidateDocumentDownloadSessionResponse>> Handle(
        CreateCandidateDocumentDownloadSessionCommand request,
        CancellationToken ct
    )
    {
        var candidateId = _idEncryption.TryDecrypt(request.CandidateId);
        if (candidateId is null || candidateId == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = "Candidate" }]
            );
        }

        var documentId = _idEncryption.TryDecrypt(request.DocumentId);
        if (documentId is null || documentId == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = "Document" }]
            );
        }

        var candidate = await _candidateRepository.GetByIdAsync(candidateId.Value, ct);
        if (candidate == null || candidate.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, "Candidate not found.");
        }

        if (_currentUser.TenantId.HasValue)
        {
            if (candidate.TenantId != _currentUser.TenantId)
            {
                return Error.Forbidden(
                    ErrorCodes.TenantAccessDenied,
                    "Cross-tenant access forbidden."
                );
            }
        }
        else if (!_currentUser.IsSuperAdmin)
        {
            return Error.Forbidden(ErrorCodes.TenantAccessDenied, "Cross-tenant access forbidden.");
        }

        var doc = await _candidateRepository.GetDocumentByIdAsync(documentId.Value, ct);
        if (doc == null || doc.IsDeleted || doc.CandidateId != candidate.Id)
        {
            return Error.NotFound(ErrorCodes.NotFound, "Candidate document not found.");
        }

        var expiration = TimeSpan.FromMinutes(10);
        var sessionId = await _downloadService.CreateDownloadSessionAsync(
            doc.DocumentMediaId,
            expiration,
            ct
        );
        var downloadUrl = $"/api/v1/downloads/session/{sessionId}";

        return new CandidateDocumentDownloadSessionResponse(
            SessionId: sessionId,
            DownloadUrl: downloadUrl,
            ExpiresAt: DateTime.UtcNow.Add(expiration)
        );
    }
}

// ═══════════════════════════════════════════════════════════════════════════
//  Delete Candidate Document
// ═══════════════════════════════════════════════════════════════════════════

public sealed record DeleteCandidateDocumentCommand(string CandidateId, string DocumentId)
    : ICommand,
        IInvalidatesCache,
        IRequireFeature,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Hrms.Enabled";
    public string[] CachePrefixesToInvalidate => ["Candidates:"];
}

public sealed class DeleteCandidateDocumentCommandHandler
    : IRequestHandler<DeleteCandidateDocumentCommand, Result>
{
    private readonly ICandidateRepository _candidateRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IHrmsUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;

    public DeleteCandidateDocumentCommandHandler(
        ICandidateRepository candidateRepository,
        IIdEncryptionService idEncryption,
        IHrmsUnitOfWork unitOfWork,
        ILocalizer localizer,
        ICurrentUser currentUser
    )
    {
        _candidateRepository = candidateRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _currentUser = currentUser;
    }

    public async Task<Result> Handle(DeleteCandidateDocumentCommand request, CancellationToken ct)
    {
        var candidateId = _idEncryption.TryDecrypt(request.CandidateId);
        if (candidateId is null || candidateId == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = "Candidate" }]
            );
        }

        var documentId = _idEncryption.TryDecrypt(request.DocumentId);
        if (documentId is null || documentId == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = "Document" }]
            );
        }

        var candidate = await _candidateRepository.GetByIdAsync(candidateId.Value, ct);
        if (candidate == null || candidate.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, "Candidate not found.");
        }

        if (_currentUser.TenantId.HasValue)
        {
            if (candidate.TenantId != _currentUser.TenantId)
            {
                return Error.Forbidden(
                    ErrorCodes.TenantAccessDenied,
                    "Cross-tenant access forbidden."
                );
            }
        }
        else if (!_currentUser.IsSuperAdmin)
        {
            return Error.Forbidden(ErrorCodes.TenantAccessDenied, "Cross-tenant access forbidden.");
        }

        var doc = await _candidateRepository.GetDocumentByIdAsync(documentId.Value, ct);
        if (doc == null || doc.IsDeleted || doc.CandidateId != candidate.Id)
        {
            return Error.NotFound(ErrorCodes.NotFound, "Candidate document not found.");
        }

        _candidateRepository.DeleteDocument(doc);

        await _candidateRepository.AddActivityAsync(
            new CandidateActivity
            {
                Id = Guid.NewGuid(),
                TenantId = candidate.TenantId,
                CandidateId = candidate.Id,
                ActivityType = "DocumentDeleted",
                PreviousStatus = candidate.Status,
                NewStatus = candidate.Status,
                Summary = $"Removed {doc.DocumentType} document '{doc.Title}'.",
                Details = doc.FileName,
                PerformedByUserId = _currentUser.Id,
                PerformedByName = _currentUser.Username,
                OccurredAtUtc = DateTime.UtcNow,
            },
            ct
        );

        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}

// ═══════════════════════════════════════════════════════════════════════════
//  Stream Authenticated Candidate Document Download
// ═══════════════════════════════════════════════════════════════════════════

public sealed record CandidateDocumentFileResponse(
    Stream Stream,
    string ContentType,
    string FileName
);

public sealed record GetCandidateDocumentFileQuery(string CandidateId, string DocumentId)
    : IQuery<Result<CandidateDocumentFileResponse>>,
        IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
}

public sealed class GetCandidateDocumentFileQueryHandler
    : IRequestHandler<GetCandidateDocumentFileQuery, Result<CandidateDocumentFileResponse>>
{
    private readonly ICandidateRepository _candidateRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IDownloadService _downloadService;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;

    public GetCandidateDocumentFileQueryHandler(
        ICandidateRepository candidateRepository,
        IIdEncryptionService idEncryption,
        IDownloadService downloadService,
        ILocalizer localizer,
        ICurrentUser currentUser
    )
    {
        _candidateRepository = candidateRepository;
        _idEncryption = idEncryption;
        _downloadService = downloadService;
        _l = localizer;
        _currentUser = currentUser;
    }

    public async Task<Result<CandidateDocumentFileResponse>> Handle(
        GetCandidateDocumentFileQuery request,
        CancellationToken ct
    )
    {
        var candidateId = _idEncryption.TryDecrypt(request.CandidateId);
        if (candidateId is null || candidateId == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = "Candidate" }]
            );
        }

        var documentId = _idEncryption.TryDecrypt(request.DocumentId);
        if (documentId is null || documentId == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = "Document" }]
            );
        }

        var candidate = await _candidateRepository.GetByIdAsync(candidateId.Value, ct);
        if (candidate == null || candidate.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, "Candidate not found.");
        }

        if (_currentUser.TenantId.HasValue)
        {
            if (candidate.TenantId != _currentUser.TenantId)
            {
                return Error.Forbidden(
                    ErrorCodes.TenantAccessDenied,
                    "Cross-tenant access forbidden."
                );
            }
        }
        else if (!_currentUser.IsSuperAdmin)
        {
            return Error.Forbidden(ErrorCodes.TenantAccessDenied, "Cross-tenant access forbidden.");
        }

        var doc = await _candidateRepository.GetDocumentByIdAsync(documentId.Value, ct);
        if (doc == null || doc.IsDeleted || doc.CandidateId != candidate.Id)
        {
            return Error.NotFound(ErrorCodes.NotFound, "Candidate document not found.");
        }

        var info = await _downloadService.GetDownloadInfoAsync(doc.DocumentMediaId, ct);
        if (info is null)
        {
            return Error.NotFound(ErrorCodes.NotFound, "Candidate document file not found.");
        }

        var stream = await _downloadService.GetFileStreamAsync(doc.DocumentMediaId, ct: ct);
        if (stream is null)
        {
            return Error.NotFound(ErrorCodes.NotFound, "Candidate document file stream not found.");
        }

        var fileName = string.IsNullOrWhiteSpace(doc.FileName) ? info.FileName : doc.FileName;
        var contentType = string.IsNullOrWhiteSpace(doc.MimeType) ? info.ContentType : doc.MimeType;

        return new CandidateDocumentFileResponse(stream, contentType, fileName);
    }
}
