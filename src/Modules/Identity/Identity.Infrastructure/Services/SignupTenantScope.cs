using Core.Application.Abstractions;
using Identity.Application.Abstractions;
using Identity.Domain.Entities;
using Microsoft.AspNetCore.Http;

namespace Identity.Infrastructure.Services;

/// <summary>Uses the existing anonymous tenant resolver for the duration of signup completion.</summary>
internal sealed class SignupTenantScope(IHttpContextAccessor accessor, ICurrentUser currentUser)
    : ISignupTenantScope
{
    private const string GuestTenantKey = "GuestTenantId";

    public IDisposable? TryEnter(SignupSession session)
    {
        var context = accessor.HttpContext;
        if (
            context is null
            || currentUser.IsAuthenticated
            || currentUser.Id.HasValue
            || currentUser.ClaimTenantId.HasValue
            || currentUser.ContextTenantId.HasValue
            || session.TenantId is not Guid tenantId
            || tenantId == Guid.Empty
        )
            return null;

        var items = context.Items;
        var hadTenant = items.TryGetValue(GuestTenantKey, out var existing);
        if (hadTenant && !tenantId.Equals(existing))
            return null;

        var lease = new Lease(items, hadTenant);
        if (!hadTenant)
            items[GuestTenantKey] = tenantId;

        try
        {
            if (currentUser.TenantId == tenantId)
                return lease;
        }
        catch
        {
            lease.Dispose();
            throw;
        }

        lease.Dispose();
        return null;
    }

    private sealed class Lease(IDictionary<object, object?> items, bool hadTenant) : IDisposable
    {
        public void Dispose()
        {
            if (!hadTenant)
                items.Remove(GuestTenantKey);
        }
    }
}
