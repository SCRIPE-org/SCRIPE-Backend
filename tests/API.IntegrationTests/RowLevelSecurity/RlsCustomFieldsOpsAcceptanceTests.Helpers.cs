using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using AstraFlow.Assertions;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using CustomFields.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace API.IntegrationTests.RowLevelSecurity;

public sealed partial class RlsCustomFieldsOpsAcceptanceTests
{
    private async Task<T> PostOpsAsync<T>(HttpClient client, string token, string url)
    {
        using var req = new HttpRequestMessage(HttpMethod.Post, url);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        RlsDualRoleHttpWebApplicationFactory.AddMutationSecurityHeaders(req);
        req.Content = new StringContent("{}", System.Text.Encoding.UTF8, "application/json");
        var resp = await client.SendAsync(req);
        resp.StatusCode.Should().Be(HttpStatusCode.OK);
        return (await resp.Content.ReadFromJsonAsync<T>(JsonOptions))!;
    }

    private async Task<T> GetOpsAsync<T>(HttpClient client, string token, string url)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, url);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var resp = await client.SendAsync(req);
        resp.StatusCode.Should().Be(HttpStatusCode.OK);
        return (await resp.Content.ReadFromJsonAsync<T>(JsonOptions))!;
    }

    private async Task CleanupAsync(Guid[] defIds, IReadOnlyCollection<Guid> valueIds)
    {
        await using var clean = _dbFixture.CreateMigratorContext<PostgreSqlCustomFieldsDbContext>();
        await clean
            .EntityFieldValueOptions.IgnoreQueryFilters()
            .Where(o => valueIds.Contains(o.EntityFieldValueId))
            .ExecuteDeleteAsync();
        await clean
            .EntityFieldValues.IgnoreQueryFilters()
            .Where(v => valueIds.Contains(v.Id))
            .ExecuteDeleteAsync();
        await clean
            .CustomFieldValues.IgnoreQueryFilters()
            .Where(v => valueIds.Contains(v.Id))
            .ExecuteDeleteAsync();
        await clean
            .FieldVersions.IgnoreQueryFilters()
            .Where(v => defIds.Contains(v.FieldDefinitionId))
            .ExecuteDeleteAsync();
        await clean
            .FieldDefinitions.IgnoreQueryFilters()
            .Where(d => defIds.Contains(d.Id))
            .ExecuteDeleteAsync();
        await clean
            .CustomFields.IgnoreQueryFilters()
            .Where(f => defIds.Contains(f.Id))
            .ExecuteDeleteAsync();
    }

    private static CustomField NewField(
        Guid id,
        Guid? tid,
        bool global,
        string entityTypeKey,
        string key,
        CustomFieldValueType type
    ) =>
        new()
        {
            Id = id,
            TenantId = tid,
            IsGloballyAvailable = global,
            EntityTypeKey = entityTypeKey,
            Key = key,
            LabelEn = key,
            ValueType = type,
        };

    private static FieldDefinition NewDefinition(
        Guid id,
        Guid? tid,
        string entityTypeKey,
        string key
    ) =>
        new()
        {
            Id = id,
            TenantId = tid,
            EntityTypeKey = entityTypeKey,
            StableKey = key,
            LabelEn = key,
            Status = FieldDefinitionStatus.Published,
            CurrentVersionNumber = 1,
        };

    private static FieldVersion NewVersion(
        Guid id,
        Guid? tid,
        Guid defId,
        CustomFieldValueType type
    ) =>
        new()
        {
            Id = id,
            TenantId = tid,
            FieldDefinitionId = defId,
            VersionNumber = 1,
            ValueType = type,
            Status = FieldVersionStatus.Published,
        };

    private static CustomFieldValue NewLegacyValue(
        Guid id,
        Guid? tid,
        Guid defId,
        string entityTypeKey,
        Guid ownerId,
        string? valueText = null,
        DateTime? valueDate = null
    ) =>
        new()
        {
            Id = id,
            TenantId = tid,
            CustomFieldId = defId,
            EntityTypeKey = entityTypeKey,
            OwnerEntityId = ownerId,
            ValueText = valueText,
            ValueDate = valueDate,
        };

    private static EntityFieldValue NewTypedValue(
        Guid id,
        Guid? tid,
        Guid defId,
        Guid verId,
        string entityTypeKey,
        Guid ownerId,
        DateTime? valueDate = null
    ) =>
        new()
        {
            Id = id,
            TenantId = tid,
            FieldDefinitionId = defId,
            FieldVersionId = verId,
            EntityTypeKey = entityTypeKey,
            OwnerEntityId = ownerId,
            ValueDate = valueDate,
        };
}
