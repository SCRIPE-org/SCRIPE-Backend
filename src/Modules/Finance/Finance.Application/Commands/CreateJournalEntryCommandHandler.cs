using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Finance.Application.Abstractions;
using Finance.Application.Authorization;
using Finance.Domain.Accounting;
using Finance.Domain.Entities;
using Finance.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Finance.Application.Commands;

/// <summary>Creates a balanced draft journal entry scoped to tenant, legal entity, and open period.</summary>
public sealed class CreateJournalEntryCommandHandler
    : IRequestHandler<CreateJournalEntryCommand, Result<string>>
{
    private readonly IJournalEntryRepository _journals;
    private readonly IAccountingPeriodRepository _periods;
    private readonly IAccountingAccountRepository _accounts;
    private readonly IIdEncryptionService _ids;
    private readonly IFinanceUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;
    private readonly ILegalEntityReader _legalEntities;
    private readonly FinanceOperationalScopeGuard _scope;
    private readonly IBranchReader? _branches;
    private readonly IDepartmentReader? _departments;

    public CreateJournalEntryCommandHandler(
        IJournalEntryRepository journals,
        IAccountingPeriodRepository periods,
        IAccountingAccountRepository accounts,
        IIdEncryptionService ids,
        IFinanceUnitOfWork unitOfWork,
        ILocalizer localizer,
        ICurrentUser currentUser,
        ILegalEntityReader legalEntities,
        FinanceOperationalScopeGuard scope,
        IBranchReader? branches = null,
        IDepartmentReader? departments = null
    )
    {
        _journals = journals;
        _periods = periods;
        _accounts = accounts;
        _ids = ids;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _currentUser = currentUser;
        _legalEntities = legalEntities;
        _scope = scope;
        _branches = branches;
        _departments = departments;
    }

    public async Task<Result<string>> Handle(CreateJournalEntryCommand request, CancellationToken ct)
    {
        var tenant = FinanceHandlerSupport.RequireTenantAndPermission(
            _currentUser,
            "finance.journals.create",
            _l
        );
        if (!tenant.IsSuccess)
            return tenant.Error;
        if (!await _scope.HasTenantWideScopeAsync(tenant.Value, ct))
            return Error.Forbidden(ErrorCodes.Forbidden, _l["finance.permissionDenied"]);

        var legalId = _ids.TryDecrypt(request.LegalEntityId ?? string.Empty);
        if (!legalId.HasValue || legalId == Guid.Empty)
            return Error.Validation(ErrorCodes.InvalidFormat, _l["finance.accountLegalIdInvalid"]);

        var legalEntity = await _legalEntities.GetByIdAsync(tenant.Value, legalId.Value, ct);
        if (!legalEntity.IsSuccess || !legalEntity.Value.IsActive)
            return Error.NotFound(ErrorCodes.NotFound, _l["finance.accountLegalEntityInvalid"]);

        var source = JournalEntryCommandSupport.NormalizeSource(
            request.SourceModule,
            request.SourceReference,
            _l
        );
        if (!source.IsSuccess)
            return source.Error;

        var entryId = Guid.NewGuid();
        var validated = await JournalEntryCommandSupport.ValidateAndBuildLinesAsync(
            _periods,
            _accounts,
            _ids,
            _l,
            tenant.Value,
            legalId.Value,
            request.AccountingPeriodId,
            request.EntryNumber,
            request.EntryDate,
            request.Description,
            request.CurrencyCode,
            request.Reference,
            request.Lines,
            entryId,
            _branches,
            _departments,
            ct
        );
        if (!validated.IsSuccess)
            return validated.Error;

        var number = request.EntryNumber.Trim().ToUpperInvariant();
        if (await _journals.ExistsByNumberAsync(tenant.Value, legalId.Value, number, null, ct))
            return Error.Conflict(ErrorCodes.OperationConflict, _l["finance.journalNumberConflict"]);

        if (
            source.Value.Module is not null
            && source.Value.Reference is not null
            && await _journals.ExistsPostedBySourceAsync(
                tenant.Value,
                legalId.Value,
                source.Value.Module,
                source.Value.Reference,
                null,
                ct
            )
        )
        {
            return Error.Conflict(ErrorCodes.OperationConflict, _l["finance.journalDuplicateSource"]);
        }

        var entry = new JournalEntry
        {
            Id = entryId,
            TenantId = tenant.Value,
            LegalEntityId = legalId.Value,
            AccountingPeriodId = validated.Value.PeriodId,
            EntryNumber = number,
            EntryDate = request.EntryDate,
            Description = request.Description.Trim(),
            CurrencyCode = request.CurrencyCode.Trim().ToUpperInvariant(),
            Reference = FinanceHandlerSupport.NormalizeOptional(request.Reference, 120),
            SourceModule = source.Value.Module,
            SourceReference = source.Value.Reference,
            Status = JournalEntryStatus.Draft,
            TotalDebit = validated.Value.TotalDebit,
            TotalCredit = validated.Value.TotalCredit,
        };

        await _journals.AddAsync(entry, ct);
        await _journals.AddLinesAsync(validated.Value.Lines, ct);

        try
        {
            await _unitOfWork.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex)
            when (_unitOfWork.IsUniqueConstraintViolation(ex, FinanceUniqueConstraint.JournalEntryNumber))
        {
            _unitOfWork.DiscardTrackedChangesAfterFailedSave();
            return Error.Conflict(ErrorCodes.OperationConflict, _l["finance.journalNumberConflict"]);
        }

        return _ids.Encrypt(entry.Id);
    }
}
