using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Finance.Application.Abstractions;
using Finance.Application.Authorization;
using Finance.Application.DTOs;
using Finance.Domain.Entities;
using Finance.Domain.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Finance.Application.Commands;

/// <summary>
/// Records a manual or external payment fact; no gateway capture or settlement is implied.
/// </summary>
public sealed partial class RecordExternalPaymentCommandHandler
    : IRequestHandler<RecordExternalPaymentCommand, Result<RecordedPaymentResponse>>
{
    private const string Permission = "finance.payments.create";

    private readonly IRecordedPaymentRepository _payments;
    private readonly IFinanceUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _ids;
    private readonly IContactReader _contacts;
    private readonly FinanceOperationalScopeGuard _scope;
    private readonly ILocalizer _l;
    private readonly ILogger<RecordExternalPaymentCommandHandler> _logger;
    private readonly IEntityTypeRegistry? _entityTypes;
    private readonly IBranchReader? _branches;
    private readonly ISiteReader? _sites;
    private readonly IDepartmentReader? _departments;

    [ActivatorUtilitiesConstructor]
    public RecordExternalPaymentCommandHandler(
        IRecordedPaymentRepository payments,
        IFinanceUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IIdEncryptionService ids,
        IContactReader contacts,
        FinanceOperationalScopeGuard scope,
        ILocalizer localizer,
        ILogger<RecordExternalPaymentCommandHandler> logger,
        IEntityTypeRegistry? entityTypes = null,
        IBranchReader? branches = null,
        ISiteReader? sites = null,
        IDepartmentReader? departments = null
    )
    {
        _payments = payments;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _ids = ids;
        _contacts = contacts;
        _scope = scope;
        _l = localizer;
        _logger = logger;
        _entityTypes = entityTypes;
        _branches = branches;
        _sites = sites;
        _departments = departments;
    }

    public RecordExternalPaymentCommandHandler(
        IRecordedPaymentRepository payments,
        IFinanceUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IIdEncryptionService ids,
        IContactReader contacts,
        FinanceOperationalScopeGuard scope,
        ILocalizer localizer,
        ILogger<RecordExternalPaymentCommandHandler> logger
    )
        : this(
            payments,
            unitOfWork,
            currentUser,
            ids,
            contacts,
            scope,
            localizer,
            logger,
            null,
            null,
            null,
            null
        ) { }

    public async Task<Result<RecordedPaymentResponse>> Handle(
        RecordExternalPaymentCommand request,
        CancellationToken ct
    )
    {
        var tenant = FinanceHandlerSupport.RequireTenantAndPermission(_currentUser, Permission, _l);
        if (!tenant.IsSuccess)
            return tenant.Error;
        if (!_currentUser.Id.HasValue)
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, _l["finance.actorRequired"]);

        var idempotencyKey = FinanceHandlerSupport.NormalizeIdempotencyKey(
            request.IdempotencyKey,
            _l
        );
        if (!idempotencyKey.IsSuccess)
            return idempotencyKey.Error;
        if (request.Amount <= 0m)
            return Error.Validation(ErrorCodes.Range, _l["finance.paymentAmountPositive"]);
        if (!FinanceHandlerSupport.FitsFinanceDecimalStorage(request.Amount))
            return Error.Validation(ErrorCodes.InvalidFormat, _l["finance.amountPrecisionInvalid"]);

        var existing = await _payments.GetByIdempotencyKeyAsync(idempotencyKey.Value, ct);
        var payer = await FinanceHandlerSupport.ResolveContactAsync(
            tenant.Value,
            request.PayerContactId,
            _ids,
            _contacts,
            _l,
            ct
        );
        if (!payer.IsSuccess)
            return payer.Error;

        var references = FinanceHandlerSupport.ResolveReferences(
            request.ReservationId,
            null,
            request.SchedulableResourceId,
            request.FacilityResourceProfileId,
            _ids,
            _l
        );
        if (!references.IsSuccess)
            return references.Error;

        if (
            references.Value.SchedulableResourceId.HasValue
            && !references.Value.FacilityResourceProfileId.HasValue
        )
            return Error.Validation(ErrorCodes.Required, _l["finance.resourceProfileRequired"]);

        var scopeMeta = await FinanceHandlerSupport.ResolveScopeMetadataAsync(
            tenant.Value,
            request.ScopeLevel,
            request.BranchId,
            request.SiteId,
            request.DepartmentId,
            references.Value.FacilityResourceProfileId,
            request.SourceEntityTypeKey,
            request.SourceEntityId,
            _ids,
            _entityTypes,
            _branches,
            _sites,
            _departments,
            _l,
            ct
        );
        if (!scopeMeta.IsSuccess)
            return scopeMeta.Error;

        var scopeResult = await _scope.EnsureCanAccessScopeAsync(
            tenant.Value,
            scopeMeta.Value.BranchId,
            scopeMeta.Value.SiteId,
            scopeMeta.Value.DepartmentId,
            references.Value.FacilityResourceProfileId,
            references.Value.SchedulableResourceId,
            ct
        );
        if (!scopeResult.IsSuccess)
            return scopeResult.Error;

        var currency = FinanceHandlerSupport.NormalizeCurrency(request.CurrencyCode, _l);
        if (!currency.IsSuccess)
            return currency.Error;
        if (!Enum.IsDefined(request.Method))
            return Error.Validation(ErrorCodes.InvalidFormat, _l["finance.paymentMethodInvalid"]);
        if (
            FinanceHandlerSupport.Exceeds(request.ExternalReference, 200)
            || FinanceHandlerSupport.Exceeds(request.Reason, 500)
        )
            return Error.Validation(ErrorCodes.MaxLength, _l["finance.textTooLong"]);

        var externalReference = FinanceHandlerSupport.NormalizeOptional(
            request.ExternalReference,
            200
        );
        var reason = FinanceHandlerSupport.NormalizeOptional(request.Reason, 500);
        if (existing is not null)
        {
            return FinanceHandlerSupport.PaymentIntentMatches(
                existing,
                payer.Value,
                references.Value.ReservationId,
                references.Value.SchedulableResourceId,
                references.Value.FacilityResourceProfileId,
                request.Method,
                currency.Value,
                request.Amount,
                externalReference,
                reason,
                scopeMeta.Value
            )
                ? FinanceResponseMapper.ToPayment(existing, _ids, wasIdempotentReplay: true)
                : Error.Conflict(
                    ErrorCodes.OperationConflict,
                    _l["finance.paymentIdempotencyConflict"]
                );
        }

        return await CommitPaymentAsync(
            tenant.Value,
            payer.Value,
            references.Value,
            scopeMeta.Value,
            request,
            currency.Value,
            idempotencyKey.Value,
            externalReference,
            reason,
            ct
        );
    }
}
