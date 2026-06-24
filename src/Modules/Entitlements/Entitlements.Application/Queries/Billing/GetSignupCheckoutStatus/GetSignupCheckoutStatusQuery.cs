using Entitlements.Application.DTOs;

namespace Entitlements.Application.Queries.Billing.GetSignupCheckoutStatus;

/// <summary>
/// Query to fetch get signup checkout status information.
/// </summary>
public sealed record GetSignupCheckoutStatusQuery(string SessionId)
    : IQuery<Result<SignupCheckoutStatusResponse>>;
