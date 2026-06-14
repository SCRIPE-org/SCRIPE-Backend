using Asp.Versioning;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using Entitlements.Application.Commands.Onboarding.Rules.CreateRecommendationRule;
using Entitlements.Application.Commands.Onboarding.Rules.UpdateRecommendationRule;
using Entitlements.Application.Commands.Onboarding.Rules.DeleteRecommendationRule;
using Entitlements.Application.DTOs.Onboarding;
using Entitlements.Application.Queries.Onboarding.Rules.GetRecommendationRules;
using Entitlements.Application.Queries.Onboarding.Rules.GetRecommendationRuleById;
using AstraFlow.Mediator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/onboarding/rules")]
[BelongsToModule("Entitlements")]
[Authorize]
[AdminOnly]
[EnableRateLimiting("per-user")]
public class OnboardingRulesController : ControllerBase
{
    private readonly ISender _mediator;

    public OnboardingRulesController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>Get paginated list of recommendation rules.</summary>
    [HttpGet]
    [PermissionRequired("onboarding_rules.view")]
    [ProducesResponseType(typeof(PagedResult<AdminRecommendationRuleListResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetRules(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        [FromQuery] string? categoryId = null,
        [FromQuery] bool? isSystem = null,
        CancellationToken ct = default)
    {
        pageSize = Math.Min(pageSize, 100);
        var result = await _mediator.Send(
            new GetRecommendationRulesQuery(page, pageSize, search, categoryId, isSystem), ct);
        return result.IsSuccess ? Ok(result.Value) : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>Get a single recommendation rule by ID.</summary>
    [HttpGet("{id}")]
    [PermissionRequired("onboarding_rules.view")]
    [ProducesResponseType(typeof(AdminRecommendationRuleResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetRuleById(string id, CancellationToken ct = default)
    {
        var result = await _mediator.Send(new GetRecommendationRuleByIdQuery(id), ct);
        return result.IsSuccess
            ? Ok(result.Value)
            : NotFound(new { error = result.Error.Message });
    }

    /// <summary>Create a new recommendation rule.</summary>
    [HttpPost]
    [PermissionRequired("onboarding_rules.create")]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> CreateRule(
        [FromBody] CreateRecommendationRuleCommand command,
        CancellationToken ct = default)
    {
        var result = await _mediator.Send(command, ct);
        return result.IsSuccess
            ? Created($"/api/v1/onboarding/rules/{result.Value}", new { id = result.Value })
            : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>Update an existing recommendation rule.</summary>
    [HttpPut("{id}")]
    [PermissionRequired("onboarding_rules.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateRule(
        string id,
        [FromBody] UpdateRecommendationRuleCommand command,
        CancellationToken ct = default)
    {
        var commandWithId = command with { Id = id };
        var result = await _mediator.Send(commandWithId, ct);
        return result.IsSuccess
            ? NoContent()
            : result.Error.Type == ErrorType.NotFound
                ? NotFound(new { error = result.Error.Message })
                : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>Soft-delete a recommendation rule (blocked for system rules).</summary>
    [HttpDelete("{id}")]
    [PermissionRequired("onboarding_rules.delete")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteRule(string id, CancellationToken ct = default)
    {
        var result = await _mediator.Send(new DeleteRecommendationRuleCommand(id), ct);
        return result.IsSuccess
            ? NoContent()
            : result.Error.Type == ErrorType.NotFound
                ? NotFound(new { error = result.Error.Message })
                : BadRequest(new { error = result.Error.Message });
    }
}
