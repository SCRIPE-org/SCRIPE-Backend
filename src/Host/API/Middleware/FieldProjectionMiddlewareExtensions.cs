namespace API.Middleware;

/// <summary>
/// Extension methods for registering <see cref="FieldProjectionMiddleware"/>.
/// </summary>
public static class FieldProjectionMiddlewareExtensions
{
    /// <summary>
    /// Adds field-level security JSON projection middleware to the HTTP request pipeline.
    /// </summary>
    public static IApplicationBuilder UseFieldProjection(this IApplicationBuilder app)
    {
        return app.UseMiddleware<FieldProjectionMiddleware>();
    }
}
