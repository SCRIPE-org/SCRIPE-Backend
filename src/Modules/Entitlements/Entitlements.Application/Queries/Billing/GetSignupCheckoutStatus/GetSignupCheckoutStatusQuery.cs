using Entitlements.Application.DTOs;

namespace Entitlements.Application.Queries.Billing.GetSignupCheckoutStatus;

public sealed record GetSignupCheckoutStatusQuery(string SessionId)
    : IQuery<Result<SignupCheckoutStatusResponse>>;
