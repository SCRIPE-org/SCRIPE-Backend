using Core.Application.Messaging;
using Identity.Application.DTOs.Admin;

namespace Identity.Application.Queries.Admin;

/// <summary>
/// Get admin by ID query
/// </summary>
public sealed record GetAdminByIdQuery(string EncryptedId) : IQuery<AdminResponse>;
