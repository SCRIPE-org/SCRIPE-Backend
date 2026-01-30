using Core.Application.Messaging;
using Identity.Application.DTOs.Menu;

namespace Identity.Application.Queries.Menu;

/// <summary>
/// Query to get menu items for the current authenticated admin.
/// Returns filtered menu tree based on admin's permissions and tenant scope.
/// </summary>
public sealed record GetMyMenuQuery() : IQuery<MyMenuResponse>;
