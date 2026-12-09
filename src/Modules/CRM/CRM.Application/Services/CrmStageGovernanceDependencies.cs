using Core.Application.Abstractions.Crm;
using CRM.Domain.Interfaces;

namespace CRM.Application.Services;

/// <summary>
/// Scoped collaborator bundle grouping CRM stage governance settings and follow-up task verification
/// services for stage transition command handlers.
/// </summary>
public sealed class CrmStageGovernanceDependencies
{
    public ICrmSettingsRepository? SettingsRepository { get; }
    public ICrmFollowUpTaskService? FollowUpTaskService { get; }

    public CrmStageGovernanceDependencies(
        ICrmSettingsRepository? settingsRepository = null,
        ICrmFollowUpTaskService? followUpTaskService = null
    )
    {
        SettingsRepository = settingsRepository;
        FollowUpTaskService = followUpTaskService;
    }
}
