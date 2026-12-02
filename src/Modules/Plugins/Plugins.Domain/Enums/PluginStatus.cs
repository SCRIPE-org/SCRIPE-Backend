namespace Plugins.Domain.Enums;

/// <summary>
/// Publication lifecycle status of a plugin definition.
/// </summary>
public enum PluginStatus
{
    /// <summary>Plugin is under development and not yet submitted for review.</summary>
    Draft = 1,

    /// <summary>Plugin has been submitted and is awaiting admin review.</summary>
    InReview = 2,

    /// <summary>Plugin has passed review but is not yet published to the catalog.</summary>
    Approved = 3,

    /// <summary>Plugin is live and available for tenant installation.</summary>
    Published = 4,

    /// <summary>Plugin has been suspended by an admin due to policy violations.</summary>
    Suspended = 5,

    /// <summary>Plugin is deprecated and no longer available for new installations.</summary>
    Deprecated = 6,
}
