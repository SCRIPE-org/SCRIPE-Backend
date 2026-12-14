using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Finance.Application.Abstractions;
using Finance.Application.Authorization;
using Finance.Application.DTOs;
using Finance.Domain.Entities;
using Finance.Domain.Expenses;
using Finance.Domain.Interfaces;

namespace Finance.Application.Commands;

/// <summary>Authorizes, validates, stores, and downloads private expense receipt attachments.</summary>
public sealed record GetExpenseAttachmentFileQuery(string ExpenseId, string AttachmentId)
    : IQuery<Result<ExpenseAttachmentFileDownload>>, IRequireFeature
{
    public string RequiredFeatureName => "Finance.Enabled";
}

/// <summary>Authorized binary stream payload for an expense attachment download.</summary>
public sealed record ExpenseAttachmentFileDownload(
    Stream Stream,
    string ContentType,
    string FileName
);

public sealed partial class ExpenseAttachmentCommandHandlers
    : IRequestHandler<UploadExpenseAttachmentCommand, Result<ExpenseAttachmentResponse>>,
        IRequestHandler<DeleteExpenseAttachmentCommand, Result>,
        IRequestHandler<GetExpenseAttachmentFileQuery, Result<ExpenseAttachmentFileDownload>>
{
    private const long MaxFileSizeBytes = 10L * 1024L * 1024L;
    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".pdf", ".doc", ".docx", ".xls", ".xlsx", ".png", ".jpg", ".jpeg", ".webp", ".txt",
    };

    private readonly IExpenseRepository _expenses;
    private readonly IIdEncryptionService _ids;
    private readonly IFinanceUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;
    private readonly FinanceOperationalScopeGuard _scope;
    private readonly IFileService? _fileService;
    private readonly IMediaFileRegistrar? _mediaFileRegistrar;

    public ExpenseAttachmentCommandHandlers(
        IExpenseRepository expenses,
        IIdEncryptionService ids,
        IFinanceUnitOfWork unitOfWork,
        ILocalizer localizer,
        ICurrentUser currentUser,
        FinanceOperationalScopeGuard scope,
        IFileService? fileService = null,
        IMediaFileRegistrar? mediaFileRegistrar = null
    )
    {
        _expenses = expenses;
        _ids = ids;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _currentUser = currentUser;
        _scope = scope;
        _fileService = fileService;
        _mediaFileRegistrar = mediaFileRegistrar;
    }

    public async Task<Result<ExpenseAttachmentResponse>> Handle(
        UploadExpenseAttachmentCommand request,
        CancellationToken ct
    )
    {
        if (!_currentUser.IsAuthenticated)
            return Error.Unauthorized(ErrorCodes.Unauthorized, _l["finance.permissionDenied"]);

        var hasPerm =
            _currentUser.IsSuperAdmin
            || _currentUser.HasPermission("finance.expenses.update")
            || _currentUser.HasPermission("finance.expenses.create");
        if (!hasPerm)
            return Error.Forbidden(ErrorCodes.Forbidden, _l["finance.permissionDenied"]);

        var tenantId = _currentUser.EffectiveTenantId ?? _currentUser.TenantId;
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty)
            return Error.Validation(ErrorCodes.InvalidFormat, _l["finance.tenantRequired"]);

        var expenseId = _ids.TryDecrypt(request.ExpenseId ?? string.Empty);
        if (!expenseId.HasValue || expenseId == Guid.Empty)
            return Error.Validation(ErrorCodes.InvalidFormat, _l["finance.invalidId"]);

        var expense = await _expenses.GetByIdAsync(expenseId.Value, ct);
        if (expense is null || expense.TenantId != tenantId.Value || expense.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, _l["entity.notFound", _l["entities.expense"]]);

        var scopeCheck = await _scope.EnsureCanAccessScopeAsync(
            tenantId.Value, expense.BranchId, null, expense.DepartmentId, null, null, ct
        );
        if (!scopeCheck.IsSuccess)
            return scopeCheck.Error;

        if (!expense.CanEdit)
            return Error.Conflict(ErrorCodes.OperationConflict, _l["finance.expenseImmutable"]);

        var ext = Path.GetExtension(request.FileName ?? string.Empty);
        if (string.IsNullOrWhiteSpace(ext) || !AllowedExtensions.Contains(ext))
            return Error.Validation(ErrorCodes.InvalidFormat, _l["finance.expenseAttachmentInvalidType"]);

        if (request.FileSize <= 0 || request.FileSize > MaxFileSizeBytes)
            return Error.Validation(ErrorCodes.InvalidFormat, _l["finance.expenseAttachmentSizeLimit"]);

        if (_fileService is null)
            return Error.Problem("FileServiceUnavailable", "File storage service is not available.");

        var safeOriginalName = Path.GetFileName(request.FileName!.Trim());
        string savedPath;
        try
        {
            savedPath = await _fileService.SaveFileAsync(
                request.FileStream,
                safeOriginalName,
                "finance-expense-doc",
                preferredFileName: null,
                cancellationToken: ct
            );
        }
        catch (InvalidOperationException ex)
        {
            return Error.Validation(ErrorCodes.ValidationFailed, ex.Message);
        }

        var contentType = !string.IsNullOrWhiteSpace(request.ContentType)
            ? request.ContentType.Trim()
            : _fileService.GetContentType(ext);

        if (_mediaFileRegistrar is not null)
        {
            await _mediaFileRegistrar.RegisterAsync(
                new MediaFileRegistration(
                    Name: Path.GetFileNameWithoutExtension(safeOriginalName),
                    FileName: Path.GetFileName(savedPath),
                    ContentType: contentType,
                    Size: request.FileSize,
                    StoragePath: savedPath,
                    PublicUrl: savedPath,
                    TenantId: tenantId.Value,
                    Owner: new MediaFileOwner(FinanceEntityTypeCatalog.ExpenseKey, expense.Id)
                ),
                ct
            );
        }

        var title = string.IsNullOrWhiteSpace(request.Title)
            ? Path.GetFileNameWithoutExtension(safeOriginalName)
            : request.Title.Trim();
        if (title.Length > 200)
            title = title[..200];

        var attachment = new ExpenseAttachment
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId.Value,
            ExpenseId = expense.Id,
            LegalEntityId = expense.LegalEntityId,
            Title = title,
            FileName = safeOriginalName.Length > 255 ? safeOriginalName[..255] : safeOriginalName,
            ContentType = contentType.Length > 120 ? contentType[..120] : contentType,
            FileSize = request.FileSize,
            DocumentMediaId = savedPath,
            Notes = FinanceHandlerSupport.NormalizeOptional(request.Notes, 500),
        };

        await _expenses.AddAttachmentAsync(attachment, ct);
        await _expenses.AddHistoryAsync(
            new ExpenseHistory
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId.Value,
                ExpenseId = expense.Id,
                LegalEntityId = expense.LegalEntityId,
                Action = "AttachmentAdded",
                FromStatus = expense.Status,
                ToStatus = expense.Status,
                ActorUserId = _currentUser.Id,
                ActorDisplayName = _currentUser.Username ?? _currentUser.Id?.ToString(),
                Notes = attachment.FileName,
                OccurredAtUtc = DateTime.UtcNow,
            },
            ct
        );

        await _unitOfWork.SaveChangesAsync(ct);

        return Result<ExpenseAttachmentResponse>.Success(
            new ExpenseAttachmentResponse(
                _ids.Encrypt(attachment.Id),
                attachment.Title,
                attachment.FileName,
                attachment.ContentType,
                attachment.FileSize,
                attachment.Notes,
                attachment.CreatedAt
            )
        );
    }

    public async Task<Result> Handle(DeleteExpenseAttachmentCommand request, CancellationToken ct)
    {
        var tenant = FinanceHandlerSupport.RequireTenantAndPermission(_currentUser, "finance.expenses.update", _l);
        if (!tenant.IsSuccess)
            return tenant.Error;

        var expenseId = _ids.TryDecrypt(request.ExpenseId ?? string.Empty);
        var attachmentId = _ids.TryDecrypt(request.AttachmentId ?? string.Empty);
        if (!expenseId.HasValue || expenseId == Guid.Empty || !attachmentId.HasValue || attachmentId == Guid.Empty)
            return Error.Validation(ErrorCodes.InvalidFormat, _l["finance.invalidId"]);

        var expense = await _expenses.GetByIdAsync(expenseId.Value, ct);
        if (expense is null || expense.TenantId != tenant.Value || expense.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, _l["entity.notFound", _l["entities.expense"]]);

        var scopeCheck = await _scope.EnsureCanAccessScopeAsync(
            tenant.Value, expense.BranchId, null, expense.DepartmentId, null, null, ct
        );
        if (!scopeCheck.IsSuccess)
            return scopeCheck.Error;

        if (!expense.CanEdit)
            return Error.Conflict(ErrorCodes.OperationConflict, _l["finance.expenseImmutable"]);

        var attachment = await _expenses.GetAttachmentByIdAsync(tenant.Value, expense.Id, attachmentId.Value, ct);
        if (attachment is null)
            return Error.NotFound(ErrorCodes.NotFound, _l["entity.notFound", _l["entities.expenseAttachment"]]);

        _expenses.RemoveAttachment(attachment);
        await _expenses.AddHistoryAsync(
            new ExpenseHistory
            {
                Id = Guid.NewGuid(),
                TenantId = tenant.Value,
                ExpenseId = expense.Id,
                LegalEntityId = expense.LegalEntityId,
                Action = "AttachmentRemoved",
                FromStatus = expense.Status,
                ToStatus = expense.Status,
                ActorUserId = _currentUser.Id,
                ActorDisplayName = _currentUser.Username ?? _currentUser.Id?.ToString(),
                Notes = attachment.FileName,
                OccurredAtUtc = DateTime.UtcNow,
            },
            ct
        );

        await _unitOfWork.SaveChangesAsync(ct);

        if (_fileService is not null)
            await _fileService.DeleteFileAsync(attachment.DocumentMediaId, ct);

        return Result.Success();
    }
}
