using Core.Domain.Entities;
using Core.Domain.Entities.Workflows;
using Core.Domain.Entities.Reports;
using Core.Domain.Enums;
using HotChocolate;
using HotChocolate.Types;

namespace API.GraphQL.Types;

/// <summary>
/// GraphQL object type for InstalledPlugin.
/// Exposes plugin data with computed fields for the GraphQL schema.
/// </summary>
public class PluginType : ObjectType<InstalledPlugin>
{
    protected override void Configure(IObjectTypeDescriptor<InstalledPlugin> descriptor)
    {
        descriptor.Name("Plugin");
        descriptor.Description("A plugin installed in the NEXORA platform.");

        descriptor.Field(p => p.Id).Type<NonNullType<IdType>>();
        descriptor.Field(p => p.PluginId).Description("Unique manifest identifier");
        descriptor.Field(p => p.Name).Type<NonNullType<StringType>>();
        descriptor.Field(p => p.Version).Type<NonNullType<StringType>>();
        descriptor.Field(p => p.Author);
        descriptor.Field(p => p.Description);
        descriptor.Field(p => p.Status).Type<NonNullType<EnumType<PluginStatus>>>();
        descriptor.Field(p => p.IsEnabled);
        descriptor.Field(p => p.IconUrl);
        descriptor.Field(p => p.CreatedAt).Description("Installation timestamp");
        descriptor.Field(p => p.LastHealthCheckAt);
        descriptor.Field(p => p.LastError);

        // Hide internal JSON fields from GraphQL
        descriptor.Field(p => p.ManifestJson).Ignore();
        descriptor.Field(p => p.RequiredPermissionsJson).Ignore();
    }
}

/// <summary>
/// GraphQL object type for TenantIntegration.
/// </summary>
public class IntegrationGqlType : ObjectType<TenantIntegration>
{
    protected override void Configure(IObjectTypeDescriptor<TenantIntegration> descriptor)
    {
        descriptor.Name("Integration");
        descriptor.Description("A third-party integration configured for a tenant.");

        descriptor.Field(i => i.Id).Type<NonNullType<IdType>>();
        descriptor.Field(i => i.Name).Type<NonNullType<StringType>>();
        descriptor.Field(i => i.ConnectorType).Type<NonNullType<EnumType<ConnectorType>>>();
        descriptor.Field(i => i.IsActive);
        descriptor.Field(i => i.Direction).Type<EnumType<SyncDirection>>();
        descriptor.Field(i => i.LastSyncAt);
        descriptor.Field(i => i.SuccessCount);
        descriptor.Field(i => i.FailureCount);
        descriptor.Field(i => i.LastError);

        // Hide sensitive config
        descriptor.Field(i => i.ConfigJson).Ignore();
    }
}

/// <summary>
/// GraphQL object type for WorkflowDefinition.
/// </summary>
public class WorkflowGqlType : ObjectType<WorkflowDefinition>
{
    protected override void Configure(IObjectTypeDescriptor<WorkflowDefinition> descriptor)
    {
        descriptor.Name("Workflow");
        descriptor.Description("A workflow automation definition.");

        descriptor.Field(w => w.Id).Type<NonNullType<IdType>>();
        descriptor.Field(w => w.Name).Type<NonNullType<StringType>>();
        descriptor.Field(w => w.Description);
        descriptor.Field(w => w.TriggerEvent);
        descriptor.Field(w => w.IsActive);
        descriptor.Field(w => w.Version);
        descriptor.Field(w => w.Category);
        descriptor.Field(w => w.MaxDurationMinutes);
        descriptor.Field(w => w.ExecutionCount);
        descriptor.Field(w => w.CreatedAt);

        descriptor.Field(w => w.StepsJson).Ignore();

        descriptor
            .Field("instanceCount")
            .Type<IntType>()
            .Resolve(ctx => ctx.Parent<WorkflowDefinition>().Instances?.Count ?? 0)
            .Description("Number of running instances");
    }
}

/// <summary>
/// GraphQL object type for WorkflowInstance.
/// </summary>
public class WorkflowInstanceGqlType : ObjectType<WorkflowInstance>
{
    protected override void Configure(IObjectTypeDescriptor<WorkflowInstance> descriptor)
    {
        descriptor.Name("WorkflowInstance");
        descriptor.Description("A running instance of a workflow.");

        descriptor.Field(i => i.Id).Type<NonNullType<IdType>>();
        descriptor.Field(i => i.WorkflowDefinitionId);
        descriptor.Field(i => i.Status).Type<NonNullType<EnumType<WorkflowStatus>>>();
        descriptor.Field(i => i.CurrentStepIndex);
        descriptor.Field(i => i.TriggeredById);
        descriptor.Field(i => i.TriggeredByName);
        descriptor.Field(i => i.StartedAt);
        descriptor.Field(i => i.CompletedAt);
        descriptor.Field(i => i.TriggerEntityType);
        descriptor.Field(i => i.ErrorMessage);

        descriptor.Field(i => i.ContextJson).Ignore();
    }
}

/// <summary>
/// GraphQL object type for SavedReport.
/// </summary>
public class ReportGqlType : ObjectType<SavedReport>
{
    protected override void Configure(IObjectTypeDescriptor<SavedReport> descriptor)
    {
        descriptor.Name("Report");
        descriptor.Description("A saved report definition.");

        descriptor.Field(r => r.Id).Type<NonNullType<IdType>>();
        descriptor.Field(r => r.Name).Type<NonNullType<StringType>>();
        descriptor.Field(r => r.Description);
        descriptor.Field(r => r.ChartType).Type<EnumType<ChartType>>();
        descriptor.Field(r => r.IsShared);
        descriptor.Field(r => r.IsPinned);
        descriptor.Field(r => r.ScheduleCron);
        descriptor.Field(r => r.LastRunAt);
        descriptor.Field(r => r.Category);
        descriptor.Field(r => r.TenantId);
        descriptor.Field(r => r.CreatedAt);

        descriptor.Field(r => r.DefinitionJson).Ignore();
    }
}

/// <summary>
/// GraphQL object type for BulkOperation.
/// Class named BulkOpGqlType to avoid collision with BulkOperationType enum.
/// </summary>
public class BulkOpGqlType : ObjectType<BulkOperation>
{
    protected override void Configure(IObjectTypeDescriptor<BulkOperation> descriptor)
    {
        descriptor.Name("BulkOp");
        descriptor.Description("An async bulk import or export operation.");

        descriptor.Field(b => b.Id).Type<NonNullType<IdType>>();
        descriptor.Field(b => b.OperationType).Type<NonNullType<EnumType<Core.Domain.Enums.BulkOperationType>>>();
        descriptor.Field(b => b.EntityType);
        descriptor.Field(b => b.Status).Type<NonNullType<EnumType<BulkOperationStatus>>>();
        descriptor.Field(b => b.TotalRows);
        descriptor.Field(b => b.ProcessedRows);
        descriptor.Field(b => b.FailedRows);
        descriptor.Field(b => b.SkippedRows);
        descriptor.Field(b => b.OriginalFileName);
        descriptor.Field(b => b.StartedAt);
        descriptor.Field(b => b.CompletedAt);

        descriptor
            .Field("progress")
            .Type<FloatType>()
            .Resolve(ctx =>
            {
                var op = ctx.Parent<BulkOperation>();
                return op.TotalRows > 0 ? (double)op.ProcessedRows / op.TotalRows * 100 : 0;
            })
            .Description("Completion percentage (0-100)");
    }
}
