using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using CRM.Domain.Interfaces;

namespace CRM.Application.Services;

/// <summary>
/// Scoped collaborator bundle grouping CRM stage governance settings, follow-up task verification,
/// persisted approval decisions, HRMS/OrganizationCore principal resolvers, and bilingual notifications
/// for workflow transition and approval handlers.
/// </summary>
public sealed class CrmStageGovernanceDependencies
{
    public ICrmSettingsRepository? SettingsRepository { get; }
    public ICrmFollowUpTaskService? FollowUpTaskService { get; }
    public ICrmApprovalDecisionRepository? ApprovalDecisionRepository { get; }
    public IStaffReader? StaffReader { get; }
    public ITeamMembershipReader? TeamMembershipReader { get; }
    public INotificationService? NotificationService { get; }
    public ICrmContactDirectoryWriteFacade? ContactWriteFacade { get; }
    public ICatalogQuoteLookupReader? CatalogQuoteLookupReader { get; }
    public IQuotaCounterService? QuotaCounterService { get; }

    public CrmStageGovernanceDependencies(
        ICrmSettingsRepository? settingsRepository = null,
        ICrmFollowUpTaskService? followUpTaskService = null,
        ICrmApprovalDecisionRepository? approvalDecisionRepository = null,
        IStaffReader? staffReader = null,
        ITeamMembershipReader? teamMembershipReader = null,
        INotificationService? notificationService = null,
        ICrmContactDirectoryWriteFacade? contactWriteFacade = null,
        ICatalogQuoteLookupReader? catalogQuoteLookupReader = null,
        IQuotaCounterService? quotaCounterService = null
    )
    {
        SettingsRepository = settingsRepository;
        FollowUpTaskService = followUpTaskService;
        ApprovalDecisionRepository = approvalDecisionRepository;
        StaffReader = staffReader;
        TeamMembershipReader = teamMembershipReader;
        NotificationService = notificationService;
        ContactWriteFacade = contactWriteFacade;
        CatalogQuoteLookupReader = catalogQuoteLookupReader;
        QuotaCounterService = quotaCounterService;
    }
}
