using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using Core.Application.Common;
using CRM.Application.DTOs.Accounts;

namespace CRM.Application.Queries.Accounts;

/// <summary>
/// Handles <see cref="LookupCandidatePartiesQuery"/> against the PartyKernel read facade.
/// </summary>
public sealed class LookupCandidatePartiesQueryHandler
    : IRequestHandler<
        LookupCandidatePartiesQuery,
        Result<IReadOnlyList<CrmCandidatePartyLookupDto>>
    >
{
    private readonly ICrmPartyReadService _partyReadService;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;

    public LookupCandidatePartiesQueryHandler(
        ICrmPartyReadService partyReadService,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption
    )
    {
        _partyReadService = partyReadService;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
    }

    public async Task<Result<IReadOnlyList<CrmCandidatePartyLookupDto>>> Handle(
        LookupCandidatePartiesQuery request,
        CancellationToken ct
    )
    {
        var tenantId = _currentUser.EffectiveTenantId;
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty)
        {
            return Error.Forbidden(
                "CRM_TENANT_CONTEXT_REQUIRED",
                "A valid tenant context is required."
            );
        }

        var purpose = string.Equals(
            request.PartyKind?.Trim(),
            "Person",
            StringComparison.OrdinalIgnoreCase
        )
            ? CrmPartyReadPurpose.ContactDirectoryAndDetail
            : CrmPartyReadPurpose.AccountDirectoryAndDetail;

        var candidates = await _partyReadService.FindCandidatePartiesAsync(
            request.Search ?? string.Empty,
            purpose,
            ct
        );

        IEnumerable<CrmPartyMaskedSummaryDto> filtered = candidates;
        if (!string.IsNullOrWhiteSpace(request.PartyKind))
        {
            var kind = request.PartyKind.Trim();
            filtered = filtered.Where(c =>
                c.PartyKind.Equals(kind, StringComparison.OrdinalIgnoreCase)
            );
        }

        var result = filtered
            .Select(c => new CrmCandidatePartyLookupDto(
                _idEncryption.Encrypt(c.PartyId),
                c.LegalNameEn,
                c.LegalNameAr,
                c.PartyKind,
                c.IsActive
            ))
            .ToList();

        return result;
    }
}
