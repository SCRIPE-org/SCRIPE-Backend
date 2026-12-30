namespace Core.Application.Abstractions.Crm;

/// <summary>
/// Purpose-bound scope context for querying contact information across modules.
/// </summary>
public enum CrmContactDirectoryReadPurpose
{
    LeadDuplicateCheck = 1,
    AccountDirectoryAndDetail = 2,
    ContactDirectoryAndDetail = 3,
    OpportunityBuyingGroup = 4,
}
