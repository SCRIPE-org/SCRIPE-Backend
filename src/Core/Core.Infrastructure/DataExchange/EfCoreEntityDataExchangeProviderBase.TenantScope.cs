using System.Linq.Expressions;
using System.Reflection;
using Core.Domain.Abstractions;

namespace Core.Infrastructure.DataExchange;

public abstract partial class EfCoreEntityDataExchangeProviderBase<TEntity, TDbContext>
{
    private static readonly PropertyInfo? s_tenantIdProperty = ResolveTenantIdProperty();

    /// <summary>
    /// Explicitly opts a tenantless reference entity out of mandatory tenant scoping.
    /// Defaults to <see langword="false"/> so every data-exchange provider fails closed if its
    /// entity neither implements <see cref="ITenantAwareEntity"/> nor exposes a <c>TenantId</c>
    /// property.
    /// </summary>
    protected virtual bool AllowTenantlessEntity => false;

    /// <summary>
    /// Applies mandatory tenant isolation after <c>IgnoreQueryFilters()</c> across all base
    /// count, preload, lookup, and export queries. Supports both <see cref="ITenantAwareEntity"/>
    /// and entities exposing a public <c>TenantId</c> (<see cref="Guid"/> or <see cref="Guid?"/>)
    /// property; fails closed with <see cref="InvalidOperationException"/> otherwise unless
    /// <see cref="AllowTenantlessEntity"/> is explicitly overridden to <see langword="true"/>.
    /// </summary>
    protected IQueryable<TEntity> ApplyStrictTenantScope(IQueryable<TEntity> query, Guid tenantId)
    {
        if (tenantId == Guid.Empty)
        {
            throw new InvalidOperationException(
                $"Data exchange query for '{typeof(TEntity).Name}' requires a non-empty tenant identifier."
            );
        }

        if (typeof(ITenantAwareEntity).IsAssignableFrom(typeof(TEntity)))
        {
            return query.Where(x => ((ITenantAwareEntity)x).TenantId == tenantId);
        }

        if (s_tenantIdProperty is not null)
        {
            return query.Where(BuildTenantIdPredicate(s_tenantIdProperty, tenantId));
        }

        if (AllowTenantlessEntity)
        {
            return query;
        }

        throw new InvalidOperationException(
            $"Data exchange entity '{typeof(TEntity).Name}' does not implement ITenantAwareEntity "
                + "or expose a TenantId property. Override AllowTenantlessEntity = true only for "
                + "explicitly tenantless reference entities."
        );
    }

    private static PropertyInfo? ResolveTenantIdProperty()
    {
        var prop = typeof(TEntity).GetProperty(
            "TenantId",
            BindingFlags.Public | BindingFlags.Instance
        );
        if (prop is null || !prop.CanRead)
        {
            return null;
        }

        return prop.PropertyType == typeof(Guid) || prop.PropertyType == typeof(Guid?)
            ? prop
            : null;
    }

    private static Expression<Func<TEntity, bool>> BuildTenantIdPredicate(
        PropertyInfo property,
        Guid tenantId
    )
    {
        var parameter = Expression.Parameter(typeof(TEntity), "entity");
        var member = Expression.Property(parameter, property);
        var constant =
            property.PropertyType == typeof(Guid?)
                ? Expression.Constant((Guid?)tenantId, typeof(Guid?))
                : Expression.Constant(tenantId, typeof(Guid));
        var equals = Expression.Equal(member, constant);
        return Expression.Lambda<Func<TEntity, bool>>(equals, parameter);
    }
}
