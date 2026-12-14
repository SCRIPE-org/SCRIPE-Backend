using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;

namespace Finance.Application.Commands;

public sealed partial class ExpenseAttachmentCommandHandlers
{
    public async Task<Result<ExpenseAttachmentFileDownload>> Handle(
        GetExpenseAttachmentFileQuery request,
        CancellationToken ct
    )
    {
        var tenant = FinanceHandlerSupport.RequireTenantAndPermission(_currentUser, "finance.expenses.view", _l);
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

        var attachment = await _expenses.GetAttachmentByIdAsync(tenant.Value, expense.Id, attachmentId.Value, ct);
        if (attachment is null || _fileService is null)
            return Error.NotFound(ErrorCodes.NotFound, _l["entity.notFound", _l["entities.expenseAttachment"]]);

        var loaded = await _fileService.LoadFileAsync(attachment.DocumentMediaId, ct);
        if (loaded is null)
            return Error.NotFound(ErrorCodes.NotFound, _l["entity.notFound", _l["entities.expenseAttachment"]]);

        return new ExpenseAttachmentFileDownload(
            new MemoryStream(loaded.Content, writable: false),
            attachment.ContentType,
            attachment.FileName
        );
    }
}
