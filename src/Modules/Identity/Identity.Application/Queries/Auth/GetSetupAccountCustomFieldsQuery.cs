using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Application.Abstractions;

namespace Identity.Application.Queries.Auth;

/// <summary>
/// Get custom fields and existing values for an account being set up (public endpoint, no auth required).
/// </summary>
public sealed record GetSetupAccountCustomFieldsQuery(string Token)
    : IQuery<Result<IReadOnlyList<SetupCustomFieldDto>>>,
        IPreAuthRlsRequest;
