using AstraFlow.Mediator;
using Core.Application.Common;

namespace Entitlements.Application.Commands.SignupContent.UpdateSignupCustomerLogo;

/// <summary>Updates an existing customer logo.</summary>
public sealed record UpdateSignupCustomerLogoCommand(
    string Id,
    string Name,
    string AssetUrl,
    bool IsRealData
) : ICommand;
