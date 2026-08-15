using Core.Application.Common;
using Microsoft.AspNetCore.Mvc;

namespace API.Extensions;

/// <summary>
/// Translates a failed <see cref="Result"/>/<see cref="Result{T}"/> into a status-code-correct
/// <see cref="IActionResult"/> via <see cref="ErrorResponse.FromError"/>.
///
/// <para>
/// A handful of controllers had drifted into wrapping <c>ErrorResponse.FromError(error)</c>
/// inside a hand-picked status helper (e.g. <c>BadRequest(ErrorResponse.FromError(error))</c>)
/// that does not necessarily match what <c>FromError</c> actually computed for that error's
/// <see cref="ErrorType"/> — the JSON body's own <c>statusCode</c> field could say 404 while the
/// real HTTP response status stayed 400. This extension makes that class of bug structurally
/// impossible: the wire status and the body's <c>statusCode</c> field are always set from the
/// exact same <see cref="ErrorResponse"/> instance, so they can never drift apart.
/// </para>
/// </summary>
public static class ErrorResultExtensions
{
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
}
