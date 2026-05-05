using Core.Application.Mapping;
using FluentAssertions;

namespace Core.Application.Tests;

public sealed class NexoraObjectMapperTests
{
    [Fact]
    public void Map_WithRegisteredRule_MapsObject()
    {
        var mapper = CreateMapper(new SampleMappingRule());

        var result = mapper.Map<SampleResponse>(new SampleEntity(Guid.NewGuid(), "Alpha"));

        result.Name.Should().Be("Alpha");
    }

    [Fact]
    public void Map_WithMissingRule_FailsClearly()
    {
        var mapper = CreateMapper();

        var act = () => mapper.Map<SampleResponse>(new SampleEntity(Guid.NewGuid(), "Alpha"));

        act.Should()
            .Throw<InvalidOperationException>()
            .WithMessage("*No mapping rule registered*SampleEntity*SampleResponse*");
    }

    [Fact]
    public void Map_WithDuplicateRules_FailsClearly()
    {
        var mapper = CreateMapper(new SampleMappingRule(), new DuplicateSampleMappingRule());

        var act = () => mapper.Map<SampleResponse>(new SampleEntity(Guid.NewGuid(), "Alpha"));

        act.Should()
            .Throw<InvalidOperationException>()
            .WithMessage("*Multiple mapping rules registered*SampleEntity*SampleResponse*");
    }

    [Fact]
    public void Map_WithNullSource_ReturnsDefaultDestination()
    {
        var mapper = CreateMapper(new SampleMappingRule());

        var result = mapper.Map<SampleResponse>(null);

        result.Should().BeNull();
    }

    [Fact]
    public void Map_WithListDestination_MapsEachItem()
    {
        var mapper = CreateMapper(new SampleMappingRule());
        var source = new[]
        {
            new SampleEntity(Guid.NewGuid(), "One"),
            new SampleEntity(Guid.NewGuid(), "Two"),
        };

        var result = mapper.Map<List<SampleResponse>>(source);

        result.Select(x => x.Name).Should().Equal("One", "Two");
    }

    [Fact]
    public void Map_WithArrayDestination_ReturnsArray()
    {
        var mapper = CreateMapper(new SampleMappingRule());
        var source = new[]
        {
            new SampleEntity(Guid.NewGuid(), "One"),
            new SampleEntity(Guid.NewGuid(), "Two"),
        };

        var result = mapper.Map<SampleResponse[]>(source);

        result.Should().BeOfType<SampleResponse[]>();
        result.Select(x => x.Name).Should().Equal("One", "Two");
    }

    [Fact]
    public void Map_WithReadOnlyListDestination_ReturnsCompatibleList()
    {
        var mapper = CreateMapper(new SampleMappingRule());
        var source = new[]
        {
            new SampleEntity(Guid.NewGuid(), "One"),
            new SampleEntity(Guid.NewGuid(), "Two"),
        };

        var result = mapper.Map<IReadOnlyList<SampleResponse>>(source);

        result.Select(x => x.Name).Should().Equal("One", "Two");
    }

    private static NexoraObjectMapper CreateMapper(params IObjectMappingRule[] rules)
    {
        return new NexoraObjectMapper(rules);
    }

    private sealed record SampleEntity(Guid Id, string Name);

    private sealed record SampleResponse(Guid Id, string Name);

    private class SampleMappingRule : IObjectMappingRule
    {
        public bool CanMap(Type sourceType, Type destinationType)
        {
            return sourceType == typeof(SampleEntity) && destinationType == typeof(SampleResponse);
        }

        public object? Map(object? source, Type destinationType, IMapper mapper)
        {
            var entity = (SampleEntity)source!;
            return new SampleResponse(entity.Id, entity.Name);
        }
    }

    private sealed class DuplicateSampleMappingRule : SampleMappingRule
    {
    }
}
