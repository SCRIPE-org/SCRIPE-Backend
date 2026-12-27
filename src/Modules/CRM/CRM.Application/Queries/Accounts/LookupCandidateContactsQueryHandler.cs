using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using Core.Application.Common;
using CRM.Application.DTOs.Accounts;

namespace CRM.Application.Queries.Accounts;

/// <summary>
/// Handles <see cref="LookupCandidateContactsQuery"/> against the Contacts read facade.
/// </summary>
public sealed class LookupCandidateContactsQueryHandler
    : IRequestHandler<
        LookupCandidateContactsQuery,
        Result<IReadOnlyList<CrmCandidateContactLookupDto>>
    >
{
    private readonly ICrmContactDirectoryReadService _contactReadService;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IRestrictedFieldsResolver? _restrictedFieldsResolver;

    public LookupCandidateContactsQueryHandler(
        ICrmContactDirectoryReadService contactReadService,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        IRestrictedFieldsResolver? restrictedFieldsResolver = null
    )
    {
        _contactReadService = contactReadService;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _restrictedFieldsResolver = restrictedFieldsResolver;
    }

    public async Task<Result<IReadOnlyList<CrmCandidateContactLookupDto>>> Handle(
        LookupCandidateContactsQuery request,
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

        if (
            !_currentUser.IsSystemProtectedUser
            && !_currentUser.HasPermission("crm.accounts.read")
            && !_currentUser.HasPermission("crm.contacts.read")
            && !_currentUser.HasPermission("crm.leads.read")
            && !_currentUser.HasPermission("crm.leads.update")
            && !_currentUser.HasPermission("crm.leads.qualify")
            && !_currentUser.HasPermission("crm.opportunities.read")
            && !_currentUser.HasPermission("crm.opportunities.stage")
        )
        {
            return Error.Forbidden(
                "Forbidden",
                "You do not have permission to search CRM customer accounts or contacts."
            );
        }

        var rawKind = string.IsNullOrWhiteSpace(request.CanonicalContactKind)
            ? "all"
            : request.CanonicalContactKind.Trim().ToLowerInvariant();

        string? normalizedFilterKind = rawKind switch
        {
            "all" => null,
            "account" or "organization" or "org" => "Organization",
            "contact" or "person" => "Person",
            _ => "__invalid__",
        };

        if (normalizedFilterKind == "__invalid__")
        {
            return Error.Validation(
                "CRM_INVALID_CONTACT_KIND",
                "Contact kind must be 'all', 'account', 'contact', 'Organization', or 'Person'."
            );
        }

        var purpose =
            normalizedFilterKind == "Person"
                ? CrmContactDirectoryReadPurpose.ContactDirectoryAndDetail
                : CrmContactDirectoryReadPurpose.AccountDirectoryAndDetail;

        var restrictedContactFields =
            _restrictedFieldsResolver != null
                ? await _restrictedFieldsResolver.GetRestrictedFieldsAsync("crm.contacts", ct)
                    ?? new HashSet<string>()
                : new HashSet<string>();

        var emailMasked = restrictedContactFields.Any(f =>
            string.Equals(f, "email", StringComparison.OrdinalIgnoreCase)
        );
        var phoneMasked = restrictedContactFields.Any(f =>
            string.Equals(f, "phone", StringComparison.OrdinalIgnoreCase)
        );

        var candidates = await _contactReadService.FindCandidateContactsAsync(
            request.Search?.Trim() ?? string.Empty,
            purpose,
            normalizedFilterKind,
            includeEmail: !emailMasked,
            includePhone: !phoneMasked,
            ct
        );

        IEnumerable<CrmContactMaskedSummaryDto> filtered = candidates;
        if (normalizedFilterKind != null)
        {
            filtered = filtered.Where(c =>
                c.ContactKind.Equals(normalizedFilterKind, StringComparison.OrdinalIgnoreCase)
            );
        }

        var result = filtered
            .Select(c =>
            {
                var email = emailMasked ? null : c.PrimaryEmail;
                var phone = phoneMasked ? null : c.PrimaryPhone;
                var subtitleParts = new List<string>(3) { c.ContactKind };
                if (!string.IsNullOrWhiteSpace(email))
                {
                    subtitleParts.Add(email);
                }
                if (!string.IsNullOrWhiteSpace(phone))
                {
                    subtitleParts.Add(phone);
                }

                return new CrmCandidateContactLookupDto(
                    CanonicalContactId: _idEncryption.Encrypt(c.ContactId),
                    LegalNameEn: c.LegalNameEn,
                    LegalNameAr: c.LegalNameAr,
                    CanonicalContactKind: c.ContactKind,
                    IsVerified: c.IsActive,
                    Subtitle: string.Join(" · ", subtitleParts),
                    Email: email,
                    Phone: phone
                );
            })
            .ToList();

        return result;
    }
}
