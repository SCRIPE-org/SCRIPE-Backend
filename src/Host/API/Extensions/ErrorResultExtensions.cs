using Core.Application.Common;
using Core.Application.DTOs;
using Core.Application.Idempotency;
using Core.Application.Localization;
using Microsoft.AspNetCore.Mvc;

namespace API.Extensions;

/// <summary>
/// Unified HTTP error response and idempotent transport extensions for thin controllers (ADR-039).
/// </summary>
public static class ErrorResultExtensions
{
    public const string CanonicalIdempotencyHeader = IdempotencyConstants.HeaderName;
    public const string LegacyIdempotencyHeader = IdempotencyConstants.LegacyHeaderName;
    public const string IdempotencyReplayedHeader = IdempotencyConstants.ReplayedHeaderName;

    /// <summary>
    /// Maps <paramref name="error"/> to the correct HTTP status code and the standard
    /// <see cref="ErrorResponse"/> body shape (Validation-&gt;422, NotFound-&gt;404,
    /// Conflict-&gt;409, Unauthorized-&gt;401, Forbidden-&gt;403, anything else-&gt;500).
    /// </summary>
    public static IActionResult ErrorResult(this ControllerBase controller, Error error)
    {
        var response = ErrorResponse.FromError(error);
        return controller.StatusCode(response.StatusCode, response);
    }

    /// <summary>
    /// Extracts the client idempotency key from the ambient <see cref="IIdempotencyContext"/>,
    /// <c>HttpContext.Items</c>, or canonical <c>Idempotency-Key</c> / <c>X-Idempotency-Key</c> headers,
    /// falling back to <paramref name="fallbackKey"/> and <paramref name="fallbackBodyKey"/>.
    /// </summary>
    public static string? GetIdempotencyKey(
        this HttpContext? httpContext,
        string? fallbackKey = null,
        string? fallbackBodyKey = null
    )
    {
        if (httpContext is not null)
        {
            var ambientContext =
                httpContext.RequestServices?.GetService<IIdempotencyContext>()
                ?? IdempotencyContext.Current;
            if (!string.IsNullOrWhiteSpace(ambientContext?.IdempotencyKey))
            {
                return ambientContext.IdempotencyKey;
            }

            if (
                httpContext.Items?.TryGetValue(
                    IdempotencyConstants.HttpContextKeyItem,
                    out var cachedItem
                ) == true
                && cachedItem is string cachedKey
                && !string.IsNullOrWhiteSpace(cachedKey)
            )
            {
                return cachedKey.Trim();
            }

            if (httpContext.Request?.Headers is { } headers)
            {
                if (
                    headers.TryGetValue(CanonicalIdempotencyHeader, out var canonical)
                    && !string.IsNullOrWhiteSpace(canonical.ToString())
                )
                {
                    return canonical.ToString().Trim();
                }

                if (
                    headers.TryGetValue(LegacyIdempotencyHeader, out var legacy)
                    && !string.IsNullOrWhiteSpace(legacy.ToString())
                )
                {
                    return legacy.ToString().Trim();
                }
            }
        }

        if (!string.IsNullOrWhiteSpace(fallbackKey))
            return fallbackKey.Trim();

        if (!string.IsNullOrWhiteSpace(fallbackBodyKey))
            return fallbackBodyKey.Trim();

        return fallbackKey ?? fallbackBodyKey;
    }

    /// <summary>
    /// Extracts the client idempotency key from the controller's <see cref="HttpContext"/>,
    /// checking <c>Idempotency-Key</c> first, then <c>X-Idempotency-Key</c>, then <paramref name="fallbackKey"/>,
    /// and finally <paramref name="fallbackBodyKey"/>.
    /// </summary>
    public static string? GetIdempotencyKey(
        this ControllerBase controller,
        string? fallbackKey = null,
        string? fallbackBodyKey = null
    ) => controller.HttpContext.GetIdempotencyKey(fallbackKey, fallbackBodyKey);

    /// <summary>
    /// Extracts the client idempotency key from headers or fallback parameters, returning <see cref="string.Empty"/> when absent.
    /// </summary>
    public static string GetIdempotencyKeyOrEmpty(
        this ControllerBase controller,
        string? fallbackKey = null,
        string? fallbackBodyKey = null
    ) => controller.HttpContext.GetIdempotencyKey(fallbackKey, fallbackBodyKey) ?? string.Empty;

    /// <summary>
    /// Marks the current HTTP response and ambient <see cref="IIdempotencyContext"/> with <c>Idempotency-Replayed: true</c>.
    /// </summary>
    public static void MarkIdempotentReplay(this ControllerBase controller)
    {
        if (controller.HttpContext is null)
            return;

        controller.HttpContext.Items[IdempotencyConstants.HttpContextReplayedItem] = true;
        controller.HttpContext.RequestServices?.GetService<IIdempotencyContext>()?.MarkReplay(true);

        if (
            controller.HttpContext.Response is not null
            && !controller.HttpContext.Response.HasStarted
        )
            controller.HttpContext.Response.Headers[IdempotencyReplayedHeader] = "true";
    }

    /// <summary>
    /// Returns <c>200 OK</c> with <c>Idempotency-Replayed: true</c> on replay, or <c>201 Created</c> via <c>CreatedAtAction</c> on initial creation.
    /// </summary>
    public static IActionResult ToIdempotentCreatedAtActionResult<T>(
        this ControllerBase controller,
        Result<T> result,
        bool isReplay,
        string actionName,
        object? routeValues,
        object? responseBody = null
    )
    {
        if (!result.IsSuccess)
            return controller.ErrorResult(result.Error);

        var payload = responseBody ?? result.Value;
        if (
            isReplay
            || result.IsReplay()
            || (result.IsSuccess && result.Value is IIdempotentReplayResult { IsReplay: true })
        )
        {
            controller.MarkIdempotentReplay();
            return controller.Ok(payload);
        }

        return controller.CreatedAtAction(actionName, routeValues, payload);
    }

    /// <summary>
    /// Returns <c>200 OK</c> with <c>Idempotency-Replayed: true</c> when <see cref="Result.IsReplay"/> (or <see cref="IIdempotentReplayResult.IsReplay"/>) is true,
    /// or <c>201 Created</c> via <c>CreatedAtAction</c> on initial creation.
    /// Does not require callers to supply custom replay selectors.
    /// </summary>
    public static IActionResult ToIdempotentCreatedAtActionResult<T>(
        this ControllerBase controller,
        Result<T> result,
        string actionName,
        object? routeValues,
        object? responseBody = null
    ) =>
        controller.ToIdempotentCreatedAtActionResult(
            result,
            result.IsReplay()
                || (result.IsSuccess && result.Value is IIdempotentReplayResult { IsReplay: true }),
            actionName,
            routeValues,
            responseBody
        );

    /// <summary>
    /// Returns <c>200 OK</c> with <c>Idempotency-Replayed: true</c> when <see cref="Result.IsReplay"/> (or <see cref="IIdempotentReplayResult.IsReplay"/>) is true,
    /// or <c>201 Created</c> via <c>CreatedAtAction</c> on initial creation using a route values selector delegate.
    /// Does not require callers to supply custom replay selectors.
    /// </summary>
    public static IActionResult ToIdempotentCreatedAtActionResult<T>(
        this ControllerBase controller,
        Result<T> result,
        string actionName,
        Func<T, object?> routeValuesSelector,
        Func<T, object?>? responseBodySelector = null
    )
    {
        if (!result.IsSuccess)
            return controller.ErrorResult(result.Error);

        var value = result.Value;
        var isReplay = result.IsReplay() || value is IIdempotentReplayResult { IsReplay: true };
        var payload = responseBodySelector is not null ? responseBodySelector(value) : value;

        if (isReplay)
        {
            controller.MarkIdempotentReplay();
            return controller.Ok(payload);
        }

        return controller.CreatedAtAction(actionName, routeValuesSelector(value), payload);
    }

    /// <summary>
    /// Returns <c>200 OK</c> with <c>Idempotency-Replayed: true</c> on replay, or <c>201 Created</c> via <c>CreatedAtAction</c> on initial creation using selector delegates.
    /// </summary>
    public static IActionResult ToIdempotentCreatedAtActionResult<T>(
        this ControllerBase controller,
        Result<T> result,
        Func<T, bool> isReplaySelector,
        string actionName,
        Func<T, object?> routeValuesSelector
    )
    {
        if (!result.IsSuccess)
            return controller.ErrorResult(result.Error);

        var value = result.Value;
        if (
            result.IsReplay()
            || isReplaySelector(value)
            || value is IIdempotentReplayResult { IsReplay: true }
        )
        {
            controller.MarkIdempotentReplay();
            return controller.Ok(value);
        }

        return controller.CreatedAtAction(actionName, routeValuesSelector(value), value);
    }

    /// <summary>
    /// Returns <c>200 OK</c> with <c>Idempotency-Replayed: true</c> on replay, or <c>201 Created</c> via <c>Created(uri, body)</c> on initial creation.
    /// </summary>
    public static IActionResult ToIdempotentCreatedResult<T>(
        this ControllerBase controller,
        Result<T> result,
        bool isReplay,
        string locationUri,
        object? responseBody = null
    )
    {
        if (!result.IsSuccess)
            return controller.ErrorResult(result.Error);

        var payload = responseBody ?? result.Value;
        if (
            isReplay
            || result.IsReplay()
            || (result.IsSuccess && result.Value is IIdempotentReplayResult { IsReplay: true })
        )
        {
            controller.MarkIdempotentReplay();
            return controller.Ok(payload);
        }

        return controller.Created(locationUri, payload);
    }

    /// <summary>
    /// Returns <c>200 OK</c> with <c>Idempotency-Replayed: true</c> when <see cref="Result.IsReplay"/>
    /// or <see cref="IIdempotentReplayResult.IsReplay"/> is true, or <c>201 Created</c> via <c>Created(uri, body)</c> on initial creation.
    /// Does not require callers to supply custom replay selectors.
    /// </summary>
    public static IActionResult ToIdempotentCreatedResult<T>(
        this ControllerBase controller,
        Result<T> result,
        string locationUri,
        object? responseBody = null
    ) =>
        controller.ToIdempotentCreatedResult(
            result,
            result.IsReplay()
                || (result.IsSuccess && result.Value is IIdempotentReplayResult { IsReplay: true }),
            locationUri,
            responseBody
        );

    /// <summary>
    /// Returns <c>200 OK</c> with <c>Idempotency-Replayed: true</c> on replay, or <c>201 Created</c> on initial creation using a replay selector delegate.
    /// </summary>
    public static IActionResult ToIdempotentCreatedResult<T>(
        this ControllerBase controller,
        Result<T> result,
        Func<T, bool> isReplaySelector,
        string? locationUri = null
    )
    {
        if (!result.IsSuccess)
            return controller.ErrorResult(result.Error);

        var value = result.Value;
        if (
            result.IsReplay()
            || isReplaySelector(value)
            || value is IIdempotentReplayResult { IsReplay: true }
        )
        {
            controller.MarkIdempotentReplay();
            return controller.Ok(value);
        }

        return string.IsNullOrWhiteSpace(locationUri)
            ? controller.StatusCode(StatusCodes.Status201Created, value)
            : controller.Created(locationUri, value);
    }

    /// <summary>
    /// Returns <c>200 OK</c> with <c>Idempotency-Replayed: true</c> on replay, or <c>201 Created</c> via <c>Created(uri, value)</c> for an unwrapped value.
    /// </summary>
    public static IActionResult ToIdempotentCreatedResult<T>(
        this ControllerBase controller,
        string locationUri,
        T value,
        bool isReplay
    )
    {
        if (isReplay)
        {
            controller.MarkIdempotentReplay();
            return controller.Ok(value);
        }

        return controller.Created(locationUri, value);
    }

    /// <summary>
    /// Returns <c>200 OK</c> and appends <c>Idempotency-Replayed: true</c> when <paramref name="isReplay"/>, <see cref="Result.IsReplay"/>,
    /// or <see cref="IIdempotentReplayResult.IsReplay"/> is true.
    /// </summary>
    public static IActionResult ToIdempotentOkResult<T>(
        this ControllerBase controller,
        Result<T> result,
        bool isReplay,
        object? responseBody = null
    )
    {
        if (!result.IsSuccess)
            return controller.ErrorResult(result.Error);

        if (
            isReplay
            || result.IsReplay()
            || (result.IsSuccess && result.Value is IIdempotentReplayResult { IsReplay: true })
        )
            controller.MarkIdempotentReplay();

        return controller.Ok(responseBody ?? result.Value);
    }

    /// <summary>
    /// Returns <c>200 OK</c> and appends <c>Idempotency-Replayed: true</c> when <see cref="Result.IsReplay"/>
    /// or <see cref="IIdempotentReplayResult.IsReplay"/> is true.
    /// Does not require callers to supply custom replay selectors.
    /// </summary>
    public static IActionResult ToIdempotentOkResult<T>(
        this ControllerBase controller,
        Result<T> result,
        object? responseBody = null
    ) =>
        controller.ToIdempotentOkResult(
            result,
            result.IsReplay()
                || (result.IsSuccess && result.Value is IIdempotentReplayResult { IsReplay: true }),
            responseBody
        );

    /// <summary>
    /// Returns <c>200 OK</c> and appends <c>Idempotency-Replayed: true</c> when <see cref="Result.IsReplay"/>
    /// or <see cref="IIdempotentReplayResult.IsReplay"/> is true, projecting the payload via <paramref name="responseBodySelector"/>.
    /// Does not require callers to supply custom replay selectors.
    /// </summary>
    public static IActionResult ToIdempotentOkResult<T>(
        this ControllerBase controller,
        Result<T> result,
        Func<T, object?> responseBodySelector
    )
    {
        if (!result.IsSuccess)
            return controller.ErrorResult(result.Error);

        var value = result.Value;
        if (result.IsReplay() || value is IIdempotentReplayResult { IsReplay: true })
            controller.MarkIdempotentReplay();

        return controller.Ok(responseBodySelector(value));
    }

    /// <summary>
    /// Returns <c>200 OK</c> for a non-generic <see cref="Result"/> and appends <c>Idempotency-Replayed: true</c> when <see cref="Result.IsReplay"/> is true.
    /// </summary>
    public static IActionResult ToIdempotentOkResult(
        this ControllerBase controller,
        Result result,
        object? responseBody = null
    )
    {
        if (!result.IsSuccess)
            return controller.ErrorResult(result.Error);

        if (result.IsReplay())
            controller.MarkIdempotentReplay();

        return responseBody is null ? controller.Ok() : controller.Ok(responseBody);
    }

    /// <summary>
    /// Returns <c>200 OK</c> and appends <c>Idempotency-Replayed: true</c> when <paramref name="isReplaySelector"/>,
    /// <see cref="Result.IsReplay"/>, or <see cref="IIdempotentReplayResult.IsReplay"/> returns true.
    /// </summary>
    public static IActionResult ToIdempotentOkResult<T>(
        this ControllerBase controller,
        Result<T> result,
        Func<T, bool> isReplaySelector
    )
    {
        if (!result.IsSuccess)
            return controller.ErrorResult(result.Error);

        var value = result.Value;
        if (
            result.IsReplay()
            || isReplaySelector(value)
            || value is IIdempotentReplayResult { IsReplay: true }
        )
            controller.MarkIdempotentReplay();

        return controller.Ok(value);
    }

    /// <summary>
    /// Returns <c>200 OK</c> for an unwrapped value and appends <c>Idempotency-Replayed: true</c> when <paramref name="isReplay"/> is true.
    /// </summary>
    public static IActionResult ToIdempotentOkResult<T>(
        this ControllerBase controller,
        T value,
        bool isReplay
    )
    {
        if (isReplay)
            controller.MarkIdempotentReplay();

        return controller.Ok(value);
    }

    /// <summary>
    /// Returns a standardized 400 Bad Request <see cref="ErrorResponse"/>.
    /// </summary>
    public static IActionResult BadRequestError(
        this ControllerBase controller,
        string message,
        string code = ErrorCodes.ValidationFailed
    ) => controller.BadRequest(new ErrorResponse(StatusCodes.Status400BadRequest, code, message));

    /// <summary>
    /// Returns a standardized 404 Not Found <see cref="ErrorResponse"/>.
    /// </summary>
    public static IActionResult NotFoundError(
        this ControllerBase controller,
        string message,
        string code = ErrorCodes.NotFound
    ) => controller.NotFound(new ErrorResponse(StatusCodes.Status404NotFound, code, message));

    /// <summary>
    /// Returns a standardized 422 Unprocessable Entity <see cref="ErrorResponse"/>.
    /// </summary>
    public static IActionResult UnprocessableError(
        this ControllerBase controller,
        string message,
        string code = ErrorCodes.ValidationFailed
    ) =>
        controller.UnprocessableEntity(
            new ErrorResponse(StatusCodes.Status422UnprocessableEntity, code, message)
        );

    /// <summary>
    /// Returns a standardized 409 Conflict <see cref="ErrorResponse"/>.
    /// </summary>
    public static IActionResult ConflictError(
        this ControllerBase controller,
        string message,
        string code = ErrorCodes.OperationConflict
    ) => controller.Conflict(new ErrorResponse(StatusCodes.Status409Conflict, code, message));

    /// <summary>
    /// Returns a standardized 401 Unauthorized <see cref="ErrorResponse"/>.
    /// </summary>
    public static IActionResult UnauthorizedError(
        this ControllerBase controller,
        string message,
        string code = ErrorCodes.Unauthorized
    ) =>
        controller.Unauthorized(
            new ErrorResponse(StatusCodes.Status401Unauthorized, code, message)
        );

    /// <summary>
    /// Returns a standardized 403 Forbidden <see cref="ErrorResponse"/>.
    /// </summary>
    public static IActionResult ForbiddenError(
        this ControllerBase controller,
        string message,
        string code = ErrorCodes.Forbidden
    ) =>
        controller.StatusCode(
            StatusCodes.Status403Forbidden,
            new ErrorResponse(StatusCodes.Status403Forbidden, code, message)
        );
}
