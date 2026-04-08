using Core.Application.Abstractions.Reports;
using Core.Domain.Enums;

namespace Core.Infrastructure.Services;

/// <summary>
/// Registry of available data sources for the report engine.
/// Each data source maps to an entity type that can be queried.
/// Data sources are registered at startup and provide field metadata for UI.
/// </summary>
public class ReportDataSourceRegistry
{
    private readonly Dictionary<string, DataSourceDefinition> _sources = new(StringComparer.OrdinalIgnoreCase);

    public ReportDataSourceRegistry()
    {
        // Register built-in data sources
        Register("admins", "Admins", "Identity",
        [
            Field("id", "ID", "guid"),
            Field("email", "Email", "string"),
            Field("firstName", "First Name", "string"),
            Field("lastName", "Last Name", "string"),
            Field("isActive", "Active", "boolean"),
            Field("createdAt", "Created At", "datetime", aggregations: [AggregateFunction.Count, AggregateFunction.Min, AggregateFunction.Max]),
        ]);

        Register("tenants", "Tenants", "Identity",
        [
            Field("id", "ID", "guid"),
            Field("name", "Name", "string"),
            Field("domain", "Domain", "string"),
            Field("isActive", "Active", "boolean"),
            Field("createdAt", "Created At", "datetime", aggregations: [AggregateFunction.Count, AggregateFunction.Min, AggregateFunction.Max]),
        ]);

        Register("roles", "Roles", "Identity",
        [
            Field("id", "ID", "guid"),
            Field("name", "Name", "string"),
            Field("description", "Description", "string"),
            Field("adminCount", "Admin Count", "int", aggregations: [AggregateFunction.Sum, AggregateFunction.Average, AggregateFunction.Min, AggregateFunction.Max]),
            Field("createdAt", "Created At", "datetime"),
        ]);

        Register("auditLogs", "Audit Logs", "Identity",
        [
            Field("id", "ID", "guid"),
            Field("action", "Action", "string"),
            Field("entityType", "Entity Type", "string"),
            Field("userId", "User ID", "guid"),
            Field("ipAddress", "IP Address", "string"),
            Field("timestamp", "Timestamp", "datetime", aggregations: [AggregateFunction.Count, AggregateFunction.Min, AggregateFunction.Max]),
        ]);

        Register("securityEvents", "Security Events", "Identity",
        [
            Field("id", "ID", "guid"),
            Field("eventType", "Event Type", "string"),
            Field("severity", "Severity", "string"),
            Field("description", "Description", "string"),
            Field("ipAddress", "IP Address", "string"),
            Field("timestamp", "Timestamp", "datetime", aggregations: [AggregateFunction.Count]),
        ]);

        Register("subscriptions", "Subscriptions", "Entitlements",
        [
            Field("id", "ID", "guid"),
            Field("tenantName", "Tenant", "string"),
            Field("editionName", "Edition", "string"),
            Field("status", "Status", "string"),
            Field("startDate", "Start Date", "datetime"),
            Field("expiryDate", "Expiry Date", "datetime"),
        ]);
    }

    public IReadOnlyList<DataSourceInfo> GetAll() =>
        _sources.Values.Select(s => new DataSourceInfo
        {
            Name = s.Name,
            DisplayName = s.DisplayName,
            Module = s.Module,
            FieldCount = s.Fields.Count,
        }).ToList().AsReadOnly();

    public DataSourceDefinition? GetDataSource(string name) =>
        _sources.GetValueOrDefault(name);

    public IReadOnlyList<DataSourceField> GetFields(string dataSource)
    {
        if (_sources.TryGetValue(dataSource, out var def))
            return def.Fields;
        return [];
    }

    private void Register(string name, string displayName, string module, List<DataSourceField> fields)
    {
        _sources[name] = new DataSourceDefinition(name, displayName, module, fields);
    }

    private static DataSourceField Field(
        string name, string displayName, string dataType,
        bool filterable = true, bool sortable = true, bool groupable = true,
        IReadOnlyList<AggregateFunction>? aggregations = null) => new()
    {
        Name = name,
        DisplayName = displayName,
        DataType = dataType,
        IsFilterable = filterable,
        IsSortable = sortable,
        IsGroupable = groupable,
        SupportedAggregations = aggregations ?? [],
    };
}

/// <summary>
/// Internal data source definition with field metadata.
/// </summary>
public record DataSourceDefinition(
    string Name,
    string DisplayName,
    string Module,
    List<DataSourceField> Fields);
