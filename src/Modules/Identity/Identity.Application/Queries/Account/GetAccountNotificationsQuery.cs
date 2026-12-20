using AstraFlow.Mediator;
using Core.Application.Common;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Account;

namespace Identity.Application.Queries.Account;

/// <summary>
/// Query for GET /api/v1/account/notifications (Page 8: Live Notification Preferences, Quiet Hours & Feed).
/// </summary>
public sealed record GetAccountNotificationsQuery()
    : IQuery<Result<AccountNotificationsDto>>,
        ISovereignSelfAccountRequest;
