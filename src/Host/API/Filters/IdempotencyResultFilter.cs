using Core.Application.Common;
using Core.Application.Idempotency;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace API.Filters;

/// <summary>
/// Global MVC result filter that normalizes HTTP responses for idempotent command replays
/// in one single place across all controllers:
/// <list type="bullet">
/// <item><description>Emits <c>Idempotency-Replayed: true</c> whenever <see cref="IIdempotencyContext.IsReplay"/> is set.</description></item>
/// <item><description>Normalizes <c>201 Created</c> (<see cref="CreatedAtActionResult"/>, <see cref="CreatedAtRouteResult"/>, <see cref="CreatedResult"/>) to <c>200 OK</c> on replays.</description></item>
/// </list>
/// </summary>
public sealed class IdempotencyResultFilter : IAlwaysRunResultFilter
{
    private readonly IIdempotencyContext? _idempotencyContext;

    public IdempotencyResultFilter(IIdempotencyContext? idempotencyContext = null)
    {
        _idempotencyContext = idempotencyContext;
    }

    public void OnResultExecuting(ResultExecutingContext context)
    {
        var httpContext = context.HttpContext;
        var idempotencyContext =
            _idempotencyContext ?? httpContext.RequestServices?.GetService<IIdempotencyContext>();

        var isReplay =
            idempotencyContext?.IsReplay == true
            || (
                httpContext.Items.TryGetValue(
                    IdempotencyConstants.HttpContextReplayedItem,
                    out var itemFlag
                )
                && itemFlag is true
            )
            || (
                context.Result is ObjectResult { Value: IIdempotentReplayResult { IsReplay: true } }
            )
            || (
                context.Result is ObjectResult { Value: Result resultValue }
                && resultValue.IsReplay()
            );

        if (!isReplay)
        {
            return;
        }

        idempotencyContext?.MarkReplay(true);
        httpContext.Items[IdempotencyConstants.HttpContextReplayedItem] = true;

        if (!httpContext.Response.HasStarted)
        {
            httpContext.Response.Headers[IdempotencyConstants.ReplayHeaderName] = "true";
        }

        if (
            context.Result is ObjectResult objectResult
            && (
                objectResult is CreatedAtActionResult or CreatedAtRouteResult or CreatedResult
                || objectResult.StatusCode == StatusCodes.Status201Created
            )
        )
        {
            context.Result = new OkObjectResult(objectResult.Value);
        }
        else if (context.Result is StatusCodeResult { StatusCode: StatusCodes.Status201Created })
        {
            context.Result = new OkResult();
        }
    }

    public void OnResultExecuted(ResultExecutedContext context)
    {
        // No post-result action required.
    }
}
