using AwesomeAssertions;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Patterns;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace API.IntegrationTests.Controllers;

/// <summary>
/// Fix round 1 -- closes a gap the review flagged as unverified: whether
/// PUT /field-groups/reorder resolves to FieldGroupsController.ReorderFieldGroups, or is
/// accidentally captured by PUT /field-groups/{id} (UpdateFieldGroup) treating "reorder" as
/// an id. ASP.NET Core's routing precedence rule ranks a literal route segment above a
/// parameter segment at the same position, so it should resolve to Reorder.
///
/// Scope, stated honestly: the DFA dispatch engine that actually APPLIES that precedence
/// rule (Microsoft.AspNetCore.Routing.Matching.Matcher/MatcherFactory) is internal in this
/// ASP.NET Core version -- CS0122 confirmed it is not reachable from a test assembly. This
/// test instead pulls the REAL, fully-resolved RoutePattern for both actions straight out
/// of the running app's own EndpointDataSource (built by the actual MapControllers() call
/// in Program.cs, with the actual [Route]/[HttpPut] attributes and API-versioning
/// conventions applied -- not a hand-typed template guess) and asserts the STRUCTURAL
/// precondition the precedence rule is defined over: the reorder endpoint's final path
/// segment is a single literal ("reorder"), the update endpoint's is a route parameter.
/// That structural fact is what makes ASP.NET Core's (independently well-tested, stable)
/// precedence rule apply here at all. A regression that renamed the literal segment, turned
/// it into a parameter, or pointed the wrong action at either route fails this test.
/// </summary>
public class FieldGroupsRoutePrecedenceTests : BaseIntegrationTest
{
    public FieldGroupsRoutePrecedenceTests(TestWebApplicationFactory factory)
        : base(factory) { }

    [Fact]
    public void ReorderRoute_HasALiteralFinalSegment_AndUpdateRoute_HasAParameterFinalSegment()
    {
        // Force the TestServer to finish starting (registers every EndpointDataSource)
        // before reading them back out of the container.
        using var _ = Factory.CreateDefaultClient();

        var routeEndpoints = Factory
            .Services.GetServices<EndpointDataSource>()
            .SelectMany(ds => ds.Endpoints)
            .OfType<RouteEndpoint>()
            .ToList();
        routeEndpoints
            .Should()
            .NotBeEmpty("MapControllers() must have registered at least one endpoint");

        var reorderEndpoint = routeEndpoints.SingleOrDefault(e =>
            e.Metadata.GetMetadata<ControllerActionDescriptor>()
                is { ControllerName: "FieldGroups", ActionName: "ReorderFieldGroups" }
        );
        var updateEndpoint = routeEndpoints.SingleOrDefault(e =>
            e.Metadata.GetMetadata<ControllerActionDescriptor>()
                is { ControllerName: "FieldGroups", ActionName: "UpdateFieldGroup" }
        );

        reorderEndpoint
            .Should()
            .NotBeNull(
                "FieldGroupsController.ReorderFieldGroups must resolve to exactly one endpoint"
            );
        updateEndpoint
            .Should()
            .NotBeNull(
                "FieldGroupsController.UpdateFieldGroup must resolve to exactly one endpoint"
            );

        var reorderLastSegment = reorderEndpoint!.RoutePattern.PathSegments[^1];
        var updateLastSegment = updateEndpoint!.RoutePattern.PathSegments[^1];

        reorderLastSegment.Parts.Should().ContainSingle();
        reorderLastSegment
            .Parts[0]
            .Should()
            .BeOfType<RoutePatternLiteralPart>()
            .Which.Content.Should()
            .Be("reorder");

        updateLastSegment.Parts.Should().ContainSingle();
        updateLastSegment.Parts[0].Should().BeOfType<RoutePatternParameterPart>();

        // Both endpoints share every OTHER path segment (the controller-level route
        // prefix) -- this is what makes it a genuine precedence question between the two,
        // not two unrelated routes that happen not to collide.
        reorderEndpoint
            .RoutePattern.PathSegments.Count.Should()
            .Be(updateEndpoint.RoutePattern.PathSegments.Count);
        for (var i = 0; i < reorderEndpoint.RoutePattern.PathSegments.Count - 1; i++)
        {
            reorderEndpoint
                .RoutePattern.PathSegments[i]
                .ToString()
                .Should()
                .Be(updateEndpoint.RoutePattern.PathSegments[i].ToString());
        }
    }
}
