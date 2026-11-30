namespace Academy.Domain.Policies;

public enum GroupCapacityStatus
{
    Active = 0,
    NearFull = 1,
    Full = 2,
}

/// <summary>
/// Authoritative capacity policy for academy training groups (DEF-006).
/// Defines consistent thresholds across card badges, progress bars, filters, and KPIs:
/// - &lt; 90%: Active
/// - &gt;= 90% and &lt; 100%: Near Full
/// - &gt;= 100%: Full
/// </summary>
public static class GroupCapacityPolicy
{
    public const int NearFullThresholdPercent = 90;
    public const int FullThresholdPercent = 100;

    public static double CalculateFillPercent(int activeMemberCount, int maxCapacity)
    {
        if (maxCapacity <= 0)
            return 0.0;
        return (double)activeMemberCount / maxCapacity * 100.0;
    }

    public static GroupCapacityStatus GetCapacityStatus(int activeMemberCount, int maxCapacity)
    {
        if (maxCapacity <= 0)
            return GroupCapacityStatus.Active;
        if (activeMemberCount >= maxCapacity)
            return GroupCapacityStatus.Full;

        var fillPercent = Math.Round(
            (double)activeMemberCount / maxCapacity * 100.0,
            MidpointRounding.AwayFromZero
        );
        if (fillPercent >= NearFullThresholdPercent)
            return GroupCapacityStatus.NearFull;

        return GroupCapacityStatus.Active;
    }

    public static bool IsFull(int activeMemberCount, int maxCapacity) =>
        maxCapacity > 0 && activeMemberCount >= maxCapacity;

    public static bool IsNearFull(int activeMemberCount, int maxCapacity) =>
        GetCapacityStatus(activeMemberCount, maxCapacity) == GroupCapacityStatus.NearFull;
}
