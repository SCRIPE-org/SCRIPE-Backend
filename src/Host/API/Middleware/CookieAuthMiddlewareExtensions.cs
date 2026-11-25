namespace API.Middleware;

/// <summary>
/// Extension methods for registering <see cref="CookieAuthMiddleware"/>.
/// </summary>
public static class CookieAuthMiddlewareExtensions
{
    /// <summary>
    /// Registers <see cref="CookieAuthMiddleware"/> in the HTTP request pipeline.
    /// </summary>
    public static IApplicationBuilder UseCookieAuth(this IApplicationBuilder builder)
    {
        return builder.UseMiddleware<CookieAuthMiddleware>();
    }
}
