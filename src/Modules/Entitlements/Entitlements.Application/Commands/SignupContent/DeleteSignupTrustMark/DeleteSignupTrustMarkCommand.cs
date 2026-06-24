using Core.Application.Caching;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Entitlements.Application.Commands.SignupContent.DeleteSignupTrustMark;

/// <summary>Soft-deletes a non-system trust mark.</summary>
public sealed record DeleteSignupTrustMarkCommand(string Id) : ICommand, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["SignupTrustMark:"];
}
