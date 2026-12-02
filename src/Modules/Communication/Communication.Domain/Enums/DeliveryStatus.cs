namespace Communication.Domain.Enums;

/// <summary>
/// Represents the DeliveryStatus type.
/// </summary>
public enum DeliveryStatus
{
    Pending = 0,
    Sent = 1,
    Delivered = 2,
    Failed = 3,
    Bounced = 4,
    Unsubscribed = 5,
}
