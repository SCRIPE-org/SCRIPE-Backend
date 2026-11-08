namespace Identity.Application.Behaviors;

/// <summary>
/// Marks a command as supporting time-bounded Acting-As / Vacation Delegation within the specified scope.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class AllowDelegatedExecutionAttribute : Attribute
{
    /// <summary>Required delegation scope code (e.g. "crm.pipelines.write", "venue.bookings.manage").</summary>
    public string RequiredScope { get; }

    public AllowDelegatedExecutionAttribute(string requiredScope)
    {
        RequiredScope = requiredScope;
    }
}
