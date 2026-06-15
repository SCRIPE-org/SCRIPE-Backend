using AstraFlow.Mediator;
using Core.Application.Common;

namespace Entitlements.Application.Commands.SignupContent.CreateSignupCustomerLogo;

/// <summary>Creates a new customer logo on the signup welcome screen.</summary>
public sealed record CreateSignupCustomerLogoCommand(
    string Key,
    string Name,
    string AssetUrl,
    bool IsRealData
) : ICommand<string>;
