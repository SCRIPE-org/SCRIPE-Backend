using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Enums;
using Finance.Application.DTOs;
using Finance.Domain.Entities;

namespace Finance.Application.Commands;

public sealed partial class IssueCustomerInvoiceCommandHandler
{
    private async Task<Result<IReadOnlyList<CalculatedLine>>> CalculateAndAuthorizeLinesAsync(
        Guid tenantId,
        IReadOnlyList<FinanceInvoiceLineInput>? inputs,
        FinanceHandlerSupport.ResolvedScopeMetadata headerScope,
        FinanceHandlerSupport.FinanceReferences headerRefs,
        CancellationToken ct
    )
    {
        if (inputs is null || inputs.Count == 0)
            return Error.Validation(ErrorCodes.Required, _l["finance.invoiceLinesRequired"]);
        if (inputs.Count > 100)
            return Error.Validation(ErrorCodes.Range, _l["finance.invoiceLinesLimit"]);

        var lines = new List<CalculatedLine>(inputs.Count);
        foreach (var input in inputs)
        {
            var description = input.Description?.Trim();
            if (string.IsNullOrWhiteSpace(description))
                return Error.Validation(ErrorCodes.Required, _l["finance.lineDescriptionRequired"]);
            if (
                description.Length > 500
                || input.Quantity <= 0m
                || input.UnitAmount < 0m
                || input.DiscountAmount < 0m
                || input.TaxAmount < 0m
                || !Enum.IsDefined(input.LineType)
                || !FinanceHandlerSupport.FitsFinanceDecimalStorage(input.Quantity)
                || !FinanceHandlerSupport.FitsFinanceDecimalStorage(input.UnitAmount)
                || !FinanceHandlerSupport.FitsFinanceDecimalStorage(input.DiscountAmount)
                || !FinanceHandlerSupport.FitsFinanceDecimalStorage(input.TaxAmount)
            )
            {
                return Error.Validation(ErrorCodes.Range, _l["finance.invoiceLineInvalid"]);
            }

            var gross = input.Quantity * input.UnitAmount;
            var total = gross - input.DiscountAmount + input.TaxAmount;
            if (
                !FinanceHandlerSupport.FitsFinanceDecimalStorage(gross)
                || !FinanceHandlerSupport.FitsFinanceDecimalStorage(total)
            )
                return Error.Validation(ErrorCodes.Range, _l["finance.invoiceLineInvalid"]);
            if (input.DiscountAmount > gross)
                return Error.Validation(ErrorCodes.Range, _l["finance.discountExceedsLine"]);

            var snapshotLineId = FinanceHandlerSupport.ResolveOptionalId(
                input.PriceSnapshotLineId,
                _ids,
                _l
            );
            if (!snapshotLineId.IsSuccess)
                return snapshotLineId.Error;

            var lineProfile = FinanceHandlerSupport.ResolveOptionalId(
                input.FacilityResourceProfileId,
                _ids,
                _l
            );
            if (!lineProfile.IsSuccess)
                return lineProfile.Error;

            var isConsolidated = headerScope.ScopeLevel == OperationalScopeLevel.Consolidated;
            var lineBranch = isConsolidated ? null : headerScope.BranchId;
            var lineSite = isConsolidated ? null : headerScope.SiteId;
            var lineDept = isConsolidated ? null : headerScope.DepartmentId;
            var effProfile = lineProfile.Value
                ?? (isConsolidated ? null : headerRefs.FacilityResourceProfileId);
            var lineSourceKey = isConsolidated ? null : headerScope.SourceEntityTypeKey;
            var lineSourceId = isConsolidated ? null : headerScope.SourceEntityId;

            var hasOwnCoords =
                !string.IsNullOrWhiteSpace(input.BranchId)
                || !string.IsNullOrWhiteSpace(input.SiteId)
                || !string.IsNullOrWhiteSpace(input.DepartmentId)
                || lineProfile.Value.HasValue
                || !string.IsNullOrWhiteSpace(input.SourceEntityTypeKey)
                || !string.IsNullOrWhiteSpace(input.SourceEntityId);

            if (hasOwnCoords)
            {
                var lineMeta = await FinanceHandlerSupport.ResolveScopeMetadataAsync(
                    tenantId,
                    OperationalScopeLevel.Tenant,
                    input.BranchId,
                    input.SiteId,
                    input.DepartmentId,
                    effProfile,
                    input.SourceEntityTypeKey,
                    input.SourceEntityId,
                    _ids,
                    _entityTypes,
                    _branches,
                    _sites,
                    _departments,
                    _l,
                    ct
                );
                if (!lineMeta.IsSuccess)
                    return lineMeta.Error;

                lineBranch = lineMeta.Value.BranchId ?? lineBranch;
                lineSite = lineMeta.Value.SiteId ?? lineSite;
                lineDept = lineMeta.Value.DepartmentId ?? lineDept;
                lineSourceKey = lineMeta.Value.SourceEntityTypeKey ?? lineSourceKey;
                lineSourceId = lineMeta.Value.SourceEntityId ?? lineSourceId;
            }

            if (hasOwnCoords || isConsolidated)
            {
                var lineAccess = await _scope.EnsureCanAccessScopeAsync(
                    tenantId,
                    lineBranch,
                    lineSite,
                    lineDept,
                    effProfile,
                    isConsolidated ? null : headerRefs.SchedulableResourceId,
                    ct
                );
                if (!lineAccess.IsSuccess)
                    return lineAccess.Error;
            }

            lines.Add(
                new CalculatedLine(
                    description,
                    input.LineType,
                    input.Quantity,
                    input.UnitAmount,
                    input.DiscountAmount,
                    input.TaxAmount,
                    total,
                    snapshotLineId.Value,
                    FinanceHandlerSupport.ResolveEffectiveScopeLevel(
                        OperationalScopeLevel.Tenant,
                        lineBranch,
                        lineSite,
                        lineDept,
                        effProfile
                    ),
                    lineBranch,
                    lineSite,
                    lineDept,
                    effProfile,
                    lineSourceKey,
                    lineSourceId
                )
            );
        }

        return lines;
    }

    private static (decimal Subtotal, decimal Discount, decimal Tax, decimal Total) CalculateTotals(
        IReadOnlyList<CalculatedLine> lines
    ) =>
        (
            lines.Sum(l => l.Quantity * l.UnitAmount),
            lines.Sum(l => l.DiscountAmount),
            lines.Sum(l => l.TaxAmount),
            lines.Sum(l => l.TotalAmount)
        );

    private sealed record CalculatedLine(
        string Description,
        InvoiceLineType LineType,
        decimal Quantity,
        decimal UnitAmount,
        decimal DiscountAmount,
        decimal TaxAmount,
        decimal TotalAmount,
        Guid? PriceSnapshotLineId,
        OperationalScopeLevel ScopeLevel,
        Guid? BranchId,
        Guid? SiteId,
        Guid? DepartmentId,
        Guid? FacilityResourceProfileId,
        string? SourceEntityTypeKey,
        Guid? SourceEntityId
    );
}
