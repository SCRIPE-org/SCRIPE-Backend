using Identity.Domain.Entities;

namespace Identity.Application.Abstractions;

/// <summary>Restricts the anonymous completion request to its stored signup tenant.</summary>
public interface ISignupTenantScope
{
    /// <summary>Returns null when the request cannot assume the verified session tenant.</summary>
    IDisposable? TryEnter(SignupSession session);
}
