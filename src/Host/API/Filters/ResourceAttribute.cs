namespace API.Filters;

/// <summary>
/// Attribute to specify the canonical resource name for field-level security restricted fields resolution.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public class ResourceAttribute : Attribute
{
    /// <summary>
    /// Gets the canonical resource identifier used for restricted-field lookups.
    /// </summary>
    public string ResourceName { get; }

    /// <summary>
    /// Initializes a new instance of <see cref="ResourceAttribute"/>.
    /// </summary>
    public ResourceAttribute(string resourceName)
    {
        ResourceName = resourceName;
    }
}
