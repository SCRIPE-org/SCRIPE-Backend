using System.Reflection;
using Core.Application.Common;
using Microsoft.AspNetCore.Mvc.Filters;

namespace API.Filters;

/// <summary>
/// Global MVC action filter that normalizes common pagination inputs (<c>page</c>,
/// <c>pageNumber</c>, <c>pageSize</c>, <c>perPage</c>) across all controllers before action
/// execution so negative pages or oversized <c>pageSize</c> requests cannot trigger DoS.
/// </summary>
public sealed class PaginationNormalizationFilter : IActionFilter
{
    public void OnActionExecuting(ActionExecutingContext context)
    {
        if (context.ActionArguments.Count == 0)
            return;

        foreach (var key in context.ActionArguments.Keys.ToArray())
        {
            var value = context.ActionArguments[key];
            if (value is null)
                continue;

            if (value is int intValue)
            {
                if (IsPageArgument(key))
                {
                    context.ActionArguments[key] = PaginationBounds.NormalizePage(intValue);
                }
                else if (IsPageSizeArgument(key))
                {
                    context.ActionArguments[key] = PaginationBounds.NormalizePageSize(intValue);
                }

                continue;
            }

            NormalizeObjectProperties(value);
        }
    }

    public void OnActionExecuted(ActionExecutedContext context) { }

    private static bool IsPageArgument(string name) =>
        string.Equals(name, "page", StringComparison.OrdinalIgnoreCase)
        || string.Equals(name, "pageNumber", StringComparison.OrdinalIgnoreCase);

    private static bool IsPageSizeArgument(string name) =>
        string.Equals(name, "pageSize", StringComparison.OrdinalIgnoreCase)
        || string.Equals(name, "perPage", StringComparison.OrdinalIgnoreCase);

    private static void NormalizeObjectProperties(object arg)
    {
        var type = arg.GetType();
        if (type.IsPrimitive || type == typeof(string) || type.IsEnum)
            return;

        foreach (
            var prop in type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
        )
        {
            if (
                prop.PropertyType != typeof(int)
                || !prop.CanRead
                || !prop.CanWrite
                || prop.GetIndexParameters().Length > 0
            )
            {
                continue;
            }

            var current = (int)prop.GetValue(arg)!;
            if (IsPageArgument(prop.Name))
            {
                var normalized = PaginationBounds.NormalizePage(current);
                if (normalized != current)
                    prop.SetValue(arg, normalized);
            }
            else if (IsPageSizeArgument(prop.Name))
            {
                var normalized = PaginationBounds.NormalizePageSize(current);
                if (normalized != current)
                    prop.SetValue(arg, normalized);
            }
        }
    }
}
