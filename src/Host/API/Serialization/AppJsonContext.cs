using System.Text.Json.Serialization;
using Core.Application.Common;
using global::Identity.Application.DTOs.Account;
using global::Identity.Application.DTOs.Admin;
using global::Identity.Application.DTOs.Auth;
using global::Identity.Application.DTOs.Menu;
using global::Identity.Application.DTOs.Permission;
using global::Identity.Application.DTOs.Role;
using global::Identity.Application.DTOs.Tenant;
using global::Identity.Application.DTOs.CustomerAccount;
using global::Identity.Application.Queries.Menu;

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
[JsonSerializable(typeof(EffectiveLandingDiagnosticResponse))]
[JsonSerializable(typeof(LandingResolutionCandidateTraceDto))]
[JsonSerializable(typeof(WorkspaceEntryDiagnosticDto))]
[JsonSerializable(typeof(WorkspaceEntryCandidateTraceDto))]
[JsonSerializable(typeof(List<WorkspaceEntryDiagnosticDto>))]
[JsonSerializable(typeof(List<WorkspaceEntryCandidateTraceDto>))]
[JsonSerializable(typeof(List<AdminListResponse>))]
// Account
[JsonSerializable(typeof(AccountPreferencesDto))]
[JsonSerializable(typeof(StartupPreferenceEntryDto))]
[JsonSerializable(typeof(SetAdminWorkspaceEntryRequest))]
[JsonSerializable(typeof(AdminWorkspaceEntryPreferenceDto))]
// Navigation & Menu
[JsonSerializable(typeof(AuthorizedNavigationResponse))]
[JsonSerializable(typeof(WorkspaceMenuGroup))]
[JsonSerializable(typeof(MenuItemResponse))]
[JsonSerializable(typeof(LandingResolutionDto))]
[JsonSerializable(typeof(AuthorizedRouteDescriptor))]
[JsonSerializable(typeof(AuthorizedRoutesResponse))]
[JsonSerializable(typeof(WorkspaceStub))]
[JsonSerializable(typeof(LandingTargetsCatalogResponse))]
[JsonSerializable(typeof(LandingTargetWorkspaceDto))]
[JsonSerializable(typeof(LandingTargetMenuItemDto))]
// Role
[JsonSerializable(typeof(RoleResponse))]
[JsonSerializable(typeof(RoleListItemResponse))]
[JsonSerializable(typeof(RoleListResponse))]
[JsonSerializable(typeof(RolePermissionResponse))]
[JsonSerializable(typeof(List<RoleListItemResponse>))]
[JsonSerializable(typeof(RoleWorkspaceEntryPolicyItemRequest))]
[JsonSerializable(typeof(UpsertRoleWorkspaceEntriesRequest))]
[JsonSerializable(typeof(RoleWorkspaceEntryPolicyDto))]
[JsonSerializable(typeof(List<RoleWorkspaceEntryPolicyDto>))]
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
[JsonSerializable(typeof(CustomerAccountResponse))]
[JsonSerializable(typeof(CustomerAccountListResponse))]
public partial class AppJsonContext : JsonSerializerContext;
