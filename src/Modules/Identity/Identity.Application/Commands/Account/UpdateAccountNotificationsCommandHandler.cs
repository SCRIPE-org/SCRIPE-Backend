using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Entities;
using Core.Domain.Enums;
using Identity.Application.DTOs.Account;
using Identity.Application.Queries.Account;

namespace Identity.Application.Commands.Account;

/// <summary>
/// Command handler for <see cref="UpdateAccountNotificationsCommand"/>.
/// Synchronizes the 4x4 notification channel matrix and Quiet Hours into <see cref="INotificationPreferenceRepository"/>.
/// </summary>
public sealed class UpdateAccountNotificationsCommandHandler
    : IRequestHandler<UpdateAccountNotificationsCommand, Result<AccountNotificationsDto>>
{
    private readonly ICurrentUser _currentUser;
    private readonly INotificationPreferenceRepository _prefRepository;
    private readonly ISender _sender;
    private readonly ILocalizer _l;

    public UpdateAccountNotificationsCommandHandler(
        ICurrentUser currentUser,
        INotificationPreferenceRepository prefRepository,
        ISender sender,
        ILocalizer localizer
    )
    {
        _currentUser = currentUser;
        _prefRepository = prefRepository;
        _sender = sender;
        _l = localizer;
    }

    public async Task<Result<AccountNotificationsDto>> Handle(
        UpdateAccountNotificationsCommand request,
        CancellationToken ct
    )
    {
        if (_currentUser.Id is not Guid adminId)
            return Error.Unauthorized(ErrorCodes.Unauthorized, _l["auth.notAuthenticated"]);

        var p = request.Payload;
        var existingPrefs = await _prefRepository.GetByUserIdAsync(adminId, ct);

        TimeSpan? quietStart = null;
        TimeSpan? quietEnd = null;

        if (p.QuietHoursEnabled != false)
        {
            if (
                !string.IsNullOrWhiteSpace(p.QuietHoursStart)
                && TimeSpan.TryParse(p.QuietHoursStart, out var qs)
            )
                quietStart = qs;
            else
                quietStart =
                    existingPrefs.FirstOrDefault(x => x.QuietHoursStart.HasValue)?.QuietHoursStart
                    ?? new TimeSpan(23, 0, 0);

            if (
                !string.IsNullOrWhiteSpace(p.QuietHoursEnd)
                && TimeSpan.TryParse(p.QuietHoursEnd, out var qe)
            )
                quietEnd = qe;
            else
                quietEnd =
                    existingPrefs.FirstOrDefault(x => x.QuietHoursEnd.HasValue)?.QuietHoursEnd
                    ?? new TimeSpan(7, 0, 0);
        }

        if (p.CategoryRules is { Count: > 0 })
        {
            foreach (var rule in p.CategoryRules)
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
        else
        {
            if (existingPrefs.Count > 0)
            {
                foreach (var pref in existingPrefs)
                {
                    pref.QuietHoursStart = quietStart;
                    pref.QuietHoursEnd = quietEnd;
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
        }

        await _prefRepository.SaveChangesAsync(ct);

        return await _sender.Send(new GetAccountNotificationsQuery(), ct);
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
            existing.Enabled = enabled;
            existing.QuietHoursStart = quietStart;
            existing.QuietHoursEnd = quietEnd;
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
