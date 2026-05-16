using AstraFlow.Mediator;
using Identity.Application.DTOs.Admin;
using Core.Application.Common;

namespace Identity.Application.Queries.Admin;

/// <summary>
/// Get admin by ID query
/// </summary>
public sealed record GetAdminByIdQuery(string EncryptedId) : IRequest<Result<AdminResponse>>;
