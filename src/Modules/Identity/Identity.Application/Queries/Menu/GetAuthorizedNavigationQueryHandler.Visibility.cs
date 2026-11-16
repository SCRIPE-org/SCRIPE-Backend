using Identity.Domain.Entities;

namespace Identity.Application.Queries.Menu;

/// <summary>
/// Partial implementation of <see cref="GetAuthorizedNavigationQueryHandler"/> applying tenant menu overrides and visibility rules.
/// </summary>
public sealed partial class GetAuthorizedNavigationQueryHandler
{
    private static List<MenuItem> ApplyOverrides(
        List<MenuItem> items,
        IReadOnlyDictionary<Guid, TenantMenuOverride> overrides
    )
    {
        var result = new List<MenuItem>(items.Count);

        foreach (var item in items)
        {
            if (!overrides.TryGetValue(item.Id, out var ov))
            {
                result.Add(item);
                continue;
            }

            if (ov.IsHidden)
            {
                continue;
            }

            var clone = item.ShallowClone();
            if (!string.IsNullOrEmpty(ov.NameEnOverride))
            {
                clone.NameEn = ov.NameEnOverride;
            }

            if (!string.IsNullOrEmpty(ov.NameArOverride))
            {
                clone.NameAr = ov.NameArOverride;
            }

            if (ov.OrderOverride.HasValue)
            {
                clone.Order = ov.OrderOverride.Value;
            }

            if (ov.ParentMenuItemIdOverride.HasValue)
            {
                clone.ParentMenuItemId =
                    ov.ParentMenuItemIdOverride.Value == Guid.Empty
                        ? null
                        : ov.ParentMenuItemIdOverride.Value;
            }

            result.Add(clone);
        }

        return result;
    }
}
