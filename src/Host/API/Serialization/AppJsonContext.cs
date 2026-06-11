
using System.Text.Json.Serialization;
using Core.Application.Common;
using global::Identity.Application.DTOs.Admin;
using global::Identity.Application.DTOs.Auth;
using global::Identity.Application.DTOs.Permission;
using global::Identity.Application.DTOs.Role;
using global::Identity.Application.DTOs.Tenant;
using global::Identity.Application.DTOs.User;

namespace API.Serialization;

/// <summary>
/// JSON source generator context for frequently serialized DTOs.
/// P1.9 — Enables compile-time serialization metadata for hot path types,
/// avoiding reflection-based serialization overhead at runtime.
/// </summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
)]
// Core
[JsonSerializable(typeof(ErrorResponse))]
// Auth
[JsonSerializable(typeof(TokenResponse))]
[JsonSerializable(typeof(OtpSendResponse))]
[JsonSerializable(typeof(ActiveSessionResponse))]
[JsonSerializable(typeof(List<ActiveSessionResponse>))]
// Admin
[JsonSerializable(typeof(AdminResponse))]
[JsonSerializable(typeof(AdminListResponse))]
[JsonSerializable(typeof(AdminRoleResponse))]
[JsonSerializable(typeof(List<AdminListResponse>))]
// Role
[JsonSerializable(typeof(RoleResponse))]
[JsonSerializable(typeof(RoleListItemResponse))]
[JsonSerializable(typeof(RoleListResponse))]
[JsonSerializable(typeof(RolePermissionResponse))]
[JsonSerializable(typeof(List<RoleListItemResponse>))]
// Permission
[JsonSerializable(typeof(PermissionResponse))]
[JsonSerializable(typeof(PermissionListResponse))]
[JsonSerializable(typeof(List<PermissionResponse>))]
// Tenant
[JsonSerializable(typeof(TenantResponse))]
[JsonSerializable(typeof(TenantListResponse))]
[JsonSerializable(typeof(TenantStatsResponse))]
[JsonSerializable(typeof(List<TenantListResponse>))]
// User
[JsonSerializable(typeof(UserResponse))]
[JsonSerializable(typeof(UserListResponse))]
[JsonSerializable(typeof(List<UserListResponse>))]
public partial class AppJsonContext : JsonSerializerContext;
