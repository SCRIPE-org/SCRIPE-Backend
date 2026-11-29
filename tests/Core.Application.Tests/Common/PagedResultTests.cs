using System.Text.Json;
using Core.Application.Common;
using Xunit;

namespace Core.Application.Tests.Common;

public sealed class PagedResultTests
{
    private static readonly JsonSerializerOptions ApiJsonOptions = new()
    {
        PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase,
    };

    [Fact]
    public void Default_completeness_metadata_is_omitted_from_the_wire_shape()
    {
        var json = JsonSerializer.Serialize(
            new PagedResult<string>(["item"], 1, 1, 20),
            ApiJsonOptions
        );

        Assert.DoesNotContain("mayHaveMoreResults", json, StringComparison.Ordinal);
    }

    [Fact]
    public void Bounded_search_completeness_metadata_is_serialized_and_survives_mapping()
    {
        var page = new PagedResult<string>(["item"], 500, 1, 20, mayHaveMoreResults: true);

        var mapped = page.Map(value => value.Length);
        var json = JsonSerializer.Serialize(mapped, ApiJsonOptions);

        Assert.True(mapped.MayHaveMoreResults);
        Assert.Contains("\"mayHaveMoreResults\":true", json, StringComparison.Ordinal);
    }
}
