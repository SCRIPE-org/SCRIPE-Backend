namespace Core.Domain.Enums;

/// <summary>
/// Supported third-party integration connector types.
/// </summary>
public enum ConnectorType
{
    Slack = 0,
    MicrosoftTeams = 1,
    Zapier = 2,
    GoogleWorkspace = 3,
    AzureAd = 4,
    GenericWebhook = 5,
    Jira = 6,
    ServiceNow = 7,
    Salesforce = 8,
    Custom = 99
}

/// <summary>
/// Capabilities a connector may support.
/// </summary>
[Flags]
public enum ConnectorCapability
{
    None = 0,
    SendMessage = 1,
    ReceiveWebhook = 2,
    UserProvisioning = 4,
    DirectorySync = 8,
    EventTrigger = 16,
    TwoWaySync = 32
}

/// <summary>
/// Direction of data synchronization.
/// </summary>
public enum SyncDirection
{
    Outbound = 0,
    Inbound = 1,
    Bidirectional = 2
}

/// <summary>
/// Status of a synchronization operation.
/// </summary>
public enum SyncStatus
{
    Pending = 0,
    InProgress = 1,
    Success = 2,
    PartialSuccess = 3,
    Failed = 4
}
