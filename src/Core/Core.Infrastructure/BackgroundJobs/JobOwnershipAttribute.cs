namespace Core.Infrastructure.BackgroundJobs;

/// <summary>
/// Declares the module ownership of a background job.
/// Used to prevent running background jobs in incorrect deployment roles (e.g. Gateway or different microservices).
/// </summary>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
public class JobOwnershipAttribute : Attribute
{
    /// <summary>
    /// The modules that are allowed to run this job.
    /// If empty, the job is allowed in any role (e.g. Outbox processing).
    /// </summary>
    public string[] AllowedModules { get; }

    public JobOwnershipAttribute(params string[] allowedModules)
    {
        AllowedModules = allowedModules;
    }
}
