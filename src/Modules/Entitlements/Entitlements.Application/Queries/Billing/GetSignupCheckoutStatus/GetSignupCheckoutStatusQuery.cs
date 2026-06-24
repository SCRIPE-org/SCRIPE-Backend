using Entitlements.Application.DTOs;

namespace Entitlements.Application.Queries.Billing.GetSignupCheckoutStatus;

/// <summary>
/// Query criteria record used to fetch records for get signup checkout status query.
/// Contains fields such as SessionId.
/// </summary>
public sealed record GetSignupCheckoutStatusQuery(string SessionId)
    : IQuery<Result<SignupCheckoutStatusResponse>>;
