using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Entities;
using Core.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace Core.Application.Features.Notification.Commands;

/// <summary>
/// Update user's notification preferences (upsert pattern).
/// </summary>
public sealed class UpdatePreferencesCommandHandler
    : IRequestHandler<UpdatePreferencesCommand, Result>
{
    private readonly INotificationPreferenceRepository _prefRepo;

    public UpdatePreferencesCommandHandler(INotificationPreferenceRepository prefRepo) =>
        _prefRepo = prefRepo;

    public async Task<Result> Handle(
        UpdatePreferencesCommand request,
        CancellationToken cancellationToken
    )
    {
        var existing = await _prefRepo.GetByUserIdAsync(request.UserId, cancellationToken);

        foreach (var item in request.Preferences)
        {
            var pref = existing.FirstOrDefault(p =>
                p.Channel == item.Channel && p.Category == item.Category
            );

            if (pref is not null)
            {
                // Update existing
                var tracked = await _prefRepo.GetByIdAsync(pref.Id, cancellationToken);
                if (tracked is not null)
                {
                    tracked.Enabled = item.Enabled;
                    tracked.QuietHoursStart = item.QuietHoursStart;
                    tracked.QuietHoursEnd = item.QuietHoursEnd;
                }
            }
            else
            {
                // Create new preference
                var newPref = new NotificationPreference
                {
                    Id = Guid.NewGuid(),
                    UserId = request.UserId,
                    Channel = item.Channel,
                    Category = item.Category,
                    Enabled = item.Enabled,
                    QuietHoursStart = item.QuietHoursStart,
                    QuietHoursEnd = item.QuietHoursEnd,
                };
                await _prefRepo.AddAsync(newPref, cancellationToken);
            }
        }

        await _prefRepo.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
