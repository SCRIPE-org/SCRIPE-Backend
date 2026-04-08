namespace Core.Domain.Enums;

/// <summary>
/// Lifecycle status of an installed plugin.
/// </summary>
public enum PluginStatus
{
    Installing = 0,
    Active = 1,
    Disabled = 2,
    Failed = 3,
    Uninstalling = 4
}

/// <summary>
/// Extension points where plugins can hook into the platform.
/// </summary>
public enum PluginExtensionPoint
{
    /// <summary>Fires after a domain event (entity created/updated/deleted).</summary>
    DomainEvent = 0,

    /// <summary>Adds a new API endpoint group.</summary>
    ApiEndpoint = 1,

    /// <summary>Adds a widget to the dashboard.</summary>
    DashboardWidget = 2,

    /// <summary>Adds a sidebar menu item.</summary>
    MenuItem = 3,

    /// <summary>Adds a new report data source.</summary>
    ReportDataSource = 4,

    /// <summary>Adds a workflow action step type.</summary>
    WorkflowAction = 5,

    /// <summary>Adds an integration connector.</summary>
    IntegrationConnector = 6,

    /// <summary>Hooks into the authentication pipeline.</summary>
    AuthenticationHook = 7,

    /// <summary>Adds a notification channel.</summary>
    NotificationChannel = 8
}
