using System;
using System.Collections.Generic;

namespace Core.Application.Common;

/// <summary>
/// Defines the feature gate policy registry that classifies commands into packaged features,
/// numeric limits, public/auth exclusions, internal webhooks, or platform administration.
/// </summary>
public static class FeatureGatePolicyRegistry
{
    // Category C: Public / Auth / Bootstrap (Prevent lockout on authentication and seeding)
    public static readonly HashSet<string> PublicAuthBootstrapCommands = new()
    {
        "AdminLoginCommand",
        "RegisterCustomerAccountCommand",
        "VerifyEmailCommand",
        "SeedDatabaseCommand",
        "SeedSystemPermissionsCommand",
        "VerifyOtpCommand",
        "ExchangePluginTokenCommand",
        "AbandonSignupSessionCommand",
        "ActivateAccountCommand",
        "AdminRequestPasswordResetCommand",
        "AdminResetPasswordWithOtpCommand",
        "AdminVerifyResetOtpCommand",
        "AuthenticateExternalSamlUserCommand",
        "BeginPasskeyAuthenticationCommand",
        "BeginPasskeyRegistrationCommand",
        "BootstrapAdminPinsCommand",
        "CancelPendingSignupCheckoutCommand",
        "ChangeAdminPasswordCommand",
        "ChangeCustomerAccountPasswordCommand",
        "ForceCustomerAccountChangePasswordCommand",
        "CompleteOidcWorkspaceSelectionCommand",
        "CompletePasskeyRegistrationCommand",
        "CompleteSamlLoginCommand",
        "Confirm2FACommand",
        "ConfirmCustomerAccount2FACommand",
        "ConsumeSignupSessionCommand",
        "CreateBillingPortalCommand",
        "CreateCheckoutSessionCommand",
        "CreateSignupCheckoutSessionCommand",
        "Disable2FACommand",
        "ResetAdminMfaCommand",
        "DisableCustomerAccount2FACommand",
        "Enable2FACommand",
        "EnableCustomerAccount2FACommand",
        "ExternalLoginCommand",
        "InitiateOidcChallengeCommand",
        "PrepareChangePlanCommand",
        "ProcessOidcCallbackCommand",
        "RedeemExternalAuthHandoffCommand",
        "RefreshTokenCommand",
        "RegenerateBackupCodesCommand",
        "RegisterDeviceCommand",
        "RegisterTenantSelfServiceCommand",
        "RegisterCustomerAccountCommand",
        "RequestMagicLinkLoginCommand",
        "RequestPasswordResetCommand",
        "RequestPhoneOtpLoginCommand",
        "ResetPasswordWithOtpCommand",
        "RevokeAllSessionsCommand",
        "RevokeDeviceCommand",
        "RevokeRefreshTokenCommand",
        "RevokeSessionCommand",
        "SendAccountDossierVerificationCommand",
        "SendEmailVerificationCommand",
        "SendPhoneVerificationCommand",
        "SendSignupOtpCommand",
        "StopImpersonationCommand",
        "SubmitContactSalesLeadCommand",
        "SubmitOnboardingAnswerCommand",
        "SwitchTenantContextCommand",
        "SyncCurrentTenantConnectAccountCommand",
        "UpdateDeveloperProfileCommand",
        "UpdateAccountDossierCommand",
        "CustomerAccountLoginCommand",
        "ValidatePromoCodeCommand",
        "ValidateTenantPromotionCodeCommand",
        "Verify2FACommand",
        "VerifyDeveloperCommand",
        "VerifyEmailCommand",
        "VerifyMagicLinkLoginCommand",
        "VerifyPasskeyAuthenticationCommand",
        "VerifyPhoneCommand",
        "VerifyPhoneOtpLoginCommand",
        "VerifySignupOtpCommand",
        "VerifyCustomerAccount2FACommand",
        "AttachCheckoutToSignupSessionCommand",
        "CreateQrSessionCommand",
        "ApproveQrSessionCommand",
        "RejectQrSessionCommand",
        "RemovePasskeyCommand",
        "RenamePasskeyCommand",
        "BiometricSudoVerifyCommand",
        "ResendAccountSetupEmailCommand",
        "LinkAdminExternalAccountCommand",
        "InitiateAdminExternalLoginLinkCommand",
        "UnlinkAdminExternalAccountCommand",
        "LinkCustomerAccountExternalAccountCommand",
        "UnlinkCustomerAccountExternalAccountCommand",
        "UpsertAccountCredentialCommand",
        "DeleteAccountCredentialCommand",
        "UpdateAccountSecurityCommand",
        "UpsertAccountDeviceCommand",
        "DeleteAccountDeviceCommand",
        "CreateAccountGovernanceActionCommand",
        "RevokeAccountDelegationCommand",
        "CreateInspectorPassCommand",
        "UpdateAccountPrivacyCommand",
        "ExportAccountPortabilityArchiveCommand",
        "UpdateAccountPreferencesCommand",
        "PatchAccountRecordDisplayPreferencesCommand",
        "SetAdminWorkspaceEntryCommand",
        "ResetAdminWorkspaceEntryCommand",
        "UpdateAccountAccessibilityCommand",
        "UpdateAccountAiCopilotCommand",
        "UpdateAccountNotificationsCommand",
        "CreateAccountPlanActionCommand",
        "CreateAccountBillingItemCommand",
        "CreateAccountIntegrationItemCommand",
        "DeleteAccountIntegrationItemCommand",
        "BeginSudoPasskeyCommand",
        "VerifySudoCommand",
        "LockSudoCommand",
        "RollPersonalAccessTokenCommand",
        "ForceChangePasswordCommand",
    };

    // Category D: Provider Webhook / Internal / Subcommands / Queries (Safe & Non-billable)
    public static readonly HashSet<string> ProviderWebhookInternalCommands = new()
    {
        "ProcessStripeWebhookCommand",
        "ReconcileTrialSubscriptionsCommand",
        "MarkAsReadCommand",
        "MarkAllAsReadCommand",
        "DeleteNotificationCommand",
        "UpdatePreferencesCommand",
        "CancelEmailCommand",
        "ResendEmailCommand",
        "GetDeletedItemsQuery",
        "CheckQrSessionStatusCommand",
        "ProcessChargeRefundedCommand",
        "ProcessCheckoutAsyncPaymentFailedCommand",
        "ProcessCheckoutExpiredCommand",
        "ProcessConnectWebhookCommand",
        "ProcessInvoicePaidCommand",
        "ProcessPaymentFailedCommand",
        "ProcessPaymentIntentSucceededCommand",
        "ProcessPaymobWebhookCommand",
        "ProcessPayPalWebhookCommand",
        "ProcessStripeCheckoutCompletedCommand",
        "ProcessSubscriptionDeletedCommand",
        "ProcessSubscriptionUpdatedCommand",
        "ProcessTrialWillEndCommand",
    };

    // Category E: Platform-Only Administration (System tenant lifecycle, edition, and extension registry commands)
    public static readonly HashSet<string> PlatformAdministrationCommands = new()
    {
        // Tenant Lifecycle
        "CreateTenantCommand",
        "UpdateTenantCommand",
        "DeleteTenantCommand",
        "ManageTenantSubscriptionCommand",
        "UpdateTenantSettingsCommand",
        "UpdateTenantSecurityPolicyCommand",
        "UpdateCurrentTenantSettingsCommand",
        "UpdateCurrentAdminSettingsCommand",
        "UpdateSystemSettingsCommand",
        "PublishTenantBrandingCommand",
        "DiscardDraftBrandingCommand",
        "ToggleSafeModeCommand",
        "RollbackTenantSettingsCommand",
        "ResetBrandingToDefaultCommand",
        "UploadTenantLogoCommand",
        "ConvertLeadToTenantCommand",
        "ConfigureTenantGatewayCommand",
        "VerifyTenantGatewayCommand",
        "ResyncTenantPermissionsCommand",
        "RemoveTenantGatewayCommand",
        // Compensating action for a just-failed CreateTenantCommand, sent in-process only
        // (never routed through a controller endpoint). Must always be allowed to run
        // regardless of feature flags — gating it could leave a partially-created,
        // subscription-less tenant unrecoverable if the flag were off.
        "RollbackTenantCreationCommand",
        // Lead Management (Internal CRM)
        "AddLeadNoteCommand",
        "AssignLeadCommand",
        "CreateLeadCommand",
        "SendLeadEmailCommand",
        "UpdateLeadStatusCommand",
        "UpdateLeadStatusByEncryptedIdCommand",
        // Edition & Billing Management
        "UpsertEditionCommand",
        "RetireEditionCommand",
        "CreateEditionCategoryCommand",
        "DeleteEditionCategoryCommand",
        "UpdateEditionCategoryCommand",
        "CreateEditionPromotionCommand",
        "DeleteEditionPromotionCommand",
        "UpdateEditionPromotionCommand",
        "CreateEditionVersionCommand",
        "PublishEditionVersionCommand",
        "CancelEditionVersionCommand",
        "UpdateEditionCommand",
        "DeleteEditionCommand",
        "ChangeEditionCommand",
        "ChangeUserPlanCommand",
        "ChangeCurrencyCommand",
        "SetEditionPricesCommand",
        "DirectApplyEditionFeaturesCommand",
        // Feature Definition Management
        "CreateFeatureCommand",
        "UpdateFeatureCommand",
        "DeleteFeatureCommand",
        "SetEditionFeatureCommand",
        "RemoveEditionFeatureCommand",
        "CreateTenantFeatureDefinitionCommand",
        "UpdateTenantFeatureDefinitionCommand",
        "DeleteTenantFeatureDefinitionCommand",
        "RemoveFeatureOverrideCommand",
        // Plan & Promotion Management
        "CreateTenantPlanPromotionCommand",
        "UpdateTenantPlanPromotionCommand",
        "DeleteTenantPlanPromotionCommand",
        "CreateTenantPlanCommand",
        "UpdateTenantPlanCommand",
        "DeleteTenantPlanCommand",
        "PublishTenantPlanCommand",
        "ArchiveTenantPlanCommand",
        // Theme & Branding Management
        "CreateThemeCommand",
        "UpdateThemeCommand",
        "DeleteThemeCommand",
        "DeprecateThemeCommand",
        "ApplyThemeCommand",
        "ToggleThemeFavoriteCommand",
        "DuplicateThemeCommand",
        "ReorderThemesCommand",
        // Workspace Management
        "CreateWorkspaceCommand",
        "UpdateWorkspaceCommand",
        "DeleteWorkspaceCommand",
        "ReorderWorkspacesCommand",
        "ToggleWorkspacePinCommand",
        // Onboarding Management
        "CreateOnboardingQuestionCommand",
        "UpdateOnboardingQuestionCommand",
        "DeleteOnboardingQuestionCommand",
        "RefreshOnboardingLinkCommand",
        "CreateAnswerOptionCommand",
        "UpdateAnswerOptionCommand",
        "DeleteAnswerOptionCommand",
        "ReorderAnswerOptionsCommand",
        "UpdateAnswerOptionConditionsCommand",
        // App Listings (Marketplace)
        "CreateAppCategoryCommand",
        "UpdateAppCategoryCommand",
        "DeleteAppCategoryCommand",
        "CreateAppListingCommand",
        "UpdateAppListingCommand",
        "DeleteAppListingCommand",
        "PublishAppListingCommand",
        "UnpublishAppListingCommand",
        "FeatureAppListingCommand",
        "SetAppPricingCommand",
        "DeleteAppReviewCommand",
        // Plugin Extension Management
        "InstallPluginCommand",
        "UninstallPluginCommand",
        "EnablePluginCommand",
        "DisablePluginCommand",
        "UpdatePluginSettingsCommand",
        // Global Systems & Payouts (Platform Admin Only)
        "ExecutePayoutCommand",
        "RefreshExchangeRatesCommand",
        "UpdateGlobalCommissionRateCommand",
        "UpdateTenantCommissionRateCommand",
        "TestPaymentGatewayConnectionCommand",
        "RetryCommissionInvoiceChargeCommand",
        "WaiveCommissionInvoiceCommand",
        // Identity / Role / Group administrative boundaries
        "AssignRoleToAdminCommand",
        "RemoveRoleFromAdminCommand",
        "SyncAdminRolesCommand",
        "DeleteAdminCommand",
        "UpdateAdminCommand",
        "UpdateAdminAvatarCommand",
        "RemoveAdminAvatarCommand",
        "CreateRoleCommand",
        "UpdateRoleCommand",
        "DeleteRoleCommand",
        "AssignPermissionsToRoleCommand",
        "RemovePermissionFromRoleCommand",
        "UpsertRoleWorkspaceEntriesCommand",
        "DeleteRoleWorkspaceEntryCommand",
        "BulkDeleteAllRolesCommand",
        "BulkDeleteRolesCommand",
        "CreateUserGroupCommand",
        "UpdateUserGroupCommand",
        "DeleteUserGroupCommand",
        "AddMembersToGroupCommand",
        "RemoveMemberFromGroupCommand",
        "SetGroupRolesCommand",
        "SetGroupRestrictionsCommand",
        "BulkDeleteAllUserGroupsCommand",
        "BulkDeleteUserGroupsCommand",
        "BulkUpdateAllUserGroupsStatusCommand",
        "BulkUpdateUserGroupsStatusCommand",
        "CreateOAuthApplicationCommand",
        "UpdateOAuthApplicationCommand",
        "DeleteOAuthApplicationCommand",
        "RegenerateOAuthSecretCommand",
        "GrantScopedAccessCommand",
        "RevokeScopedAccessCommand",
        "TestIdentityProviderConnectionCommand",
        "CreateIdentityProviderCommand",
        "UpdateIdentityProviderCommand",
        "DeleteIdentityProviderCommand",
        "SetRoleMenuVisibilityCommand",
        "CreateMenuItemCommand",
        "UpdateMenuItemCommand",
        "DeleteMenuItemCommand",
        "ReorderMenuItemsCommand",
        "AddTenantDomainCommand",
        "UpdateTenantDomainCommand",
        "RemoveTenantDomainCommand",
        "SetPrimaryDomainCommand",
        "VerifyTenantDomainCommand",
        // User & Workspace Management (Tenant Level Admin)
        "UpdateCustomerAccountCommand",
        "DeleteCustomerAccountCommand",
        "SetCustomerAccountActiveCommand",
        "BulkDeleteCustomerAccountsCommand",
        "BulkUpdateCustomerAccountsStatusCommand",
        "SetAdminActiveCommand",
        // Maintenance & Search Index Backfills
        "BackfillBranchSearchNamesCommand",
        "BackfillPartyLookupSearchTermsCommand",
        // Subscription Billing lifecycle
        "SelfServiceSubscribeCommand",
        "RenewSubscriptionCommand",
        "RenewUserSubscriptionCommand",
        "ResumeSubscriptionCommand",
        "SuspendSubscriptionCommand",
        "CancelSubscriptionCommand",
        "CancelStripeSubscriptionCommand",
        "CancelUserSubscriptionCommand",
        "RevokeSubscriptionCommand",
        "RemoveOverrideCostCommand",
        "SetOverrideCostCommand",
        "TransferProtectionCommand",
        // Onboarding Welcome Content & Logos
        "UpdateSignupWelcomeContentCommand",
        "SetSignupContentModeCommand",
        "CreateSignupCustomerLogoCommand",
        "UpdateSignupCustomerLogoCommand",
        "DeleteSignupCustomerLogoCommand",
        "ReorderSignupCustomerLogosCommand",
        "CreateSignupTrustMarkCommand",
        "UpdateSignupTrustMarkCommand",
        "DeleteSignupTrustMarkCommand",
        "ReorderSignupTrustMarksCommand",
        "ConvertTrialCommand",
        "AssignEditionSelfServiceCommand",
        "CreateRecommendationRuleCommand",
        "UpdateRecommendationRuleCommand",
        "DeleteRecommendationRuleCommand",
        "BulkUpdateLeadStatusCommand",
        // Platform Key Management & Cryptography Administration
        "InitializeTenantEncryptionKeyCommand",
        "RotateTenantEncryptionKeyCommand",
        "RevokeTenantEncryptionKeyCommand",
        "StartTenantRewrapMigrationCommand",
        "CancelTenantRewrapMigrationCommand",
        "StartClusterRewrapMigrationCommand",
        "GrantOperationalScopeCommand",
        "RevokeOperationalScopeCommand",
    };

    // Category B: Handled at write boundary inside the handler (Numeric capacity features)
    public static readonly HashSet<string> NumericQuotaEnforcementCommands = new()
    {
        "CreateStaffMemberCommand",
        "CreateBranchCommand",
        "CreateDepartmentCommand",
        "CreateTeamCommand",
        "CreatePartyCommand",
        "CreateCustomFieldCommand",
        "CreateWorkItemCommand",
        "CreateApiKeyCommand",
        "CreateWebhookCommand",
        "SubmitDsrCommand",
        "CreateDsrCommand",
        "SendManualEmailCommand",
        "CreateMessageTemplateCommand",
        "StartUploadSessionCommand",
        "UploadChunkCommand",
        "CreateRetentionPolicyCommand",
        "GenerateComplianceReportCommand",
        "ApproveSubmissionCommand",
        "RejectSubmissionCommand",
        "RequestRevisionsCommand",
        "SendInvoiceEmailCommand",
        "CreatePaymentLinkCommand",
        "SubmitOnboardingAnswerCommand",
    };

    // Venue guest-experience commands with explicit handler or safety policies:
    // - Exchange resolves the tenant from a validated bearer token, then checks entitlement.
    // - Generate checks entitlement in its handler before creating a credential.
    // - Send delegates to Generate through the mediator before sending email.
    // - Revoke remains available as a tenant-scoped, permission-controlled security cleanup
    //   even after the commercial feature is disabled.
    public static readonly HashSet<string> VenueGuestExperiencePolicyCommands = new()
    {
        "ExchangeGuestSessionCommand",
        "GenerateGuestAccessCommand",
        "SendGuestLinkCommand",
        "RevokeGuestAccessCommand",
    };

    // Identity account commands with explicit in-handler feature or security policies:
    // - Deactivation is a Sudo-protected self-service security control available on every plan.
    // - Personal-access-token updates enforce the Integrations.ApiKeys entitlement in the handler.
    public static readonly HashSet<string> IdentityAccountPolicyCommands = new()
    {
        "DeactivateAccountCommand",
        "UpdatePersonalAccessTokenCommand",
    };

    // Consolidated Set of all Excluded Command Names
    private static readonly HashSet<string> ExcludedCommandNames = new();

    static FeatureGatePolicyRegistry()
    {
        ExcludedCommandNames.UnionWith(PublicAuthBootstrapCommands);
        ExcludedCommandNames.UnionWith(ProviderWebhookInternalCommands);
        ExcludedCommandNames.UnionWith(PlatformAdministrationCommands);
        ExcludedCommandNames.UnionWith(NumericQuotaEnforcementCommands);
        ExcludedCommandNames.UnionWith(VenueGuestExperiencePolicyCommands);
        ExcludedCommandNames.UnionWith(IdentityAccountPolicyCommands);
    }

    /// <summary>
    /// Checks if a given command type is excluded from the packaged feature requirement (IRequireFeature).
    /// </summary>
    public static bool IsExcluded(Type type)
    {
        if (
            type.Namespace != null
            && type.Namespace.StartsWith("CRM.Application", StringComparison.Ordinal)
        )
        {
            return PublicAuthBootstrapCommands.Contains(type.Name);
        }

        return ExcludedCommandNames.Contains(type.Name);
    }
}
