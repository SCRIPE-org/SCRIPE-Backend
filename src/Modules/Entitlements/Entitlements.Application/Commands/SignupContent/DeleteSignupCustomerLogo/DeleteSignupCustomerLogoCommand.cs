using Core.Application.Caching;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Entitlements.Application.Commands.SignupContent.DeleteSignupCustomerLogo;

/// <summary>Soft-deletes a non-system customer logo.</summary>
/// <summary>
/// Represents the DeleteSignupCustomerLogoCommand type.
/// </summary>
public sealed record DeleteSignupCustomerLogoCommand(string Id) : ICommand, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["SignupCustomerLogo:"];
}
