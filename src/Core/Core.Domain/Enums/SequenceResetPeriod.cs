namespace Core.Domain.Enums;

/// <summary>
/// Defines the reset cadence for a durable tenant sequence counter.
/// </summary>
public enum SequenceResetPeriod
{
    /// <summary>Counter increases monotonically without resetting.</summary>
    None = 0,

    /// <summary>Counter resets per UTC calendar year (<c>yyyy</c> period key).</summary>
    Yearly = 1,
}
