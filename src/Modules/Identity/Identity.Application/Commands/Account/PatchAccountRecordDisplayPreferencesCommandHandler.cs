using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Account;
using Identity.Application.Queries.Account;
using Identity.Application.Services;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Account;

/// <summary>
/// Command handler for <see cref="PatchAccountRecordDisplayPreferencesCommand"/>.
/// Enforces impersonation write refusal, strict optimistic concurrency on existing rows,
/// server-resolved context isolation, and bounded UTF-8 serialization.
/// </summary>
public sealed class PatchAccountRecordDisplayPreferencesCommandHandler
    : IRequestHandler<PatchAccountRecordDisplayPreferencesCommand, Result<AccountPreferencesDto>>
{
    private readonly ICurrentUser _currentUser;
    private readonly ISovereignAccountRepository _sovereignRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ISender _sender;
    private readonly ILocalizer _l;
    private readonly INavigationCacheStampService? _navCacheStampService;

    /// <summary>
    /// Initializes a new instance of <see cref="PatchAccountRecordDisplayPreferencesCommandHandler"/>.
    /// </summary>
    public PatchAccountRecordDisplayPreferencesCommandHandler(
        ICurrentUser currentUser,
        ISovereignAccountRepository sovereignRepository,
        IIdentityUnitOfWork unitOfWork,
        ISender sender,
        ILocalizer localizer,
        INavigationCacheStampService? navCacheStampService = null
    )
    {
        _currentUser = currentUser;
        _sovereignRepository = sovereignRepository;
        _unitOfWork = unitOfWork;
        _sender = sender;
        _l = localizer;
        _navCacheStampService = navCacheStampService;
    }

    /// <summary>
    /// Atomically updates global or per-registry S05 record display preferences for the active context.
    /// </summary>
    public async Task<Result<AccountPreferencesDto>> Handle(
        PatchAccountRecordDisplayPreferencesCommand request,
        CancellationToken ct
    )
    {
        if (_currentUser.Id is not Guid adminId)
            return Error.Unauthorized(ErrorCodes.Unauthorized, _l["auth.notAuthenticated"]);

        if (_currentUser.IsImpersonating)
        {
            return Error.Forbidden(
                ErrorCodes.ImpersonationWriteForbidden,
                ResolveText(
                    "auth.impersonationWriteForbidden",
                    "Account preferences cannot be modified while impersonating another admin."
                )
            );
        }

        var expectedRowVersion = request.Payload.RowVersion ?? request.RowVersion;
        var existingReadOnly = await _sovereignRepository.GetPreferenceReadOnlyAsync(adminId, ct);

        if (
            existingReadOnly is not null
            && (
                expectedRowVersion is not { Length: > 0 }
                || !AccountConcurrencyHelper.MatchesVersion(
                    existingReadOnly.RowVersion,
                    expectedRowVersion
                )
            )
        )
        {
            return Error.Conflict(
                ErrorCodes.ConcurrencyConflict,
                "CONFLICT: Your workstation preferences were modified by another session or are missing a valid RowVersion. Please refresh and retry."
            );
        }

        var pref = await _sovereignRepository.GetOrCreatePreferenceAsync(
            adminId,
            _currentUser.TenantId,
            ct
        );

        if (
            existingReadOnly is not null
            && !AccountConcurrencyHelper.MatchesVersion(pref.RowVersion, expectedRowVersion)
        )
        {
            return Error.Conflict(
                ErrorCodes.ConcurrencyConflict,
                "CONFLICT: Your workstation preferences were modified by another session. Please refresh and retry."
            );
        }

        var contextKey = StartupPreferencesHelper.ResolveContextKey(_currentUser);
        var updatedJson = RecordDisplayPreferencesHelper.ApplyAtomicPatch(
            pref.RecordDisplayPreferencesJson,
            contextKey,
            request.Payload,
            out var exceedsByteLimit,
            out var exceedsRegistryCap
        );

        if (exceedsRegistryCap)
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                $"At most {RecordDisplayPreferencesHelper.MaxRegistryOverridesPerContext} registry overrides are allowed per context."
            );
        }

        if (exceedsByteLimit)
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "Record display preferences exceed the maximum 4000-byte storage limit."
            );
        }

        pref.RecordDisplayPreferencesJson = updatedJson;
        pref.AdvanceRowVersion();

        var conflict = await AccountConcurrencyHelper.SaveChangesOrConflictAsync(
            _unitOfWork,
            "Your workstation preferences were modified by another session. Please refresh and retry.",
            ct
        );
        if (conflict is not null)
            return conflict;

        if (_navCacheStampService is not null)
            await _navCacheStampService.BumpUserAsync(adminId, ct);

        return await _sender.Send(new GetAccountPreferencesQuery(), ct);
    }

    private string ResolveText(string key, string fallback)
    {
        var localized = _l[key];
        return
            string.IsNullOrWhiteSpace(localized)
            || string.Equals(localized, key, StringComparison.Ordinal)
            ? fallback
            : localized;
    }
}
