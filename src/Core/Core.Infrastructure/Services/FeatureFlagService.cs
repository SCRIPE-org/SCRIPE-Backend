using Core.Application.Abstractions;
using Microsoft.Extensions.Configuration;

namespace Core.Infrastructure.Services;

/// <summary>
/// Configuration-based feature flag service.
/// Reads feature flags from appsettings.json under "FeatureFlags" section.
/// </summary>
public class FeatureFlagService : IFeatureFlagService
{
    private readonly ICurrentUser _currentUser;
    private readonly IConfiguration _configuration;
    private readonly HashSet<string> _enabledFeatures;
    private readonly Dictionary<string, HashSet<Guid>> _tenantFeatures;

    public FeatureFlagService(ICurrentUser currentUser, IConfiguration configuration)
    {
        _currentUser = currentUser;
        _configuration = configuration;
        
        // Load enabled features from configuration
        _enabledFeatures = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        _tenantFeatures = new Dictionary<string, HashSet<Guid>>(StringComparer.OrdinalIgnoreCase);
        
        var featureFlagsSection = _configuration.GetSection("FeatureFlags");
        foreach (var child in featureFlagsSection.GetChildren())
        {
            var enabled = child.GetValue<bool?>("Enabled") ?? child.Get<bool>();
            if (enabled)
            {
                _enabledFeatures.Add(child.Key);
            }
            
            // Check for tenant-specific overrides
            var tenantIds = child.GetSection("EnabledForTenants").Get<List<string>>();
            if (tenantIds != null && tenantIds.Count > 0)
            {
                var tenantGuids = tenantIds
                    .Select(t => Guid.TryParse(t, out var g) ? g : (Guid?)null)
                    .Where(g => g.HasValue)
                    .Select(g => g!.Value)
                    .ToHashSet();
                    
                if (tenantGuids.Count > 0)
                {
                    _tenantFeatures[child.Key] = tenantGuids;
                }
            }
        }
    }

    public bool IsEnabled(string featureFlag)
    {
        if (string.IsNullOrEmpty(featureFlag))
            return true;
            
        return _enabledFeatures.Contains(featureFlag);
    }

    public bool IsEnabledForTenant(string featureFlag, Guid? tenantId)
    {
        if (string.IsNullOrEmpty(featureFlag))
            return true;

        // First check global enablement
        if (_enabledFeatures.Contains(featureFlag))
            return true;

        // Then check tenant-specific enablement
        if (tenantId.HasValue && _tenantFeatures.TryGetValue(featureFlag, out var tenants))
        {
            return tenants.Contains(tenantId.Value);
        }

        return false;
    }

    public bool IsEnabledForCurrentUser(string featureFlag)
    {
        if (string.IsNullOrEmpty(featureFlag))
            return true;

        // Super admin sees all features
        if (_currentUser.HasRole("SUPER_ADMIN"))
            return true;

        return IsEnabledForTenant(featureFlag, _currentUser.TenantId);
    }

    public IReadOnlyList<string> GetEnabledFeatures()
    {
        return _enabledFeatures.ToList();
    }
}
