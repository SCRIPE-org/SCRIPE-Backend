using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Entities;
using Core.Domain.Enums;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Account;
using Identity.Application.Queries.Account;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Account;

/// <summary>
/// Command handler for <see cref="UpdateAccountNotificationsCommand"/>.
/// Synchronizes the 4x4 notification channel matrix and Quiet Hours via <see cref="IIdentityUnitOfWork"/>
/// with optimistic concurrency enforcement.
/// </summary>
public sealed class UpdateAccountNotificationsCommandHandler
    : IRequestHandler<UpdateAccountNotificationsCommand, Result<AccountNotificationsDto>>
{
    private readonly ICurrentUser _currentUser;
    private readonly INotificationPreferenceRepository _prefRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ISender _sender;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of <see cref="UpdateAccountNotificationsCommandHandler"/>.
    /// </summary>
    public UpdateAccountNotificationsCommandHandler(
        ICurrentUser currentUser,
        INotificationPreferenceRepository prefRepository,
        IIdentityUnitOfWork unitOfWork,
        ISender sender,
        ILocalizer localizer
    )
    {
        _currentUser = currentUser;
        _prefRepository = prefRepository;
        _unitOfWork = unitOfWork;
        _sender = sender;
        _l = localizer;
    }

    /// <summary>
    /// Updates notification channel rules and quiet hours after validating the optimistic concurrency token.
    /// </summary>
    public async Task<Result<AccountNotificationsDto>> Handle(
        UpdateAccountNotificationsCommand request,
        CancellationToken ct
    )
    {
        if (_currentUser.Id is not Guid adminId)
            return Error.Unauthorized(ErrorCodes.Unauthorized, _l["auth.notAuthenticated"]);

        if (_currentUser.IsImpersonating)
        {
            var msg = _l["auth.impersonationWriteForbidden"];
            return Error.Forbidden(
                ErrorCodes.ImpersonationWriteForbidden,
                string.IsNullOrWhiteSpace(msg)
                || string.Equals(msg, "auth.impersonationWriteForbidden", StringComparison.Ordinal)
                    ? "Account notification preferences cannot be modified while impersonating another admin."
                    : msg
            );
        }

        var p = request.Payload;
        var existingPrefs = (await _prefRepository.GetByUserIdAsync(adminId, ct)) ?? [];

        var expectedRowVersion = p.RowVersion ?? request.RowVersion;
        if (expectedRowVersion is { Length: > 0 })
        {
            var currentToken = AccountConcurrencyHelper.ComputeNotificationToken(existingPrefs);
            if (!AccountConcurrencyHelper.MatchesVersion(currentToken, expectedRowVersion))
            {
                return Error.Conflict(
                    ErrorCodes.ConcurrencyConflict,
                    "CONFLICT: Your notification preferences were modified by another session. Please refresh and retry."
                );
            }
        }

        var (quietStart, quietEnd) = ResolveQuietHours(p, existingPrefs);

        if (p.CategoryRules is { Count: > 0 })
        {
            await ApplyCategoryRulesAsync(
                existingPrefs,
                adminId,
                p.CategoryRules,
                quietStart,
                quietEnd,
                ct
            );
        }
        else if (existingPrefs.Count > 0)
        {
            foreach (var pref in existingPrefs)
            {
                var tracked = await _prefRepository.GetByIdAsync(pref.Id, ct) ?? pref;
                tracked.QuietHoursStart = quietStart;
                tracked.QuietHoursEnd = quietEnd;
                tracked.AdvanceRowVersion();
            }
        }
        else
        {
            await UpsertChannelPrefAsync(
                existingPrefs,
                adminId,
                NotificationCategory.Security,
                NotificationChannel.InApp,
                true,
                quietStart,
                quietEnd,
                ct
            );
        }

        var conflict = await AccountConcurrencyHelper.SaveChangesOrConflictAsync(
            _unitOfWork,
            "Your notification preferences were modified by another session. Please refresh and retry.",
            ct
        );
        if (conflict is not null)
            return conflict;

        return await _sender.Send(new GetAccountNotificationsQuery(), ct);
    }

    private static (TimeSpan? Start, TimeSpan? End) ResolveQuietHours(
        UpdateAccountNotificationsRequest p,
        IReadOnlyList<NotificationPreference> existingPrefs
    )
    {
        if (p.QuietHoursEnabled == false)
            return (null, null);

        var quietStart =
            !string.IsNullOrWhiteSpace(p.QuietHoursStart)
            && TimeSpan.TryParse(p.QuietHoursStart, out var qs)
                ? qs
                : existingPrefs
                    .FirstOrDefault(static x => x.QuietHoursStart.HasValue)
                    ?.QuietHoursStart
                    ?? new TimeSpan(23, 0, 0);

        var quietEnd =
            !string.IsNullOrWhiteSpace(p.QuietHoursEnd)
            && TimeSpan.TryParse(p.QuietHoursEnd, out var qe)
                ? qe
                : existingPrefs.FirstOrDefault(static x => x.QuietHoursEnd.HasValue)?.QuietHoursEnd
                    ?? new TimeSpan(7, 0, 0);

        return (quietStart, quietEnd);
    }

    private async Task ApplyCategoryRulesAsync(
        IReadOnlyList<NotificationPreference> existingPrefs,
        Guid adminId,
        IReadOnlyList<AccountNotificationCategoryRuleDto> rules,
        TimeSpan? quietStart,
        TimeSpan? quietEnd,
        CancellationToken ct
    )
    {
        foreach (var rule in rules)
        {
            if (!Enum.TryParse<NotificationCategory>(rule.Category, true, out var cat))
                continue;

            var isSecurity = cat == NotificationCategory.Security;
            await UpsertChannelPrefAsync(
                existingPrefs,
                adminId,
                cat,
                NotificationChannel.InApp,
                isSecurity || rule.InAppEnabled,
                quietStart,
                quietEnd,
                ct
            );
            await UpsertChannelPrefAsync(
                existingPrefs,
                adminId,
                cat,
                NotificationChannel.Email,
                isSecurity || rule.EmailEnabled,
                quietStart,
                quietEnd,
                ct
            );
            await UpsertChannelPrefAsync(
                existingPrefs,
                adminId,
                cat,
                NotificationChannel.SMS,
                rule.SmsEnabled,
                quietStart,
                quietEnd,
                ct
            );
            await UpsertChannelPrefAsync(
                existingPrefs,
                adminId,
                cat,
                NotificationChannel.Push,
                rule.PushEnabled,
                quietStart,
                quietEnd,
                ct
            );
        }
    }

    private async Task UpsertChannelPrefAsync(
        IReadOnlyList<NotificationPreference> existingPrefs,
        Guid userId,
        NotificationCategory category,
        NotificationChannel channel,
        bool enabled,
        TimeSpan? quietStart,
        TimeSpan? quietEnd,
        CancellationToken ct
    )
    {
        var existing = existingPrefs.FirstOrDefault(x =>
            x.Category == category && x.Channel == channel
        );
        if (existing is not null)
        {
            var tracked = await _prefRepository.GetByIdAsync(existing.Id, ct) ?? existing;
            tracked.Enabled = enabled;
            tracked.QuietHoursStart = quietStart;
            tracked.QuietHoursEnd = quietEnd;
            tracked.AdvanceRowVersion();
        }
        else
        {
            await _prefRepository.AddAsync(
                new NotificationPreference
                {
                    Id = Guid.NewGuid(),
                    UserId = userId,
                    Category = category,
                    Channel = channel,
                    Enabled = enabled,
                    QuietHoursStart = quietStart,
                    QuietHoursEnd = quietEnd,
                },
                ct
            );
        }
    }
}
