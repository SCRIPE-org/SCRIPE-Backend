using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the RenameTenantDomainsToSingular type.
    /// </summary>
    public partial class RenameTenantDomainsToSingular : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ADMINPASSKEYS_ADMINS_ADMINID",
                table: "ADMINPASSKEYS");

            migrationBuilder.DropForeignKey(
                name: "FK_ADMINROLES_ADMINS_ADMINID",
                table: "ADMINROLES");

            migrationBuilder.DropForeignKey(
                name: "FK_ADMINROLES_ROLES_ROLEID",
                table: "ADMINROLES");

            migrationBuilder.DropForeignKey(
                name: "FK_ADMINROLES_TENANTS_TENANTID",
                table: "ADMINROLES");

            migrationBuilder.DropForeignKey(
                name: "FK_ADMINS_TENANTS_TENANTID",
                table: "ADMINS");

            migrationBuilder.DropForeignKey(
                name: "FK_ADMINUSERGROUPS_ADMINS_ADMINID",
                table: "ADMINUSERGROUPS");

            migrationBuilder.DropForeignKey(
                name: "FK_ADMINUSERGROUPS_USERGROUPS_USERGROUPID",
                table: "ADMINUSERGROUPS");

            migrationBuilder.DropForeignKey(
                name: "FK_ADMINWORKSPACEPINS_ADMINS_ADMINID",
                table: "ADMINWORKSPACEPINS");

            migrationBuilder.DropForeignKey(
                name: "FK_ADMINWORKSPACEPINS_WORKSPACES_WORKSPACEID",
                table: "ADMINWORKSPACEPINS");

            migrationBuilder.DropForeignKey(
                name: "FK_DASHBOARDPRESETS_TENANTS_TENANTID",
                table: "DASHBOARDPRESETS");

            migrationBuilder.DropForeignKey(
                name: "FK_DEVICEREGISTRATIONS_ADMINS_ADMINID",
                table: "DEVICEREGISTRATIONS");

            migrationBuilder.DropForeignKey(
                name: "FK_DEVICEREGISTRATIONS_USERS_USERID",
                table: "DEVICEREGISTRATIONS");

            migrationBuilder.DropForeignKey(
                name: "FK_EXTERNALLOGINS_ADMINS_ADMINID",
                table: "EXTERNALLOGINS");

            migrationBuilder.DropForeignKey(
                name: "FK_EXTERNALLOGINS_IDENTITYPROVIDERS_IDENTITYPROVIDERID",
                table: "EXTERNALLOGINS");

            migrationBuilder.DropForeignKey(
                name: "FK_EXTERNALLOGINS_USERS_USERID",
                table: "EXTERNALLOGINS");

            migrationBuilder.DropForeignKey(
                name: "FK_IDENTITYPROVIDERS_TENANTS_TENANTID",
                table: "IDENTITYPROVIDERS");

            migrationBuilder.DropForeignKey(
                name: "FK_LOGINTHEMEPURCHASES_LOGINTHEMES_LOGINTHEMEID",
                table: "LOGINTHEMEPURCHASES");

            migrationBuilder.DropForeignKey(
                name: "FK_MENUITEMS_MENUITEMS_PARENTMENUITEMID",
                table: "MENUITEMS");

            migrationBuilder.DropForeignKey(
                name: "FK_MENUITEMS_WORKSPACES_WORKSPACEID",
                table: "MENUITEMS");

            migrationBuilder.DropForeignKey(
                name: "FK_OAUTHAPPLICATIONS_TENANTS_TENANTID",
                table: "OAUTHAPPLICATIONS");

            migrationBuilder.DropForeignKey(
                name: "FK_OTPCODES_ADMINS_ADMINID",
                table: "OTPCODES");

            migrationBuilder.DropForeignKey(
                name: "FK_OTPCODES_USERS_USERID",
                table: "OTPCODES");

            migrationBuilder.DropForeignKey(
                name: "FK_QRLOGINSESSIONS_ADMINS_APPROVEDBYADMINID",
                table: "QRLOGINSESSIONS");

            migrationBuilder.DropForeignKey(
                name: "FK_REFRESHTOKENS_ADMINS_ADMINID",
                table: "REFRESHTOKENS");

            migrationBuilder.DropForeignKey(
                name: "FK_REFRESHTOKENS_USERS_USERID",
                table: "REFRESHTOKENS");

            migrationBuilder.DropForeignKey(
                name: "FK_ROLEMENUITEMS_MENUITEMS_MENUITEMID",
                table: "ROLEMENUITEMS");

            migrationBuilder.DropForeignKey(
                name: "FK_ROLEMENUITEMS_ROLES_ROLEID",
                table: "ROLEMENUITEMS");

            migrationBuilder.DropForeignKey(
                name: "FK_ROLEPERMISSIONS_PERMISSIONS_PERMISSIONID",
                table: "ROLEPERMISSIONS");

            migrationBuilder.DropForeignKey(
                name: "FK_ROLEPERMISSIONS_ROLES_ROLEID",
                table: "ROLEPERMISSIONS");

            migrationBuilder.DropForeignKey(
                name: "FK_ROLES_TENANTS_TENANTID",
                table: "ROLES");

            migrationBuilder.DropForeignKey(
                name: "FK_SCOPEGRANTS_ADMINS_ADMINID",
                table: "SCOPEGRANTS");

            migrationBuilder.DropForeignKey(
                name: "FK_SCOPEGRANTS_PERMISSIONS_PERMISSIONID",
                table: "SCOPEGRANTS");

            migrationBuilder.DropForeignKey(
                name: "FK_SETTINGSAUDITLOGS_ADMINS_CHANGEDBYADMINID",
                table: "SETTINGSAUDITLOGS");

            migrationBuilder.DropForeignKey(
                name: "FK_SETTINGSAUDITLOGS_TENANTS_TENANTID",
                table: "SETTINGSAUDITLOGS");

            migrationBuilder.DropForeignKey(
                name: "FK_TENANTDOMAINS_TENANTS_TENANTID",
                table: "TENANTDOMAINS");

            migrationBuilder.DropForeignKey(
                name: "FK_TENANTMEMBERSHIPS_ADMINS_ADMINID",
                table: "TENANTMEMBERSHIPS");

            migrationBuilder.DropForeignKey(
                name: "FK_TENANTMEMBERSHIPS_TENANTS_MEMBERTENANTID",
                table: "TENANTMEMBERSHIPS");

            migrationBuilder.DropForeignKey(
                name: "FK_TENANTMENUOVERRIDES_MENUITEMS_MENUITEMID",
                table: "TENANTMENUOVERRIDES");

            migrationBuilder.DropForeignKey(
                name: "FK_TENANTPERMISSIONS_PERMISSIONS_PERMISSIONID",
                table: "TENANTPERMISSIONS");

            migrationBuilder.DropForeignKey(
                name: "FK_TENANTPERMISSIONS_TENANTS_TENANTID",
                table: "TENANTPERMISSIONS");

            migrationBuilder.DropForeignKey(
                name: "FK_TENANTS_TENANTS_PARENTTENANTID",
                table: "TENANTS");

            migrationBuilder.DropForeignKey(
                name: "FK_TENANTSETTINGS_TENANTS_TENANTID",
                table: "TENANTSETTINGS");

            migrationBuilder.DropForeignKey(
                name: "FK_TENANTTHEMEFAVORITES_ADMINS_ADMINID",
                table: "TENANTTHEMEFAVORITES");

            migrationBuilder.DropForeignKey(
                name: "FK_TENANTTHEMEFAVORITES_LOGINTHEMES_LOGINTHEMEID",
                table: "TENANTTHEMEFAVORITES");

            migrationBuilder.DropForeignKey(
                name: "FK_TENANTTHEMEFAVORITES_TENANTS_TENANTID",
                table: "TENANTTHEMEFAVORITES");

            migrationBuilder.DropForeignKey(
                name: "FK_THEMEAPPLYLOGS_ADMINS_ADMINID",
                table: "THEMEAPPLYLOGS");

            migrationBuilder.DropForeignKey(
                name: "FK_THEMEAPPLYLOGS_LOGINTHEMES_LOGINTHEMEID",
                table: "THEMEAPPLYLOGS");

            migrationBuilder.DropForeignKey(
                name: "FK_THEMEAPPLYLOGS_TENANTS_TENANTID",
                table: "THEMEAPPLYLOGS");

            migrationBuilder.DropForeignKey(
                name: "FK_USERGROUPRESTRICTIONS_USERGROUPS_USERGROUPID",
                table: "USERGROUPRESTRICTIONS");

            migrationBuilder.DropForeignKey(
                name: "FK_USERGROUPROLES_ROLES_ROLEID",
                table: "USERGROUPROLES");

            migrationBuilder.DropForeignKey(
                name: "FK_USERGROUPROLES_USERGROUPS_USERGROUPID",
                table: "USERGROUPROLES");

            migrationBuilder.DropForeignKey(
                name: "FK_USERGROUPS_TENANTS_TENANTID",
                table: "USERGROUPS");

            migrationBuilder.DropForeignKey(
                name: "FK_USERS_TENANTS_TENANTID",
                table: "USERS");

            migrationBuilder.DropForeignKey(
                name: "FK_WEBAUTHNCHALLENGES_ADMINS_ADMINID",
                table: "WEBAUTHNCHALLENGES");

            migrationBuilder.DropIndex(
                name: "IX_ROLES_CODE_TENANTID",
                table: "ROLES");

            migrationBuilder.DropIndex(
                name: "IX_ADMINS_TENANTID_EMAIL",
                table: "ADMINS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_WEBAUTHNCHALLENGES",
                table: "WEBAUTHNCHALLENGES");

            migrationBuilder.DropPrimaryKey(
                name: "PK_USERNOTIFICATIONS",
                table: "USERNOTIFICATIONS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_USERGROUPS",
                table: "USERGROUPS");

            migrationBuilder.DropIndex(
                name: "IX_USERGROUPS_TENANTID_CODE",
                table: "USERGROUPS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_USERGROUPROLES",
                table: "USERGROUPROLES");

            migrationBuilder.DropPrimaryKey(
                name: "PK_USERGROUPRESTRICTIONS",
                table: "USERGROUPRESTRICTIONS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_THEMEAPPLYLOGS",
                table: "THEMEAPPLYLOGS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_TENANTTHEMEFAVORITES",
                table: "TENANTTHEMEFAVORITES");

            migrationBuilder.DropPrimaryKey(
                name: "PK_TENANTSETTINGS",
                table: "TENANTSETTINGS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_TENANTPERMISSIONS",
                table: "TENANTPERMISSIONS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_TENANTMENUOVERRIDES",
                table: "TENANTMENUOVERRIDES");

            migrationBuilder.DropIndex(
                name: "IX_TENANTMENUOVERRIDES_MENUITEMID_TENANTID_ADMINID",
                table: "TENANTMENUOVERRIDES");

            migrationBuilder.DropPrimaryKey(
                name: "PK_TENANTMEMBERSHIPS",
                table: "TENANTMEMBERSHIPS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_TENANTDOMAINS",
                table: "TENANTDOMAINS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_SYSTEMSETTINGS",
                table: "SYSTEMSETTINGS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_SIGNUPSESSIONS",
                table: "SIGNUPSESSIONS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_SETTINGSAUDITLOGS",
                table: "SETTINGSAUDITLOGS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_SCOPEGRANTS",
                table: "SCOPEGRANTS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_ROLEPERMISSIONS",
                table: "ROLEPERMISSIONS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_ROLEMENUITEMS",
                table: "ROLEMENUITEMS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_REFRESHTOKENS",
                table: "REFRESHTOKENS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_QRLOGINSESSIONS",
                table: "QRLOGINSESSIONS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_OUTBOXMESSAGES",
                table: "OUTBOXMESSAGES");

            migrationBuilder.DropPrimaryKey(
                name: "PK_OTPCODES",
                table: "OTPCODES");

            migrationBuilder.DropPrimaryKey(
                name: "PK_OAUTHAPPLICATIONS",
                table: "OAUTHAPPLICATIONS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_NOTIFICATIONPREFERENCES",
                table: "NOTIFICATIONPREFERENCES");

            migrationBuilder.DropPrimaryKey(
                name: "PK_MENUITEMS",
                table: "MENUITEMS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_LOGINTHEMES",
                table: "LOGINTHEMES");

            migrationBuilder.DropPrimaryKey(
                name: "PK_LOGINTHEMEPURCHASES",
                table: "LOGINTHEMEPURCHASES");

            migrationBuilder.DropPrimaryKey(
                name: "PK_INBOXMESSAGES",
                table: "INBOXMESSAGES");

            migrationBuilder.DropPrimaryKey(
                name: "PK_IDENTITYPROVIDERS",
                table: "IDENTITYPROVIDERS");

            migrationBuilder.DropIndex(
                name: "IX_IDENTITYPROVIDERS_SLUG_TENANTID",
                table: "IDENTITYPROVIDERS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_EXTERNALLOGINS",
                table: "EXTERNALLOGINS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_DEVICEREGISTRATIONS",
                table: "DEVICEREGISTRATIONS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_DASHBOARDPRESETS",
                table: "DASHBOARDPRESETS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_AUDITLOGS",
                table: "AUDITLOGS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_ADMINWORKSPACEPINS",
                table: "ADMINWORKSPACEPINS");

            migrationBuilder.DropIndex(
                name: "IX_ADMINWORKSPACEPINS_ADMINID_TENANTID_WORKSPACEID",
                table: "ADMINWORKSPACEPINS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_ADMINUSERGROUPS",
                table: "ADMINUSERGROUPS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_ADMINROLES",
                table: "ADMINROLES");

            migrationBuilder.DropIndex(
                name: "IX_ADMINROLES_ADMINID_ROLEID_TENANTID",
                table: "ADMINROLES");

            migrationBuilder.DropPrimaryKey(
                name: "PK_ADMINPASSKEYS",
                table: "ADMINPASSKEYS");

            migrationBuilder.RenameTable(
                name: "WEBAUTHNCHALLENGES",
                newName: "WEB_AUTHN_CHALLENGES");

            migrationBuilder.RenameTable(
                name: "USERNOTIFICATIONS",
                newName: "USER_NOTIFICATIONS");

            migrationBuilder.RenameTable(
                name: "USERGROUPS",
                newName: "USER_GROUPS");

            migrationBuilder.RenameTable(
                name: "USERGROUPROLES",
                newName: "USER_GROUP_ROLES");

            migrationBuilder.RenameTable(
                name: "USERGROUPRESTRICTIONS",
                newName: "USER_GROUP_RESTRICTIONS");

            migrationBuilder.RenameTable(
                name: "THEMEAPPLYLOGS",
                newName: "THEME_APPLY_LOGS");

            migrationBuilder.RenameTable(
                name: "TENANTTHEMEFAVORITES",
                newName: "TENANT_THEME_FAVORITES");

            migrationBuilder.RenameTable(
                name: "TENANTSETTINGS",
                newName: "TENANT_SETTINGS");

            migrationBuilder.RenameTable(
                name: "TENANTPERMISSIONS",
                newName: "TENANT_PERMISSIONS");

            migrationBuilder.RenameTable(
                name: "TENANTMENUOVERRIDES",
                newName: "TENANT_MENU_OVERRIDES");

            migrationBuilder.RenameTable(
                name: "TENANTMEMBERSHIPS",
                newName: "TENANT_MEMBERSHIPS");

            migrationBuilder.RenameTable(
                name: "TENANTDOMAINS",
                newName: "TENANT_DOMAIN");

            migrationBuilder.RenameTable(
                name: "SYSTEMSETTINGS",
                newName: "SYSTEM_SETTINGS");

            migrationBuilder.RenameTable(
                name: "SIGNUPSESSIONS",
                newName: "SIGNUP_SESSIONS");

            migrationBuilder.RenameTable(
                name: "SETTINGSAUDITLOGS",
                newName: "SETTINGS_AUDIT_LOGS");

            migrationBuilder.RenameTable(
                name: "SCOPEGRANTS",
                newName: "SCOPE_GRANTS");

            migrationBuilder.RenameTable(
                name: "ROLEPERMISSIONS",
                newName: "ROLE_PERMISSIONS");

            migrationBuilder.RenameTable(
                name: "ROLEMENUITEMS",
                newName: "ROLE_MENU_ITEMS");

            migrationBuilder.RenameTable(
                name: "REFRESHTOKENS",
                newName: "REFRESH_TOKENS");

            migrationBuilder.RenameTable(
                name: "QRLOGINSESSIONS",
                newName: "QR_LOGIN_SESSIONS");

            migrationBuilder.RenameTable(
                name: "OUTBOXMESSAGES",
                newName: "OUTBOX_MESSAGES");

            migrationBuilder.RenameTable(
                name: "OTPCODES",
                newName: "OTP_CODES");

            migrationBuilder.RenameTable(
                name: "OAUTHAPPLICATIONS",
                newName: "O_AUTH_APPLICATIONS");

            migrationBuilder.RenameTable(
                name: "NOTIFICATIONPREFERENCES",
                newName: "NOTIFICATION_PREFERENCES");

            migrationBuilder.RenameTable(
                name: "MENUITEMS",
                newName: "MENU_ITEMS");

            migrationBuilder.RenameTable(
                name: "LOGINTHEMES",
                newName: "LOGIN_THEMES");

            migrationBuilder.RenameTable(
                name: "LOGINTHEMEPURCHASES",
                newName: "LOGIN_THEME_PURCHASES");

            migrationBuilder.RenameTable(
                name: "INBOXMESSAGES",
                newName: "INBOX_MESSAGES");

            migrationBuilder.RenameTable(
                name: "IDENTITYPROVIDERS",
                newName: "IDENTITY_PROVIDERS");

            migrationBuilder.RenameTable(
                name: "EXTERNALLOGINS",
                newName: "EXTERNAL_LOGINS");

            migrationBuilder.RenameTable(
                name: "DEVICEREGISTRATIONS",
                newName: "DEVICE_REGISTRATIONS");

            migrationBuilder.RenameTable(
                name: "DASHBOARDPRESETS",
                newName: "DASHBOARD_PRESETS");

            migrationBuilder.RenameTable(
                name: "AUDITLOGS",
                newName: "AUDIT_LOGS");

            migrationBuilder.RenameTable(
                name: "ADMINWORKSPACEPINS",
                newName: "ADMIN_WORKSPACE_PINS");

            migrationBuilder.RenameTable(
                name: "ADMINUSERGROUPS",
                newName: "ADMIN_USER_GROUPS");

            migrationBuilder.RenameTable(
                name: "ADMINROLES",
                newName: "ADMIN_ROLES");

            migrationBuilder.RenameTable(
                name: "ADMINPASSKEYS",
                newName: "ADMIN_PASSKEYS");

            migrationBuilder.RenameColumn(
                name: "SORTORDER",
                table: "WORKSPACES",
                newName: "SORT_ORDER");

            migrationBuilder.RenameColumn(
                name: "REQUIREDPERMISSION",
                table: "WORKSPACES",
                newName: "REQUIRED_PERMISSION");

            migrationBuilder.RenameColumn(
                name: "PLATFORMHOMEROUTE",
                table: "WORKSPACES",
                newName: "PLATFORM_HOME_ROUTE");

            migrationBuilder.RenameColumn(
                name: "NAMEEN",
                table: "WORKSPACES",
                newName: "NAME_EN");

            migrationBuilder.RenameColumn(
                name: "NAMEAR",
                table: "WORKSPACES",
                newName: "NAME_AR");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "WORKSPACES",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "WORKSPACES",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISSYSTEM",
                table: "WORKSPACES",
                newName: "IS_SYSTEM");

            migrationBuilder.RenameColumn(
                name: "ISENABLED",
                table: "WORKSPACES",
                newName: "IS_ENABLED");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "WORKSPACES",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "WORKSPACES",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "HOMEROUTE",
                table: "WORKSPACES",
                newName: "HOME_ROUTE");

            migrationBuilder.RenameColumn(
                name: "FEATUREFLAG",
                table: "WORKSPACES",
                newName: "FEATURE_FLAG");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "WORKSPACES",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "WORKSPACES",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "WORKSPACES",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "WORKSPACES",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "CONTEXTSCOPE",
                table: "WORKSPACES",
                newName: "CONTEXT_SCOPE");

            migrationBuilder.RenameColumn(
                name: "COLORHUE",
                table: "WORKSPACES",
                newName: "COLOR_HUE");

            migrationBuilder.RenameColumn(
                name: "COLORCHROMA",
                table: "WORKSPACES",
                newName: "COLOR_CHROMA");

            migrationBuilder.RenameIndex(
                name: "IX_WORKSPACES_SORTORDER",
                table: "WORKSPACES",
                newName: "IX_WORKSPACES_SORT_ORDER");

            migrationBuilder.RenameIndex(
                name: "IX_WORKSPACES_ISENABLED",
                table: "WORKSPACES",
                newName: "IX_WORKSPACES_IS_ENABLED");

            migrationBuilder.RenameIndex(
                name: "IX_WORKSPACES_ISDELETED",
                table: "WORKSPACES",
                newName: "IX_WORKSPACES_IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "TWOFACTORSECRET",
                table: "USERS",
                newName: "TWO_FACTOR_SECRET");

            migrationBuilder.RenameColumn(
                name: "TENANTID",
                table: "USERS",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "PHONENUMBER",
                table: "USERS",
                newName: "PHONE_NUMBER");

            migrationBuilder.RenameColumn(
                name: "PASSWORDHASH",
                table: "USERS",
                newName: "PASSWORD_HASH");

            migrationBuilder.RenameColumn(
                name: "NATIONALID",
                table: "USERS",
                newName: "NATIONAL_ID");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "USERS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "USERS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "MIDDLENAME",
                table: "USERS",
                newName: "MIDDLE_NAME");

            migrationBuilder.RenameColumn(
                name: "LOCKOUTEND",
                table: "USERS",
                newName: "LOCKOUT_END");

            migrationBuilder.RenameColumn(
                name: "LASTTWOFACTORCODEUSEDAT",
                table: "USERS",
                newName: "LAST_TWO_FACTOR_CODE_USED_AT");

            migrationBuilder.RenameColumn(
                name: "LASTTWOFACTORCODEUSED",
                table: "USERS",
                newName: "LAST_TWO_FACTOR_CODE_USED");

            migrationBuilder.RenameColumn(
                name: "LASTNAME",
                table: "USERS",
                newName: "LAST_NAME");

            migrationBuilder.RenameColumn(
                name: "LASTLOGINAT",
                table: "USERS",
                newName: "LAST_LOGIN_AT");

            migrationBuilder.RenameColumn(
                name: "ISTWOFACTORENABLED",
                table: "USERS",
                newName: "IS_TWO_FACTOR_ENABLED");

            migrationBuilder.RenameColumn(
                name: "ISPROCESSINGRESTRICTED",
                table: "USERS",
                newName: "IS_PROCESSING_RESTRICTED");

            migrationBuilder.RenameColumn(
                name: "ISPHONEVERIFIED",
                table: "USERS",
                newName: "IS_PHONE_VERIFIED");

            migrationBuilder.RenameColumn(
                name: "ISEMAILVERIFIED",
                table: "USERS",
                newName: "IS_EMAIL_VERIFIED");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "USERS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "USERS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "IMAGEPATH",
                table: "USERS",
                newName: "IMAGE_PATH");

            migrationBuilder.RenameColumn(
                name: "FIRSTNAME",
                table: "USERS",
                newName: "FIRST_NAME");

            migrationBuilder.RenameColumn(
                name: "FAILEDLOGINATTEMPTS",
                table: "USERS",
                newName: "FAILED_LOGIN_ATTEMPTS");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "USERS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "USERS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "USERS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "USERS",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "BIRTHDATE",
                table: "USERS",
                newName: "BIRTH_DATE");

            migrationBuilder.RenameColumn(
                name: "BACKUPCODESJSON",
                table: "USERS",
                newName: "BACKUP_CODES_JSON");

            migrationBuilder.RenameIndex(
                name: "IX_USERS_TENANTID_ISACTIVE_ISDELETED",
                table: "USERS",
                newName: "IX_USERS_TENANT_ID_IS_ACTIVE_IS_DELETED");

            migrationBuilder.RenameIndex(
                name: "IX_USERS_TENANTID",
                table: "USERS",
                newName: "IX_USERS_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_USERS_PHONENUMBER",
                table: "USERS",
                newName: "IX_USERS_PHONE_NUMBER");

            migrationBuilder.RenameIndex(
                name: "IX_USERS_ISDELETED",
                table: "USERS",
                newName: "IX_USERS_IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "SUSPENSIONTYPE",
                table: "TENANTS",
                newName: "SUSPENSION_TYPE");

            migrationBuilder.RenameColumn(
                name: "SUSPENSIONREASON",
                table: "TENANTS",
                newName: "SUSPENSION_REASON");

            migrationBuilder.RenameColumn(
                name: "PARENTTENANTID",
                table: "TENANTS",
                newName: "PARENT_TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "TENANTS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "TENANTS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISSUSPENDED",
                table: "TENANTS",
                newName: "IS_SUSPENDED");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "TENANTS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "TENANTS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "HIERARCHYPATH",
                table: "TENANTS",
                newName: "HIERARCHY_PATH");

            migrationBuilder.RenameColumn(
                name: "HIERARCHYLEVEL",
                table: "TENANTS",
                newName: "HIERARCHY_LEVEL");

            migrationBuilder.RenameColumn(
                name: "EDITIONNAME",
                table: "TENANTS",
                newName: "EDITION_NAME");

            migrationBuilder.RenameColumn(
                name: "EDITIONENDDATE",
                table: "TENANTS",
                newName: "EDITION_END_DATE");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "TENANTS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "TENANTS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "TENANTS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "TENANTS",
                newName: "CREATED_AT");

            migrationBuilder.RenameIndex(
                name: "IX_TENANTS_PARENTTENANTID",
                table: "TENANTS",
                newName: "IX_TENANTS_PARENT_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_TENANTS_ISDELETED_PARENTTENANTID",
                table: "TENANTS",
                newName: "IX_TENANTS_IS_DELETED_PARENT_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_TENANTS_ISDELETED_HIERARCHYPATH",
                table: "TENANTS",
                newName: "IX_TENANTS_IS_DELETED_HIERARCHY_PATH");

            migrationBuilder.RenameIndex(
                name: "IX_TENANTS_ISDELETED",
                table: "TENANTS",
                newName: "IX_TENANTS_IS_DELETED");

            migrationBuilder.RenameIndex(
                name: "IX_TENANTS_HIERARCHYPATH",
                table: "TENANTS",
                newName: "IX_TENANTS_HIERARCHY_PATH");

            migrationBuilder.RenameColumn(
                name: "TENANTID",
                table: "ROLES",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "NAMEEN",
                table: "ROLES",
                newName: "NAME_EN");

            migrationBuilder.RenameColumn(
                name: "NAMEAR",
                table: "ROLES",
                newName: "NAME_AR");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "ROLES",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "ROLES",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISTENANTSUPERADMIN",
                table: "ROLES",
                newName: "IS_TENANT_SUPER_ADMIN");

            migrationBuilder.RenameColumn(
                name: "ISSYSTEM",
                table: "ROLES",
                newName: "IS_SYSTEM");

            migrationBuilder.RenameColumn(
                name: "ISPERMISSIONLOCKED",
                table: "ROLES",
                newName: "IS_PERMISSION_LOCKED");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "ROLES",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISDELETABLE",
                table: "ROLES",
                newName: "IS_DELETABLE");

            migrationBuilder.RenameColumn(
                name: "ISDEFAULTROLE",
                table: "ROLES",
                newName: "IS_DEFAULT_ROLE");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "ROLES",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "DESCRIPTIONEN",
                table: "ROLES",
                newName: "DESCRIPTION_EN");

            migrationBuilder.RenameColumn(
                name: "DESCRIPTIONAR",
                table: "ROLES",
                newName: "DESCRIPTION_AR");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "ROLES",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "ROLES",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "ROLES",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "ROLES",
                newName: "CREATED_AT");

            migrationBuilder.RenameIndex(
                name: "IX_ROLES_TENANTID_ISDELETED",
                table: "ROLES",
                newName: "IX_ROLES_TENANT_ID_IS_DELETED");

            migrationBuilder.RenameIndex(
                name: "IX_ROLES_TENANTID",
                table: "ROLES",
                newName: "IX_ROLES_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_ROLES_ISDELETED",
                table: "ROLES",
                newName: "IX_ROLES_IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "REQUIREDMODULE",
                table: "PERMISSIONS",
                newName: "REQUIRED_MODULE");

            migrationBuilder.RenameColumn(
                name: "REQUIREDFEATURE",
                table: "PERMISSIONS",
                newName: "REQUIRED_FEATURE");

            migrationBuilder.RenameColumn(
                name: "NAMEEN",
                table: "PERMISSIONS",
                newName: "NAME_EN");

            migrationBuilder.RenameColumn(
                name: "NAMEAR",
                table: "PERMISSIONS",
                newName: "NAME_AR");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "PERMISSIONS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "PERMISSIONS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISSYSTEM",
                table: "PERMISSIONS",
                newName: "IS_SYSTEM");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "PERMISSIONS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "PERMISSIONS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "DISPLAYORDER",
                table: "PERMISSIONS",
                newName: "DISPLAY_ORDER");

            migrationBuilder.RenameColumn(
                name: "DESCRIPTIONEN",
                table: "PERMISSIONS",
                newName: "DESCRIPTION_EN");

            migrationBuilder.RenameColumn(
                name: "DESCRIPTIONAR",
                table: "PERMISSIONS",
                newName: "DESCRIPTION_AR");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "PERMISSIONS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "PERMISSIONS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "DEFAULTSCOPE",
                table: "PERMISSIONS",
                newName: "DEFAULT_SCOPE");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "PERMISSIONS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "PERMISSIONS",
                newName: "CREATED_AT");

            migrationBuilder.RenameIndex(
                name: "IX_PERMISSIONS_REQUIREDMODULE",
                table: "PERMISSIONS",
                newName: "IX_PERMISSIONS_REQUIRED_MODULE");

            migrationBuilder.RenameIndex(
                name: "IX_PERMISSIONS_REQUIREDFEATURE",
                table: "PERMISSIONS",
                newName: "IX_PERMISSIONS_REQUIRED_FEATURE");

            migrationBuilder.RenameColumn(
                name: "USERNAMELASTCHANGED",
                table: "ADMINS",
                newName: "USERNAME_LAST_CHANGED");

            migrationBuilder.RenameColumn(
                name: "TWOFACTORSECRET",
                table: "ADMINS",
                newName: "TWO_FACTOR_SECRET");

            migrationBuilder.RenameColumn(
                name: "TENANTID",
                table: "ADMINS",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "PROFILEIMAGEURL",
                table: "ADMINS",
                newName: "PROFILE_IMAGE_URL");

            migrationBuilder.RenameColumn(
                name: "PHONENUMBER",
                table: "ADMINS",
                newName: "PHONE_NUMBER");

            migrationBuilder.RenameColumn(
                name: "PASSWORDLASTCHANGED",
                table: "ADMINS",
                newName: "PASSWORD_LAST_CHANGED");

            migrationBuilder.RenameColumn(
                name: "PASSWORDHASH",
                table: "ADMINS",
                newName: "PASSWORD_HASH");

            migrationBuilder.RenameColumn(
                name: "MUSTCHANGEPASSWORD",
                table: "ADMINS",
                newName: "MUST_CHANGE_PASSWORD");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "ADMINS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "ADMINS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "MAGICLINKTOKENHASH",
                table: "ADMINS",
                newName: "MAGIC_LINK_TOKEN_HASH");

            migrationBuilder.RenameColumn(
                name: "MAGICLINKTOKENEXPIRY",
                table: "ADMINS",
                newName: "MAGIC_LINK_TOKEN_EXPIRY");

            migrationBuilder.RenameColumn(
                name: "LOCKOUTEND",
                table: "ADMINS",
                newName: "LOCKOUT_END");

            migrationBuilder.RenameColumn(
                name: "LASTTWOFACTORCODEUSEDAT",
                table: "ADMINS",
                newName: "LAST_TWO_FACTOR_CODE_USED_AT");

            migrationBuilder.RenameColumn(
                name: "LASTTWOFACTORCODEUSED",
                table: "ADMINS",
                newName: "LAST_TWO_FACTOR_CODE_USED");

            migrationBuilder.RenameColumn(
                name: "LASTNAME",
                table: "ADMINS",
                newName: "LAST_NAME");

            migrationBuilder.RenameColumn(
                name: "LASTLOGINAT",
                table: "ADMINS",
                newName: "LAST_LOGIN_AT");

            migrationBuilder.RenameColumn(
                name: "ISTWOFACTORENABLED",
                table: "ADMINS",
                newName: "IS_TWO_FACTOR_ENABLED");

            migrationBuilder.RenameColumn(
                name: "ISSUPERADMIN",
                table: "ADMINS",
                newName: "IS_SUPER_ADMIN");

            migrationBuilder.RenameColumn(
                name: "ISPROTECTED",
                table: "ADMINS",
                newName: "IS_PROTECTED");

            migrationBuilder.RenameColumn(
                name: "ISPROCESSINGRESTRICTED",
                table: "ADMINS",
                newName: "IS_PROCESSING_RESTRICTED");

            migrationBuilder.RenameColumn(
                name: "ISLASTSUPERADMININTENANT",
                table: "ADMINS",
                newName: "IS_LAST_SUPER_ADMIN_IN_TENANT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "ADMINS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "ADMINS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "ISACCOUNTACTIVATED",
                table: "ADMINS",
                newName: "IS_ACCOUNT_ACTIVATED");

            migrationBuilder.RenameColumn(
                name: "FIRSTNAME",
                table: "ADMINS",
                newName: "FIRST_NAME");

            migrationBuilder.RenameColumn(
                name: "FAILEDLOGINATTEMPTS",
                table: "ADMINS",
                newName: "FAILED_LOGIN_ATTEMPTS");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "ADMINS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "ADMINS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "DEACTIVATIONREASON",
                table: "ADMINS",
                newName: "DEACTIVATION_REASON");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "ADMINS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "ADMINS",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "BACKUPCODESJSON",
                table: "ADMINS",
                newName: "BACKUP_CODES_JSON");

            migrationBuilder.RenameColumn(
                name: "ADMINSETTINGSJSON",
                table: "ADMINS",
                newName: "ADMIN_SETTINGS_JSON");

            migrationBuilder.RenameColumn(
                name: "ACCOUNTSETUPTOKENHASH",
                table: "ADMINS",
                newName: "ACCOUNT_SETUP_TOKEN_HASH");

            migrationBuilder.RenameColumn(
                name: "ACCOUNTSETUPTOKENEXPIRY",
                table: "ADMINS",
                newName: "ACCOUNT_SETUP_TOKEN_EXPIRY");

            migrationBuilder.RenameIndex(
                name: "IX_ADMINS_TENANTID_ISACTIVE_ISDELETED",
                table: "ADMINS",
                newName: "IX_ADMINS_TENANT_ID_IS_ACTIVE_IS_DELETED");

            migrationBuilder.RenameIndex(
                name: "IX_ADMINS_TENANTID",
                table: "ADMINS",
                newName: "IX_ADMINS_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_ADMINS_MAGICLINKTOKENHASH",
                table: "ADMINS",
                newName: "IX_ADMINS_MAGIC_LINK_TOKEN_HASH");

            migrationBuilder.RenameIndex(
                name: "IX_ADMINS_ISDELETED",
                table: "ADMINS",
                newName: "IX_ADMINS_IS_DELETED");

            migrationBuilder.RenameIndex(
                name: "IX_ADMINS_ISACTIVE",
                table: "ADMINS",
                newName: "IX_ADMINS_IS_ACTIVE");

            migrationBuilder.RenameIndex(
                name: "IX_ADMINS_ACCOUNTSETUPTOKENHASH",
                table: "ADMINS",
                newName: "IX_ADMINS_ACCOUNT_SETUP_TOKEN_HASH");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "WEB_AUTHN_CHALLENGES",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "WEB_AUTHN_CHALLENGES",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISUSED",
                table: "WEB_AUTHN_CHALLENGES",
                newName: "IS_USED");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "WEB_AUTHN_CHALLENGES",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "WEB_AUTHN_CHALLENGES",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "EXPIRESAT",
                table: "WEB_AUTHN_CHALLENGES",
                newName: "EXPIRES_AT");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "WEB_AUTHN_CHALLENGES",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "WEB_AUTHN_CHALLENGES",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "WEB_AUTHN_CHALLENGES",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "WEB_AUTHN_CHALLENGES",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "CEREMONYTYPE",
                table: "WEB_AUTHN_CHALLENGES",
                newName: "CEREMONY_TYPE");

            migrationBuilder.RenameColumn(
                name: "ADMINID",
                table: "WEB_AUTHN_CHALLENGES",
                newName: "ADMIN_ID");

            migrationBuilder.RenameIndex(
                name: "IX_WEBAUTHNCHALLENGES_EXPIRESAT",
                table: "WEB_AUTHN_CHALLENGES",
                newName: "IX_WEB_AUTHN_CHALLENGES_EXPIRES_AT");

            migrationBuilder.RenameIndex(
                name: "IX_WEBAUTHNCHALLENGES_ADMINID_CEREMONYTYPE",
                table: "WEB_AUTHN_CHALLENGES",
                newName: "IX_WEB_AUTHN_CHALLENGES_ADMIN_ID_CEREMONY_TYPE");

            migrationBuilder.RenameColumn(
                name: "USERID",
                table: "USER_NOTIFICATIONS",
                newName: "USER_ID");

            migrationBuilder.RenameColumn(
                name: "TENANTID",
                table: "USER_NOTIFICATIONS",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "READAT",
                table: "USER_NOTIFICATIONS",
                newName: "READ_AT");

            migrationBuilder.RenameColumn(
                name: "METADATAJSON",
                table: "USER_NOTIFICATIONS",
                newName: "METADATA_JSON");

            migrationBuilder.RenameColumn(
                name: "ISREAD",
                table: "USER_NOTIFICATIONS",
                newName: "IS_READ");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "USER_NOTIFICATIONS",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "ACTIONURL",
                table: "USER_NOTIFICATIONS",
                newName: "ACTION_URL");

            migrationBuilder.RenameIndex(
                name: "IX_USERNOTIFICATIONS_USERID_ISREAD_CREATEDAT",
                table: "USER_NOTIFICATIONS",
                newName: "IX_USER_NOTIFICATIONS_USER_ID_IS_READ_CREATED_AT");

            migrationBuilder.RenameIndex(
                name: "IX_USERNOTIFICATIONS_CREATEDAT",
                table: "USER_NOTIFICATIONS",
                newName: "IX_USER_NOTIFICATIONS_CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "TENANTID",
                table: "USER_GROUPS",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "NAMEEN",
                table: "USER_GROUPS",
                newName: "NAME_EN");

            migrationBuilder.RenameColumn(
                name: "NAMEAR",
                table: "USER_GROUPS",
                newName: "NAME_AR");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "USER_GROUPS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "USER_GROUPS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "USER_GROUPS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "USER_GROUPS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "DESCRIPTIONEN",
                table: "USER_GROUPS",
                newName: "DESCRIPTION_EN");

            migrationBuilder.RenameColumn(
                name: "DESCRIPTIONAR",
                table: "USER_GROUPS",
                newName: "DESCRIPTION_AR");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "USER_GROUPS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "USER_GROUPS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "USER_GROUPS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "USER_GROUPS",
                newName: "CREATED_AT");

            migrationBuilder.RenameIndex(
                name: "IX_USERGROUPS_TENANTID",
                table: "USER_GROUPS",
                newName: "IX_USER_GROUPS_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_USERGROUPS_ISDELETED",
                table: "USER_GROUPS",
                newName: "IX_USER_GROUPS_IS_DELETED");

            migrationBuilder.RenameIndex(
                name: "IX_USERGROUPS_ISACTIVE",
                table: "USER_GROUPS",
                newName: "IX_USER_GROUPS_IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "USERGROUPID",
                table: "USER_GROUP_ROLES",
                newName: "USER_GROUP_ID");

            migrationBuilder.RenameColumn(
                name: "ROLEID",
                table: "USER_GROUP_ROLES",
                newName: "ROLE_ID");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "USER_GROUP_ROLES",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "USER_GROUP_ROLES",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "USER_GROUP_ROLES",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "USER_GROUP_ROLES",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "USER_GROUP_ROLES",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "USER_GROUP_ROLES",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "USER_GROUP_ROLES",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "USER_GROUP_ROLES",
                newName: "CREATED_AT");

            migrationBuilder.RenameIndex(
                name: "IX_USERGROUPROLES_USERGROUPID_ROLEID",
                table: "USER_GROUP_ROLES",
                newName: "IX_USER_GROUP_ROLES_USER_GROUP_ID_ROLE_ID");

            migrationBuilder.RenameIndex(
                name: "IX_USERGROUPROLES_USERGROUPID",
                table: "USER_GROUP_ROLES",
                newName: "IX_USER_GROUP_ROLES_USER_GROUP_ID");

            migrationBuilder.RenameIndex(
                name: "IX_USERGROUPROLES_ROLEID",
                table: "USER_GROUP_ROLES",
                newName: "IX_USER_GROUP_ROLES_ROLE_ID");

            migrationBuilder.RenameIndex(
                name: "IX_USERGROUPROLES_ISDELETED",
                table: "USER_GROUP_ROLES",
                newName: "IX_USER_GROUP_ROLES_IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "USERGROUPID",
                table: "USER_GROUP_RESTRICTIONS",
                newName: "USER_GROUP_ID");

            migrationBuilder.RenameColumn(
                name: "RESTRICTEDFIELDSJSON",
                table: "USER_GROUP_RESTRICTIONS",
                newName: "RESTRICTED_FIELDS_JSON");

            migrationBuilder.RenameColumn(
                name: "PERMISSIONCODE",
                table: "USER_GROUP_RESTRICTIONS",
                newName: "PERMISSION_CODE");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "USER_GROUP_RESTRICTIONS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "USER_GROUP_RESTRICTIONS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "USER_GROUP_RESTRICTIONS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "USER_GROUP_RESTRICTIONS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "USER_GROUP_RESTRICTIONS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "USER_GROUP_RESTRICTIONS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "USER_GROUP_RESTRICTIONS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "USER_GROUP_RESTRICTIONS",
                newName: "CREATED_AT");

            migrationBuilder.RenameIndex(
                name: "IX_USERGROUPRESTRICTIONS_USERGROUPID",
                table: "USER_GROUP_RESTRICTIONS",
                newName: "IX_USER_GROUP_RESTRICTIONS_USER_GROUP_ID");

            migrationBuilder.RenameIndex(
                name: "IX_USERGROUPRESTRICTIONS_ISDELETED",
                table: "USER_GROUP_RESTRICTIONS",
                newName: "IX_USER_GROUP_RESTRICTIONS_IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "WASPUBLISHED",
                table: "THEME_APPLY_LOGS",
                newName: "WAS_PUBLISHED");

            migrationBuilder.RenameColumn(
                name: "THEMESLUG",
                table: "THEME_APPLY_LOGS",
                newName: "THEME_SLUG");

            migrationBuilder.RenameColumn(
                name: "TENANTID",
                table: "THEME_APPLY_LOGS",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "PREVIOUSTHEMESLUG",
                table: "THEME_APPLY_LOGS",
                newName: "PREVIOUS_THEME_SLUG");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "THEME_APPLY_LOGS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "THEME_APPLY_LOGS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "MERGEMODE",
                table: "THEME_APPLY_LOGS",
                newName: "MERGE_MODE");

            migrationBuilder.RenameColumn(
                name: "LOGINTHEMEID",
                table: "THEME_APPLY_LOGS",
                newName: "LOGIN_THEME_ID");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "THEME_APPLY_LOGS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "THEME_APPLY_LOGS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "THEME_APPLY_LOGS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "THEME_APPLY_LOGS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "THEME_APPLY_LOGS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "THEME_APPLY_LOGS",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "APPLIEDAT",
                table: "THEME_APPLY_LOGS",
                newName: "APPLIED_AT");

            migrationBuilder.RenameColumn(
                name: "ADMINID",
                table: "THEME_APPLY_LOGS",
                newName: "ADMIN_ID");

            migrationBuilder.RenameIndex(
                name: "IX_THEMEAPPLYLOGS_THEMESLUG",
                table: "THEME_APPLY_LOGS",
                newName: "IX_THEME_APPLY_LOGS_THEME_SLUG");

            migrationBuilder.RenameIndex(
                name: "IX_THEMEAPPLYLOGS_TENANTID_APPLIEDAT",
                table: "THEME_APPLY_LOGS",
                newName: "IX_THEME_APPLY_LOGS_TENANT_ID_APPLIED_AT");

            migrationBuilder.RenameIndex(
                name: "IX_THEMEAPPLYLOGS_TENANTID",
                table: "THEME_APPLY_LOGS",
                newName: "IX_THEME_APPLY_LOGS_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_THEMEAPPLYLOGS_LOGINTHEMEID",
                table: "THEME_APPLY_LOGS",
                newName: "IX_THEME_APPLY_LOGS_LOGIN_THEME_ID");

            migrationBuilder.RenameIndex(
                name: "IX_THEMEAPPLYLOGS_ADMINID",
                table: "THEME_APPLY_LOGS",
                newName: "IX_THEME_APPLY_LOGS_ADMIN_ID");

            migrationBuilder.RenameColumn(
                name: "TENANTID",
                table: "TENANT_THEME_FAVORITES",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "LOGINTHEMEID",
                table: "TENANT_THEME_FAVORITES",
                newName: "LOGIN_THEME_ID");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "TENANT_THEME_FAVORITES",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "TENANT_THEME_FAVORITES",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "FAVORITEDAT",
                table: "TENANT_THEME_FAVORITES",
                newName: "FAVORITED_AT");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "TENANT_THEME_FAVORITES",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "TENANT_THEME_FAVORITES",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "ADMINID",
                table: "TENANT_THEME_FAVORITES",
                newName: "ADMIN_ID");

            migrationBuilder.RenameIndex(
                name: "IX_TENANTTHEMEFAVORITES_TENANTID",
                table: "TENANT_THEME_FAVORITES",
                newName: "IX_TENANT_THEME_FAVORITES_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_TENANTTHEMEFAVORITES_LOGINTHEMEID",
                table: "TENANT_THEME_FAVORITES",
                newName: "IX_TENANT_THEME_FAVORITES_LOGIN_THEME_ID");

            migrationBuilder.RenameIndex(
                name: "IX_TENANTTHEMEFAVORITES_ADMINID_LOGINTHEMEID",
                table: "TENANT_THEME_FAVORITES",
                newName: "IX_TENANT_THEME_FAVORITES_ADMIN_ID_LOGIN_THEME_ID");

            migrationBuilder.RenameIndex(
                name: "IX_TENANTTHEMEFAVORITES_ADMINID",
                table: "TENANT_THEME_FAVORITES",
                newName: "IX_TENANT_THEME_FAVORITES_ADMIN_ID");

            migrationBuilder.RenameColumn(
                name: "TERMSOFSERVICEURL",
                table: "TENANT_SETTINGS",
                newName: "TERMS_OF_SERVICE_URL");

            migrationBuilder.RenameColumn(
                name: "TENANTID",
                table: "TENANT_SETTINGS",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "SLOTCONFIGJSON",
                table: "TENANT_SETTINGS",
                newName: "SLOT_CONFIG_JSON");

            migrationBuilder.RenameColumn(
                name: "SETTINGSVERSION",
                table: "TENANT_SETTINGS",
                newName: "SETTINGS_VERSION");

            migrationBuilder.RenameColumn(
                name: "SECONDARYCOLOR",
                table: "TENANT_SETTINGS",
                newName: "SECONDARY_COLOR");

            migrationBuilder.RenameColumn(
                name: "REQUIRE2FA",
                table: "TENANT_SETTINGS",
                newName: "REQUIRE2_F_A");

            migrationBuilder.RenameColumn(
                name: "PRIVACYPOLICYURL",
                table: "TENANT_SETTINGS",
                newName: "PRIVACY_POLICY_URL");

            migrationBuilder.RenameColumn(
                name: "PRIMARYCOLOR",
                table: "TENANT_SETTINGS",
                newName: "PRIMARY_COLOR");

            migrationBuilder.RenameColumn(
                name: "PASSWORDREQUIREUPPERCASE",
                table: "TENANT_SETTINGS",
                newName: "PASSWORD_REQUIRE_UPPERCASE");

            migrationBuilder.RenameColumn(
                name: "PASSWORDREQUIRESPECIAL",
                table: "TENANT_SETTINGS",
                newName: "PASSWORD_REQUIRE_SPECIAL");

            migrationBuilder.RenameColumn(
                name: "PASSWORDREQUIRENUMBER",
                table: "TENANT_SETTINGS",
                newName: "PASSWORD_REQUIRE_NUMBER");

            migrationBuilder.RenameColumn(
                name: "PASSWORDMINLENGTH",
                table: "TENANT_SETTINGS",
                newName: "PASSWORD_MIN_LENGTH");

            migrationBuilder.RenameColumn(
                name: "PASSWORDEXPIRYDAYS",
                table: "TENANT_SETTINGS",
                newName: "PASSWORD_EXPIRY_DAYS");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "TENANT_SETTINGS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "TENANT_SETTINGS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "MAXSUBTENANTS",
                table: "TENANT_SETTINGS",
                newName: "MAX_SUB_TENANTS");

            migrationBuilder.RenameColumn(
                name: "MAXROLES",
                table: "TENANT_SETTINGS",
                newName: "MAX_ROLES");

            migrationBuilder.RenameColumn(
                name: "MAXADMINS",
                table: "TENANT_SETTINGS",
                newName: "MAX_ADMINS");

            migrationBuilder.RenameColumn(
                name: "LOGOURL",
                table: "TENANT_SETTINGS",
                newName: "LOGO_URL");

            migrationBuilder.RenameColumn(
                name: "LOGINTEXTOVERRIDESJSON",
                table: "TENANT_SETTINGS",
                newName: "LOGIN_TEXT_OVERRIDES_JSON");

            migrationBuilder.RenameColumn(
                name: "LOGINSUBTITLE",
                table: "TENANT_SETTINGS",
                newName: "LOGIN_SUBTITLE");

            migrationBuilder.RenameColumn(
                name: "LOGINLOCKOUTTHRESHOLD",
                table: "TENANT_SETTINGS",
                newName: "LOGIN_LOCKOUT_THRESHOLD");

            migrationBuilder.RenameColumn(
                name: "LOGINLOCKOUTMINUTES",
                table: "TENANT_SETTINGS",
                newName: "LOGIN_LOCKOUT_MINUTES");

            migrationBuilder.RenameColumn(
                name: "LOGINHEADLINE",
                table: "TENANT_SETTINGS",
                newName: "LOGIN_HEADLINE");

            migrationBuilder.RenameColumn(
                name: "LOGINBRANDINGJSON",
                table: "TENANT_SETTINGS",
                newName: "LOGIN_BRANDING_JSON");

            migrationBuilder.RenameColumn(
                name: "ISSAFEMODE",
                table: "TENANT_SETTINGS",
                newName: "IS_SAFE_MODE");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "TENANT_SETTINGS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "TENANT_SETTINGS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "IDENTITYPROVIDERMODE",
                table: "TENANT_SETTINGS",
                newName: "IDENTITY_PROVIDER_MODE");

            migrationBuilder.RenameColumn(
                name: "FAVICONURL",
                table: "TENANT_SETTINGS",
                newName: "FAVICON_URL");

            migrationBuilder.RenameColumn(
                name: "DRAFTDASHBOARDTHEMEJSON",
                table: "TENANT_SETTINGS",
                newName: "DRAFT_DASHBOARD_THEME_JSON");

            migrationBuilder.RenameColumn(
                name: "DRAFTBRANDINGJSON",
                table: "TENANT_SETTINGS",
                newName: "DRAFT_BRANDING_JSON");

            migrationBuilder.RenameColumn(
                name: "DRAFTAUTHPAGESBRANDINGJSON",
                table: "TENANT_SETTINGS",
                newName: "DRAFT_AUTH_PAGES_BRANDING_JSON");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "TENANT_SETTINGS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "TENANT_SETTINGS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "DASHBOARDTHEMEJSON",
                table: "TENANT_SETTINGS",
                newName: "DASHBOARD_THEME_JSON");

            migrationBuilder.RenameColumn(
                name: "CUSTOMFEATURESJSON",
                table: "TENANT_SETTINGS",
                newName: "CUSTOM_FEATURES_JSON");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "TENANT_SETTINGS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "TENANT_SETTINGS",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "COMPANYNAME",
                table: "TENANT_SETTINGS",
                newName: "COMPANY_NAME");

            migrationBuilder.RenameColumn(
                name: "AUTHPAGESBRANDINGJSON",
                table: "TENANT_SETTINGS",
                newName: "AUTH_PAGES_BRANDING_JSON");

            migrationBuilder.RenameColumn(
                name: "AUDITRETENTIONDAYS",
                table: "TENANT_SETTINGS",
                newName: "AUDIT_RETENTION_DAYS");

            migrationBuilder.RenameColumn(
                name: "AUDITENABLED",
                table: "TENANT_SETTINGS",
                newName: "AUDIT_ENABLED");

            migrationBuilder.RenameColumn(
                name: "ALLOWEDLAYOUTSJSON",
                table: "TENANT_SETTINGS",
                newName: "ALLOWED_LAYOUTS_JSON");

            migrationBuilder.RenameColumn(
                name: "ALLOWEDADMINSETTINGSJSON",
                table: "TENANT_SETTINGS",
                newName: "ALLOWED_ADMIN_SETTINGS_JSON");

            migrationBuilder.RenameColumn(
                name: "ALLOWADMINTHEMEOVERRIDE",
                table: "TENANT_SETTINGS",
                newName: "ALLOW_ADMIN_THEME_OVERRIDE");

            migrationBuilder.RenameIndex(
                name: "IX_TENANTSETTINGS_TENANTID",
                table: "TENANT_SETTINGS",
                newName: "IX_TENANT_SETTINGS_TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "TENANTID",
                table: "TENANT_PERMISSIONS",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "PERMISSIONID",
                table: "TENANT_PERMISSIONS",
                newName: "PERMISSION_ID");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "TENANT_PERMISSIONS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "TENANT_PERMISSIONS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "TENANT_PERMISSIONS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "TENANT_PERMISSIONS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "TENANT_PERMISSIONS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "TENANT_PERMISSIONS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "TENANT_PERMISSIONS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "TENANT_PERMISSIONS",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "ASSIGNEDBY",
                table: "TENANT_PERMISSIONS",
                newName: "ASSIGNED_BY");

            migrationBuilder.RenameColumn(
                name: "ASSIGNEDAT",
                table: "TENANT_PERMISSIONS",
                newName: "ASSIGNED_AT");

            migrationBuilder.RenameIndex(
                name: "IX_TENANTPERMISSIONS_TENANTID_PERMISSIONID",
                table: "TENANT_PERMISSIONS",
                newName: "IX_TENANT_PERMISSIONS_TENANT_ID_PERMISSION_ID");

            migrationBuilder.RenameIndex(
                name: "IX_TENANTPERMISSIONS_TENANTID",
                table: "TENANT_PERMISSIONS",
                newName: "IX_TENANT_PERMISSIONS_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_TENANTPERMISSIONS_PERMISSIONID",
                table: "TENANT_PERMISSIONS",
                newName: "IX_TENANT_PERMISSIONS_PERMISSION_ID");

            migrationBuilder.RenameColumn(
                name: "TENANTID",
                table: "TENANT_MENU_OVERRIDES",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "PARENTMENUITEMIDOVERRIDE",
                table: "TENANT_MENU_OVERRIDES",
                newName: "PARENT_MENU_ITEM_ID_OVERRIDE");

            migrationBuilder.RenameColumn(
                name: "ORDEROVERRIDE",
                table: "TENANT_MENU_OVERRIDES",
                newName: "ORDER_OVERRIDE");

            migrationBuilder.RenameColumn(
                name: "NAMEENOVERRIDE",
                table: "TENANT_MENU_OVERRIDES",
                newName: "NAME_EN_OVERRIDE");

            migrationBuilder.RenameColumn(
                name: "NAMEAROVERRIDE",
                table: "TENANT_MENU_OVERRIDES",
                newName: "NAME_AR_OVERRIDE");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "TENANT_MENU_OVERRIDES",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "TENANT_MENU_OVERRIDES",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "MENUITEMID",
                table: "TENANT_MENU_OVERRIDES",
                newName: "MENU_ITEM_ID");

            migrationBuilder.RenameColumn(
                name: "ISHIDDEN",
                table: "TENANT_MENU_OVERRIDES",
                newName: "IS_HIDDEN");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "TENANT_MENU_OVERRIDES",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "TENANT_MENU_OVERRIDES",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "TENANT_MENU_OVERRIDES",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "TENANT_MENU_OVERRIDES",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "TENANT_MENU_OVERRIDES",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "TENANT_MENU_OVERRIDES",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "ADMINID",
                table: "TENANT_MENU_OVERRIDES",
                newName: "ADMIN_ID");

            migrationBuilder.RenameIndex(
                name: "IX_TENANTMENUOVERRIDES_TENANTID",
                table: "TENANT_MENU_OVERRIDES",
                newName: "IX_TENANT_MENU_OVERRIDES_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_TENANTMENUOVERRIDES_SCOPE",
                table: "TENANT_MENU_OVERRIDES",
                newName: "IX_TENANT_MENU_OVERRIDES_SCOPE");

            migrationBuilder.RenameIndex(
                name: "IX_TENANTMENUOVERRIDES_ADMINID",
                table: "TENANT_MENU_OVERRIDES",
                newName: "IX_TENANT_MENU_OVERRIDES_ADMIN_ID");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "TENANT_MEMBERSHIPS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "TENANT_MEMBERSHIPS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "MEMBERTENANTID",
                table: "TENANT_MEMBERSHIPS",
                newName: "MEMBER_TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "TENANT_MEMBERSHIPS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "TENANT_MEMBERSHIPS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "GRANTEDBYADMINID",
                table: "TENANT_MEMBERSHIPS",
                newName: "GRANTED_BY_ADMIN_ID");

            migrationBuilder.RenameColumn(
                name: "GRANTEDAT",
                table: "TENANT_MEMBERSHIPS",
                newName: "GRANTED_AT");

            migrationBuilder.RenameColumn(
                name: "EXPIRESAT",
                table: "TENANT_MEMBERSHIPS",
                newName: "EXPIRES_AT");

            migrationBuilder.RenameColumn(
                name: "EFFECTIVEROLECODE",
                table: "TENANT_MEMBERSHIPS",
                newName: "EFFECTIVE_ROLE_CODE");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "TENANT_MEMBERSHIPS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "TENANT_MEMBERSHIPS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "TENANT_MEMBERSHIPS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "TENANT_MEMBERSHIPS",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "ADMINID",
                table: "TENANT_MEMBERSHIPS",
                newName: "ADMIN_ID");

            migrationBuilder.RenameIndex(
                name: "IX_TENANTMEMBERSHIPS_MEMBERTENANTID",
                table: "TENANT_MEMBERSHIPS",
                newName: "IX_TENANT_MEMBERSHIPS_MEMBER_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_TENANTMEMBERSHIPS_ISDELETED",
                table: "TENANT_MEMBERSHIPS",
                newName: "IX_TENANT_MEMBERSHIPS_IS_DELETED");

            migrationBuilder.RenameIndex(
                name: "IX_TENANTMEMBERSHIPS_EXPIRESAT",
                table: "TENANT_MEMBERSHIPS",
                newName: "IX_TENANT_MEMBERSHIPS_EXPIRES_AT");

            migrationBuilder.RenameIndex(
                name: "IX_TENANTMEMBERSHIPS_ADMINID_MEMBERTENANTID",
                table: "TENANT_MEMBERSHIPS",
                newName: "IX_TENANT_MEMBERSHIPS_ADMIN_ID_MEMBER_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_TENANTMEMBERSHIPS_ADMINID",
                table: "TENANT_MEMBERSHIPS",
                newName: "IX_TENANT_MEMBERSHIPS_ADMIN_ID");

            migrationBuilder.RenameColumn(
                name: "VERIFIEDAT",
                table: "TENANT_DOMAIN",
                newName: "VERIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "VERIFICATIONTOKEN",
                table: "TENANT_DOMAIN",
                newName: "VERIFICATION_TOKEN");

            migrationBuilder.RenameColumn(
                name: "TENANTID",
                table: "TENANT_DOMAIN",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "TENANT_DOMAIN",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "TENANT_DOMAIN",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISVERIFIED",
                table: "TENANT_DOMAIN",
                newName: "IS_VERIFIED");

            migrationBuilder.RenameColumn(
                name: "ISPRIMARY",
                table: "TENANT_DOMAIN",
                newName: "IS_PRIMARY");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "TENANT_DOMAIN",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "TENANT_DOMAIN",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "TENANT_DOMAIN",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "TENANT_DOMAIN",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "TENANT_DOMAIN",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "TENANT_DOMAIN",
                newName: "CREATED_AT");

            migrationBuilder.RenameIndex(
                name: "IX_TENANTDOMAINS_TENANTID_ISPRIMARY",
                table: "TENANT_DOMAIN",
                newName: "IX_TENANT_DOMAIN_TENANT_ID_IS_PRIMARY");

            migrationBuilder.RenameIndex(
                name: "IX_TENANTDOMAINS_TENANTID",
                table: "TENANT_DOMAIN",
                newName: "IX_TENANT_DOMAIN_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_TENANTDOMAINS_DOMAIN",
                table: "TENANT_DOMAIN",
                newName: "IX_TENANT_DOMAIN_DOMAIN");

            migrationBuilder.RenameColumn(
                name: "SLOTREGISTRYJSON",
                table: "SYSTEM_SETTINGS",
                newName: "SLOT_REGISTRY_JSON");

            migrationBuilder.RenameColumn(
                name: "SLOTCONFIGJSON",
                table: "SYSTEM_SETTINGS",
                newName: "SLOT_CONFIG_JSON");

            migrationBuilder.RenameColumn(
                name: "SETTINGSVERSION",
                table: "SYSTEM_SETTINGS",
                newName: "SETTINGS_VERSION");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "SYSTEM_SETTINGS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "SYSTEM_SETTINGS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "LOGINBRANDINGJSON",
                table: "SYSTEM_SETTINGS",
                newName: "LOGIN_BRANDING_JSON");

            migrationBuilder.RenameColumn(
                name: "LAYOUTCATALOGJSON",
                table: "SYSTEM_SETTINGS",
                newName: "LAYOUT_CATALOG_JSON");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "SYSTEM_SETTINGS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "SYSTEM_SETTINGS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "DRAFTDASHBOARDTHEMEJSON",
                table: "SYSTEM_SETTINGS",
                newName: "DRAFT_DASHBOARD_THEME_JSON");

            migrationBuilder.RenameColumn(
                name: "DRAFTBRANDINGJSON",
                table: "SYSTEM_SETTINGS",
                newName: "DRAFT_BRANDING_JSON");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "SYSTEM_SETTINGS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "SYSTEM_SETTINGS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "DEFAULTTHEMEJSON",
                table: "SYSTEM_SETTINGS",
                newName: "DEFAULT_THEME_JSON");

            migrationBuilder.RenameColumn(
                name: "DEFAULTTERMSOFSERVICEURL",
                table: "SYSTEM_SETTINGS",
                newName: "DEFAULT_TERMS_OF_SERVICE_URL");

            migrationBuilder.RenameColumn(
                name: "DEFAULTSECONDARYCOLOR",
                table: "SYSTEM_SETTINGS",
                newName: "DEFAULT_SECONDARY_COLOR");

            migrationBuilder.RenameColumn(
                name: "DEFAULTPRIVACYPOLICYURL",
                table: "SYSTEM_SETTINGS",
                newName: "DEFAULT_PRIVACY_POLICY_URL");

            migrationBuilder.RenameColumn(
                name: "DEFAULTPRIMARYCOLOR",
                table: "SYSTEM_SETTINGS",
                newName: "DEFAULT_PRIMARY_COLOR");

            migrationBuilder.RenameColumn(
                name: "DEFAULTLOGOURL",
                table: "SYSTEM_SETTINGS",
                newName: "DEFAULT_LOGO_URL");

            migrationBuilder.RenameColumn(
                name: "DEFAULTLOGINSUBTITLE",
                table: "SYSTEM_SETTINGS",
                newName: "DEFAULT_LOGIN_SUBTITLE");

            migrationBuilder.RenameColumn(
                name: "DEFAULTLOGINHEADLINE",
                table: "SYSTEM_SETTINGS",
                newName: "DEFAULT_LOGIN_HEADLINE");

            migrationBuilder.RenameColumn(
                name: "DEFAULTFAVICONURL",
                table: "SYSTEM_SETTINGS",
                newName: "DEFAULT_FAVICON_URL");

            migrationBuilder.RenameColumn(
                name: "DEFAULTCOMPANYNAME",
                table: "SYSTEM_SETTINGS",
                newName: "DEFAULT_COMPANY_NAME");

            migrationBuilder.RenameColumn(
                name: "DASHBOARDTHEMEJSON",
                table: "SYSTEM_SETTINGS",
                newName: "DASHBOARD_THEME_JSON");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "SYSTEM_SETTINGS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "SYSTEM_SETTINGS",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "USEDAT",
                table: "SIGNUP_SESSIONS",
                newName: "USED_AT");

            migrationBuilder.RenameColumn(
                name: "TENANTID",
                table: "SIGNUP_SESSIONS",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "SUBSCRIPTIONID",
                table: "SIGNUP_SESSIONS",
                newName: "SUBSCRIPTION_ID");

            migrationBuilder.RenameColumn(
                name: "ROWVERSION",
                table: "SIGNUP_SESSIONS",
                newName: "ROW_VERSION");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "SIGNUP_SESSIONS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "SIGNUP_SESSIONS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "EXPIRESAT",
                table: "SIGNUP_SESSIONS",
                newName: "EXPIRES_AT");

            migrationBuilder.RenameColumn(
                name: "EDITIONID",
                table: "SIGNUP_SESSIONS",
                newName: "EDITION_ID");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "SIGNUP_SESSIONS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "SIGNUP_SESSIONS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "DEFAULTLOCALE",
                table: "SIGNUP_SESSIONS",
                newName: "DEFAULT_LOCALE");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "SIGNUP_SESSIONS",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "BILLINGCYCLE",
                table: "SIGNUP_SESSIONS",
                newName: "BILLING_CYCLE");

            migrationBuilder.RenameColumn(
                name: "ACTIVECHECKOUTSESSIONID",
                table: "SIGNUP_SESSIONS",
                newName: "ACTIVE_CHECKOUT_SESSION_ID");

            migrationBuilder.RenameIndex(
                name: "IX_SIGNUPSESSIONS_TENANTID",
                table: "SIGNUP_SESSIONS",
                newName: "IX_SIGNUP_SESSIONS_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_SIGNUPSESSIONS_STATUS_EXPIRESAT",
                table: "SIGNUP_SESSIONS",
                newName: "IX_SIGNUP_SESSIONS_STATUS_EXPIRES_AT");

            migrationBuilder.RenameIndex(
                name: "IX_SIGNUPSESSIONS_REF",
                table: "SIGNUP_SESSIONS",
                newName: "IX_SIGNUP_SESSIONS_REF");

            migrationBuilder.RenameIndex(
                name: "IX_SIGNUPSESSIONS_ACTIVECHECKOUTSESSIONID",
                table: "SIGNUP_SESSIONS",
                newName: "IX_SIGNUP_SESSIONS_ACTIVE_CHECKOUT_SESSION_ID");

            migrationBuilder.RenameColumn(
                name: "VERSIONNUMBER",
                table: "SETTINGS_AUDIT_LOGS",
                newName: "VERSION_NUMBER");

            migrationBuilder.RenameColumn(
                name: "TENANTID",
                table: "SETTINGS_AUDIT_LOGS",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "PREVIOUSVALUEJSON",
                table: "SETTINGS_AUDIT_LOGS",
                newName: "PREVIOUS_VALUE_JSON");

            migrationBuilder.RenameColumn(
                name: "NEWVALUEJSON",
                table: "SETTINGS_AUDIT_LOGS",
                newName: "NEW_VALUE_JSON");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "SETTINGS_AUDIT_LOGS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "SETTINGS_AUDIT_LOGS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "SETTINGS_AUDIT_LOGS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "SETTINGS_AUDIT_LOGS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "SETTINGS_AUDIT_LOGS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "SETTINGS_AUDIT_LOGS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "SETTINGS_AUDIT_LOGS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "SETTINGS_AUDIT_LOGS",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "CHANGETYPE",
                table: "SETTINGS_AUDIT_LOGS",
                newName: "CHANGE_TYPE");

            migrationBuilder.RenameColumn(
                name: "CHANGEDBYADMINID",
                table: "SETTINGS_AUDIT_LOGS",
                newName: "CHANGED_BY_ADMIN_ID");

            migrationBuilder.RenameColumn(
                name: "CHANGEDAT",
                table: "SETTINGS_AUDIT_LOGS",
                newName: "CHANGED_AT");

            migrationBuilder.RenameIndex(
                name: "IX_SETTINGSAUDITLOGS_TENANTID_VERSIONNUMBER",
                table: "SETTINGS_AUDIT_LOGS",
                newName: "IX_SETTINGS_AUDIT_LOGS_TENANT_ID_VERSION_NUMBER");

            migrationBuilder.RenameIndex(
                name: "IX_SETTINGSAUDITLOGS_TENANTID_CHANGEDAT",
                table: "SETTINGS_AUDIT_LOGS",
                newName: "IX_SETTINGS_AUDIT_LOGS_TENANT_ID_CHANGED_AT");

            migrationBuilder.RenameIndex(
                name: "IX_SETTINGSAUDITLOGS_TENANTID",
                table: "SETTINGS_AUDIT_LOGS",
                newName: "IX_SETTINGS_AUDIT_LOGS_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_SETTINGSAUDITLOGS_CHANGEDBYADMINID",
                table: "SETTINGS_AUDIT_LOGS",
                newName: "IX_SETTINGS_AUDIT_LOGS_CHANGED_BY_ADMIN_ID");

            migrationBuilder.RenameColumn(
                name: "REVOKEDBYADMINID",
                table: "SCOPE_GRANTS",
                newName: "REVOKED_BY_ADMIN_ID");

            migrationBuilder.RenameColumn(
                name: "REVOKEDAT",
                table: "SCOPE_GRANTS",
                newName: "REVOKED_AT");

            migrationBuilder.RenameColumn(
                name: "PERMISSIONID",
                table: "SCOPE_GRANTS",
                newName: "PERMISSION_ID");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "SCOPE_GRANTS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "SCOPE_GRANTS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISREVOKED",
                table: "SCOPE_GRANTS",
                newName: "IS_REVOKED");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "SCOPE_GRANTS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "SCOPE_GRANTS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "GRANTEDBYADMINID",
                table: "SCOPE_GRANTS",
                newName: "GRANTED_BY_ADMIN_ID");

            migrationBuilder.RenameColumn(
                name: "GRANTEDAT",
                table: "SCOPE_GRANTS",
                newName: "GRANTED_AT");

            migrationBuilder.RenameColumn(
                name: "EXPIRESAT",
                table: "SCOPE_GRANTS",
                newName: "EXPIRES_AT");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "SCOPE_GRANTS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "SCOPE_GRANTS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "SCOPE_GRANTS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "SCOPE_GRANTS",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "ADMINID",
                table: "SCOPE_GRANTS",
                newName: "ADMIN_ID");

            migrationBuilder.RenameIndex(
                name: "IX_SCOPEGRANTS_PERMISSIONID",
                table: "SCOPE_GRANTS",
                newName: "IX_SCOPE_GRANTS_PERMISSION_ID");

            migrationBuilder.RenameIndex(
                name: "IX_SCOPEGRANTS_ISDELETED",
                table: "SCOPE_GRANTS",
                newName: "IX_SCOPE_GRANTS_IS_DELETED");

            migrationBuilder.RenameIndex(
                name: "IX_SCOPEGRANTS_EXPIRESAT",
                table: "SCOPE_GRANTS",
                newName: "IX_SCOPE_GRANTS_EXPIRES_AT");

            migrationBuilder.RenameIndex(
                name: "IX_SCOPEGRANTS_ADMINID_PERMISSIONID_ISREVOKED",
                table: "SCOPE_GRANTS",
                newName: "IX_SCOPE_GRANTS_ADMIN_ID_PERMISSION_ID_IS_REVOKED");

            migrationBuilder.RenameIndex(
                name: "IX_SCOPEGRANTS_ADMINID",
                table: "SCOPE_GRANTS",
                newName: "IX_SCOPE_GRANTS_ADMIN_ID");

            migrationBuilder.RenameColumn(
                name: "SCOPEOVERRIDE",
                table: "ROLE_PERMISSIONS",
                newName: "SCOPE_OVERRIDE");

            migrationBuilder.RenameColumn(
                name: "ROLEID",
                table: "ROLE_PERMISSIONS",
                newName: "ROLE_ID");

            migrationBuilder.RenameColumn(
                name: "RESTRICTEDFIELDSJSON",
                table: "ROLE_PERMISSIONS",
                newName: "RESTRICTED_FIELDS_JSON");

            migrationBuilder.RenameColumn(
                name: "PERMISSIONID",
                table: "ROLE_PERMISSIONS",
                newName: "PERMISSION_ID");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "ROLE_PERMISSIONS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "ROLE_PERMISSIONS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "ROLE_PERMISSIONS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "ROLE_PERMISSIONS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "ROLE_PERMISSIONS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "ROLE_PERMISSIONS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "ROLE_PERMISSIONS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "ROLE_PERMISSIONS",
                newName: "CREATED_AT");

            migrationBuilder.RenameIndex(
                name: "IX_ROLEPERMISSIONS_ROLEID_PERMISSIONID",
                table: "ROLE_PERMISSIONS",
                newName: "IX_ROLE_PERMISSIONS_ROLE_ID_PERMISSION_ID");

            migrationBuilder.RenameIndex(
                name: "IX_ROLEPERMISSIONS_PERMISSIONID",
                table: "ROLE_PERMISSIONS",
                newName: "IX_ROLE_PERMISSIONS_PERMISSION_ID");

            migrationBuilder.RenameIndex(
                name: "IX_ROLEPERMISSIONS_ISDELETED",
                table: "ROLE_PERMISSIONS",
                newName: "IX_ROLE_PERMISSIONS_IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ROLEID",
                table: "ROLE_MENU_ITEMS",
                newName: "ROLE_ID");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "ROLE_MENU_ITEMS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "ROLE_MENU_ITEMS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "MENUITEMID",
                table: "ROLE_MENU_ITEMS",
                newName: "MENU_ITEM_ID");

            migrationBuilder.RenameColumn(
                name: "ISVISIBLE",
                table: "ROLE_MENU_ITEMS",
                newName: "IS_VISIBLE");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "ROLE_MENU_ITEMS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "ROLE_MENU_ITEMS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "ROLE_MENU_ITEMS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "ROLE_MENU_ITEMS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "ROLE_MENU_ITEMS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "ROLE_MENU_ITEMS",
                newName: "CREATED_AT");

            migrationBuilder.RenameIndex(
                name: "IX_ROLEMENUITEMS_ROLEID_MENUITEMID",
                table: "ROLE_MENU_ITEMS",
                newName: "IX_ROLE_MENU_ITEMS_ROLE_ID_MENU_ITEM_ID");

            migrationBuilder.RenameIndex(
                name: "IX_ROLEMENUITEMS_ROLEID",
                table: "ROLE_MENU_ITEMS",
                newName: "IX_ROLE_MENU_ITEMS_ROLE_ID");

            migrationBuilder.RenameIndex(
                name: "IX_ROLEMENUITEMS_MENUITEMID",
                table: "ROLE_MENU_ITEMS",
                newName: "IX_ROLE_MENU_ITEMS_MENU_ITEM_ID");

            migrationBuilder.RenameColumn(
                name: "USERID",
                table: "REFRESH_TOKENS",
                newName: "USER_ID");

            migrationBuilder.RenameColumn(
                name: "STAYSIGNEDIN",
                table: "REFRESH_TOKENS",
                newName: "STAY_SIGNED_IN");

            migrationBuilder.RenameColumn(
                name: "REVOKEDREASON",
                table: "REFRESH_TOKENS",
                newName: "REVOKED_REASON");

            migrationBuilder.RenameColumn(
                name: "REVOKEDAT",
                table: "REFRESH_TOKENS",
                newName: "REVOKED_AT");

            migrationBuilder.RenameColumn(
                name: "REPLACEDBYTOKEN",
                table: "REFRESH_TOKENS",
                newName: "REPLACED_BY_TOKEN");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "REFRESH_TOKENS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "REFRESH_TOKENS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "REFRESH_TOKENS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "REFRESH_TOKENS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "IPADDRESS",
                table: "REFRESH_TOKENS",
                newName: "IP_ADDRESS");

            migrationBuilder.RenameColumn(
                name: "IMPERSONATORADMINID",
                table: "REFRESH_TOKENS",
                newName: "IMPERSONATOR_ADMIN_ID");

            migrationBuilder.RenameColumn(
                name: "EXPIRESAT",
                table: "REFRESH_TOKENS",
                newName: "EXPIRES_AT");

            migrationBuilder.RenameColumn(
                name: "DEVICEINFO",
                table: "REFRESH_TOKENS",
                newName: "DEVICE_INFO");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "REFRESH_TOKENS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "REFRESH_TOKENS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "REFRESH_TOKENS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "REFRESH_TOKENS",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "ADMINID",
                table: "REFRESH_TOKENS",
                newName: "ADMIN_ID");

            migrationBuilder.RenameIndex(
                name: "IX_REFRESHTOKENS_USERID",
                table: "REFRESH_TOKENS",
                newName: "IX_REFRESH_TOKENS_USER_ID");

            migrationBuilder.RenameIndex(
                name: "IX_REFRESHTOKENS_TOKEN",
                table: "REFRESH_TOKENS",
                newName: "IX_REFRESH_TOKENS_TOKEN");

            migrationBuilder.RenameIndex(
                name: "IX_REFRESHTOKENS_EXPIRESAT",
                table: "REFRESH_TOKENS",
                newName: "IX_REFRESH_TOKENS_EXPIRES_AT");

            migrationBuilder.RenameIndex(
                name: "IX_REFRESHTOKENS_ADMINID",
                table: "REFRESH_TOKENS",
                newName: "IX_REFRESH_TOKENS_ADMIN_ID");

            migrationBuilder.RenameColumn(
                name: "TOKENEXPIRESAT",
                table: "QR_LOGIN_SESSIONS",
                newName: "TOKEN_EXPIRES_AT");

            migrationBuilder.RenameColumn(
                name: "TENANTID",
                table: "QR_LOGIN_SESSIONS",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "SESSIONTOKEN",
                table: "QR_LOGIN_SESSIONS",
                newName: "SESSION_TOKEN");

            migrationBuilder.RenameColumn(
                name: "REFRESHTOKENVALUE",
                table: "QR_LOGIN_SESSIONS",
                newName: "REFRESH_TOKEN_VALUE");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "QR_LOGIN_SESSIONS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "QR_LOGIN_SESSIONS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "QR_LOGIN_SESSIONS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "QR_LOGIN_SESSIONS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "INITIATORUSERAGENT",
                table: "QR_LOGIN_SESSIONS",
                newName: "INITIATOR_USER_AGENT");

            migrationBuilder.RenameColumn(
                name: "INITIATORIP",
                table: "QR_LOGIN_SESSIONS",
                newName: "INITIATOR_IP");

            migrationBuilder.RenameColumn(
                name: "EXPIRESAT",
                table: "QR_LOGIN_SESSIONS",
                newName: "EXPIRES_AT");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "QR_LOGIN_SESSIONS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "QR_LOGIN_SESSIONS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "QR_LOGIN_SESSIONS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "QR_LOGIN_SESSIONS",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "APPROVEDBYADMINID",
                table: "QR_LOGIN_SESSIONS",
                newName: "APPROVED_BY_ADMIN_ID");

            migrationBuilder.RenameColumn(
                name: "APPROVEDAT",
                table: "QR_LOGIN_SESSIONS",
                newName: "APPROVED_AT");

            migrationBuilder.RenameColumn(
                name: "ACCESSTOKEN",
                table: "QR_LOGIN_SESSIONS",
                newName: "ACCESS_TOKEN");

            migrationBuilder.RenameIndex(
                name: "IX_QRLOGINSESSIONS_STATUS",
                table: "QR_LOGIN_SESSIONS",
                newName: "IX_QR_LOGIN_SESSIONS_STATUS");

            migrationBuilder.RenameIndex(
                name: "IX_QRLOGINSESSIONS_SESSIONTOKEN",
                table: "QR_LOGIN_SESSIONS",
                newName: "IX_QR_LOGIN_SESSIONS_SESSION_TOKEN");

            migrationBuilder.RenameIndex(
                name: "IX_QRLOGINSESSIONS_EXPIRESAT",
                table: "QR_LOGIN_SESSIONS",
                newName: "IX_QR_LOGIN_SESSIONS_EXPIRES_AT");

            migrationBuilder.RenameIndex(
                name: "IX_QRLOGINSESSIONS_APPROVEDBYADMINID",
                table: "QR_LOGIN_SESSIONS",
                newName: "IX_QR_LOGIN_SESSIONS_APPROVED_BY_ADMIN_ID");

            migrationBuilder.RenameColumn(
                name: "RETRYCOUNT",
                table: "OUTBOX_MESSAGES",
                newName: "RETRY_COUNT");

            migrationBuilder.RenameColumn(
                name: "PROCESSEDON",
                table: "OUTBOX_MESSAGES",
                newName: "PROCESSED_ON");

            migrationBuilder.RenameColumn(
                name: "OCCURREDON",
                table: "OUTBOX_MESSAGES",
                newName: "OCCURRED_ON");

            migrationBuilder.RenameColumn(
                name: "USERID",
                table: "OTP_CODES",
                newName: "USER_ID");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "OTP_CODES",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "OTP_CODES",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "MAXATTEMPTS",
                table: "OTP_CODES",
                newName: "MAX_ATTEMPTS");

            migrationBuilder.RenameColumn(
                name: "ISUSED",
                table: "OTP_CODES",
                newName: "IS_USED");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "OTP_CODES",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "OTP_CODES",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "EXPIRESAT",
                table: "OTP_CODES",
                newName: "EXPIRES_AT");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "OTP_CODES",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "OTP_CODES",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "OTP_CODES",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "OTP_CODES",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "ADMINID",
                table: "OTP_CODES",
                newName: "ADMIN_ID");

            migrationBuilder.RenameIndex(
                name: "IX_OTPCODES_USERID",
                table: "OTP_CODES",
                newName: "IX_OTP_CODES_USER_ID");

            migrationBuilder.RenameIndex(
                name: "IX_OTPCODES_EXPIRESAT",
                table: "OTP_CODES",
                newName: "IX_OTP_CODES_EXPIRES_AT");

            migrationBuilder.RenameIndex(
                name: "IX_OTPCODES_EMAIL_PURPOSE_EXPIRESAT",
                table: "OTP_CODES",
                newName: "IX_OTP_CODES_EMAIL_PURPOSE_EXPIRES_AT");

            migrationBuilder.RenameIndex(
                name: "IX_OTPCODES_ADMINID",
                table: "OTP_CODES",
                newName: "IX_OTP_CODES_ADMIN_ID");

            migrationBuilder.RenameColumn(
                name: "TENANTID",
                table: "O_AUTH_APPLICATIONS",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "SAMLSPENTITYID",
                table: "O_AUTH_APPLICATIONS",
                newName: "SAML_SP_ENTITY_ID");

            migrationBuilder.RenameColumn(
                name: "SAMLSPCERTIFICATE",
                table: "O_AUTH_APPLICATIONS",
                newName: "SAML_SP_CERTIFICATE");

            migrationBuilder.RenameColumn(
                name: "SAMLACSURL",
                table: "O_AUTH_APPLICATIONS",
                newName: "SAML_ACS_URL");

            migrationBuilder.RenameColumn(
                name: "REQUIREPKCE",
                table: "O_AUTH_APPLICATIONS",
                newName: "REQUIRE_PKCE");

            migrationBuilder.RenameColumn(
                name: "REQUIRECONSENT",
                table: "O_AUTH_APPLICATIONS",
                newName: "REQUIRE_CONSENT");

            migrationBuilder.RenameColumn(
                name: "REFRESHTOKENLIFETIMEDAYS",
                table: "O_AUTH_APPLICATIONS",
                newName: "REFRESH_TOKEN_LIFETIME_DAYS");

            migrationBuilder.RenameColumn(
                name: "REDIRECTURISJSON",
                table: "O_AUTH_APPLICATIONS",
                newName: "REDIRECT_URIS_JSON");

            migrationBuilder.RenameColumn(
                name: "POSTLOGOUTREDIRECTURISJSON",
                table: "O_AUTH_APPLICATIONS",
                newName: "POST_LOGOUT_REDIRECT_URIS_JSON");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "O_AUTH_APPLICATIONS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "O_AUTH_APPLICATIONS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "LOGOURI",
                table: "O_AUTH_APPLICATIONS",
                newName: "LOGO_URI");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "O_AUTH_APPLICATIONS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "O_AUTH_APPLICATIONS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "DISPLAYNAME",
                table: "O_AUTH_APPLICATIONS",
                newName: "DISPLAY_NAME");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "O_AUTH_APPLICATIONS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "O_AUTH_APPLICATIONS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "O_AUTH_APPLICATIONS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "O_AUTH_APPLICATIONS",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "CLIENTTYPE",
                table: "O_AUTH_APPLICATIONS",
                newName: "CLIENT_TYPE");

            migrationBuilder.RenameColumn(
                name: "CLIENTSECRETHASH",
                table: "O_AUTH_APPLICATIONS",
                newName: "CLIENT_SECRET_HASH");

            migrationBuilder.RenameColumn(
                name: "CLIENTID",
                table: "O_AUTH_APPLICATIONS",
                newName: "CLIENT_ID");

            migrationBuilder.RenameColumn(
                name: "ALLOWEDSCOPES",
                table: "O_AUTH_APPLICATIONS",
                newName: "ALLOWED_SCOPES");

            migrationBuilder.RenameColumn(
                name: "ALLOWEDGRANTTYPES",
                table: "O_AUTH_APPLICATIONS",
                newName: "ALLOWED_GRANT_TYPES");

            migrationBuilder.RenameColumn(
                name: "ACCESSTOKENLIFETIMEMINUTES",
                table: "O_AUTH_APPLICATIONS",
                newName: "ACCESS_TOKEN_LIFETIME_MINUTES");

            migrationBuilder.RenameIndex(
                name: "IX_OAUTHAPPLICATIONS_TENANTID",
                table: "O_AUTH_APPLICATIONS",
                newName: "IX_O_AUTH_APPLICATIONS_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_OAUTHAPPLICATIONS_CLIENTID",
                table: "O_AUTH_APPLICATIONS",
                newName: "IX_O_AUTH_APPLICATIONS_CLIENT_ID");

            migrationBuilder.RenameColumn(
                name: "USERID",
                table: "NOTIFICATION_PREFERENCES",
                newName: "USER_ID");

            migrationBuilder.RenameColumn(
                name: "QUIETHOURSSTART",
                table: "NOTIFICATION_PREFERENCES",
                newName: "QUIET_HOURS_START");

            migrationBuilder.RenameColumn(
                name: "QUIETHOURSEND",
                table: "NOTIFICATION_PREFERENCES",
                newName: "QUIET_HOURS_END");

            migrationBuilder.RenameIndex(
                name: "IX_NOTIFICATIONPREFERENCES_USERID_CHANNEL_CATEGORY",
                table: "NOTIFICATION_PREFERENCES",
                newName: "IX_NOTIFICATION_PREFERENCES_USER_ID_CHANNEL_CATEGORY");

            migrationBuilder.RenameColumn(
                name: "WORKSPACEID",
                table: "MENU_ITEMS",
                newName: "WORKSPACE_ID");

            migrationBuilder.RenameColumn(
                name: "TENANTSCOPEJSON",
                table: "MENU_ITEMS",
                newName: "TENANT_SCOPE_JSON");

            migrationBuilder.RenameColumn(
                name: "REQUIRESTENANTCONTEXT",
                table: "MENU_ITEMS",
                newName: "REQUIRES_TENANT_CONTEXT");

            migrationBuilder.RenameColumn(
                name: "REQUIRESPLATFORMCONTEXT",
                table: "MENU_ITEMS",
                newName: "REQUIRES_PLATFORM_CONTEXT");

            migrationBuilder.RenameColumn(
                name: "PARENTMENUITEMID",
                table: "MENU_ITEMS",
                newName: "PARENT_MENU_ITEM_ID");

            migrationBuilder.RenameColumn(
                name: "NAMEEN",
                table: "MENU_ITEMS",
                newName: "NAME_EN");

            migrationBuilder.RenameColumn(
                name: "NAMEAR",
                table: "MENU_ITEMS",
                newName: "NAME_AR");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "MENU_ITEMS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "MENU_ITEMS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISSYSTEM",
                table: "MENU_ITEMS",
                newName: "IS_SYSTEM");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "MENU_ITEMS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "MENU_ITEMS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "FEATUREFLAG",
                table: "MENU_ITEMS",
                newName: "FEATURE_FLAG");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "MENU_ITEMS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "MENU_ITEMS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "MENU_ITEMS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "MENU_ITEMS",
                newName: "CREATED_AT");

            migrationBuilder.RenameIndex(
                name: "IX_MENUITEMS_WORKSPACEID",
                table: "MENU_ITEMS",
                newName: "IX_MENU_ITEMS_WORKSPACE_ID");

            migrationBuilder.RenameIndex(
                name: "IX_MENUITEMS_SLUG",
                table: "MENU_ITEMS",
                newName: "IX_MENU_ITEMS_SLUG");

            migrationBuilder.RenameIndex(
                name: "IX_MENUITEMS_PARENTMENUITEMID",
                table: "MENU_ITEMS",
                newName: "IX_MENU_ITEMS_PARENT_MENU_ITEM_ID");

            migrationBuilder.RenameIndex(
                name: "IX_MENUITEMS_ISDELETED",
                table: "MENU_ITEMS",
                newName: "IX_MENU_ITEMS_IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "USAGECOUNT",
                table: "LOGIN_THEMES",
                newName: "USAGE_COUNT");

            migrationBuilder.RenameColumn(
                name: "THUMBNAILIMAGEURL",
                table: "LOGIN_THEMES",
                newName: "THUMBNAIL_IMAGE_URL");

            migrationBuilder.RenameColumn(
                name: "THEMESCHEMAVERSION",
                table: "LOGIN_THEMES",
                newName: "THEME_SCHEMA_VERSION");

            migrationBuilder.RenameColumn(
                name: "THEMEDATAJSON",
                table: "LOGIN_THEMES",
                newName: "THEME_DATA_JSON");

            migrationBuilder.RenameColumn(
                name: "TARGETINDUSTRY",
                table: "LOGIN_THEMES",
                newName: "TARGET_INDUSTRY");

            migrationBuilder.RenameColumn(
                name: "TAGSJSON",
                table: "LOGIN_THEMES",
                newName: "TAGS_JSON");

            migrationBuilder.RenameColumn(
                name: "SCREENSHOTSJSON",
                table: "LOGIN_THEMES",
                newName: "SCREENSHOTS_JSON");

            migrationBuilder.RenameColumn(
                name: "REPLACEDBYSLUG",
                table: "LOGIN_THEMES",
                newName: "REPLACED_BY_SLUG");

            migrationBuilder.RenameColumn(
                name: "PUBLISHEDAT",
                table: "LOGIN_THEMES",
                newName: "PUBLISHED_AT");

            migrationBuilder.RenameColumn(
                name: "PRICINGTYPE",
                table: "LOGIN_THEMES",
                newName: "PRICING_TYPE");

            migrationBuilder.RenameColumn(
                name: "PRICECURRENCY",
                table: "LOGIN_THEMES",
                newName: "PRICE_CURRENCY");

            migrationBuilder.RenameColumn(
                name: "PREVIEWIMAGEURL",
                table: "LOGIN_THEMES",
                newName: "PREVIEW_IMAGE_URL");

            migrationBuilder.RenameColumn(
                name: "PREVIEWDARKIMAGEURL",
                table: "LOGIN_THEMES",
                newName: "PREVIEW_DARK_IMAGE_URL");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "LOGIN_THEMES",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "LOGIN_THEMES",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "MINTIERLEVEL",
                table: "LOGIN_THEMES",
                newName: "MIN_TIER_LEVEL");

            migrationBuilder.RenameColumn(
                name: "LONGDESCRIPTION",
                table: "LOGIN_THEMES",
                newName: "LONG_DESCRIPTION");

            migrationBuilder.RenameColumn(
                name: "LIKECOUNT",
                table: "LOGIN_THEMES",
                newName: "LIKE_COUNT");

            migrationBuilder.RenameColumn(
                name: "ISSYSTEM",
                table: "LOGIN_THEMES",
                newName: "IS_SYSTEM");

            migrationBuilder.RenameColumn(
                name: "ISNEW",
                table: "LOGIN_THEMES",
                newName: "IS_NEW");

            migrationBuilder.RenameColumn(
                name: "ISFREE",
                table: "LOGIN_THEMES",
                newName: "IS_FREE");

            migrationBuilder.RenameColumn(
                name: "ISFEATURED",
                table: "LOGIN_THEMES",
                newName: "IS_FEATURED");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "LOGIN_THEMES",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISALSOBUYABLE",
                table: "LOGIN_THEMES",
                newName: "IS_ALSO_BUYABLE");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "LOGIN_THEMES",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "HASDARKMODE",
                table: "LOGIN_THEMES",
                newName: "HAS_DARK_MODE");

            migrationBuilder.RenameColumn(
                name: "HASCONTENTBLOCKS",
                table: "LOGIN_THEMES",
                newName: "HAS_CONTENT_BLOCKS");

            migrationBuilder.RenameColumn(
                name: "HASACCESSIBILITYPRESET",
                table: "LOGIN_THEMES",
                newName: "HAS_ACCESSIBILITY_PRESET");

            migrationBuilder.RenameColumn(
                name: "FEATUREDUNTIL",
                table: "LOGIN_THEMES",
                newName: "FEATURED_UNTIL");

            migrationBuilder.RenameColumn(
                name: "DISPLAYORDER",
                table: "LOGIN_THEMES",
                newName: "DISPLAY_ORDER");

            migrationBuilder.RenameColumn(
                name: "DEPRECATIONNOTICE",
                table: "LOGIN_THEMES",
                newName: "DEPRECATION_NOTICE");

            migrationBuilder.RenameColumn(
                name: "DEPRECATEDAT",
                table: "LOGIN_THEMES",
                newName: "DEPRECATED_AT");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "LOGIN_THEMES",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "LOGIN_THEMES",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "LOGIN_THEMES",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "LOGIN_THEMES",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "COMPATIBLELAYOUTS",
                table: "LOGIN_THEMES",
                newName: "COMPATIBLE_LAYOUTS");

            migrationBuilder.RenameColumn(
                name: "AUTHORNAME",
                table: "LOGIN_THEMES",
                newName: "AUTHOR_NAME");

            migrationBuilder.RenameColumn(
                name: "ACCENTCOLOR",
                table: "LOGIN_THEMES",
                newName: "ACCENT_COLOR");

            migrationBuilder.RenameIndex(
                name: "IX_LOGINTHEMES_TARGETINDUSTRY",
                table: "LOGIN_THEMES",
                newName: "IX_LOGIN_THEMES_TARGET_INDUSTRY");

            migrationBuilder.RenameIndex(
                name: "IX_LOGINTHEMES_SLUG",
                table: "LOGIN_THEMES",
                newName: "IX_LOGIN_THEMES_SLUG");

            migrationBuilder.RenameIndex(
                name: "IX_LOGINTHEMES_PRICINGTYPE",
                table: "LOGIN_THEMES",
                newName: "IX_LOGIN_THEMES_PRICING_TYPE");

            migrationBuilder.RenameIndex(
                name: "IX_LOGINTHEMES_MINTIERLEVEL",
                table: "LOGIN_THEMES",
                newName: "IX_LOGIN_THEMES_MIN_TIER_LEVEL");

            migrationBuilder.RenameIndex(
                name: "IX_LOGINTHEMES_ISNEW",
                table: "LOGIN_THEMES",
                newName: "IX_LOGIN_THEMES_IS_NEW");

            migrationBuilder.RenameIndex(
                name: "IX_LOGINTHEMES_ISFEATURED",
                table: "LOGIN_THEMES",
                newName: "IX_LOGIN_THEMES_IS_FEATURED");

            migrationBuilder.RenameIndex(
                name: "IX_LOGINTHEMES_ISACTIVE_USAGECOUNT",
                table: "LOGIN_THEMES",
                newName: "IX_LOGIN_THEMES_IS_ACTIVE_USAGE_COUNT");

            migrationBuilder.RenameIndex(
                name: "IX_LOGINTHEMES_ISACTIVE_LIKECOUNT",
                table: "LOGIN_THEMES",
                newName: "IX_LOGIN_THEMES_IS_ACTIVE_LIKE_COUNT");

            migrationBuilder.RenameIndex(
                name: "IX_LOGINTHEMES_ISACTIVE",
                table: "LOGIN_THEMES",
                newName: "IX_LOGIN_THEMES_IS_ACTIVE");

            migrationBuilder.RenameIndex(
                name: "IX_LOGINTHEMES_CATEGORY",
                table: "LOGIN_THEMES",
                newName: "IX_LOGIN_THEMES_CATEGORY");

            migrationBuilder.RenameColumn(
                name: "TRANSACTIONREF",
                table: "LOGIN_THEME_PURCHASES",
                newName: "TRANSACTION_REF");

            migrationBuilder.RenameColumn(
                name: "TENANTID",
                table: "LOGIN_THEME_PURCHASES",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "REFUNDEDAT",
                table: "LOGIN_THEME_PURCHASES",
                newName: "REFUNDED_AT");

            migrationBuilder.RenameColumn(
                name: "PURCHASEDBYADMINID",
                table: "LOGIN_THEME_PURCHASES",
                newName: "PURCHASED_BY_ADMIN_ID");

            migrationBuilder.RenameColumn(
                name: "PURCHASEDAT",
                table: "LOGIN_THEME_PURCHASES",
                newName: "PURCHASED_AT");

            migrationBuilder.RenameColumn(
                name: "PAIDAMOUNT",
                table: "LOGIN_THEME_PURCHASES",
                newName: "PAID_AMOUNT");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "LOGIN_THEME_PURCHASES",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "LOGIN_THEME_PURCHASES",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "LOGINTHEMEID",
                table: "LOGIN_THEME_PURCHASES",
                newName: "LOGIN_THEME_ID");

            migrationBuilder.RenameColumn(
                name: "ISREFUNDED",
                table: "LOGIN_THEME_PURCHASES",
                newName: "IS_REFUNDED");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "LOGIN_THEME_PURCHASES",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "LOGIN_THEME_PURCHASES",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "LOGIN_THEME_PURCHASES",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "LOGIN_THEME_PURCHASES",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "LOGIN_THEME_PURCHASES",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "LOGIN_THEME_PURCHASES",
                newName: "CREATED_AT");

            migrationBuilder.RenameIndex(
                name: "IX_LOGINTHEMEPURCHASES_TENANTID_LOGINTHEMEID",
                table: "LOGIN_THEME_PURCHASES",
                newName: "IX_LOGIN_THEME_PURCHASES_TENANT_ID_LOGIN_THEME_ID");

            migrationBuilder.RenameIndex(
                name: "IX_LOGINTHEMEPURCHASES_TENANTID",
                table: "LOGIN_THEME_PURCHASES",
                newName: "IX_LOGIN_THEME_PURCHASES_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_LOGINTHEMEPURCHASES_LOGINTHEMEID",
                table: "LOGIN_THEME_PURCHASES",
                newName: "IX_LOGIN_THEME_PURCHASES_LOGIN_THEME_ID");

            migrationBuilder.RenameColumn(
                name: "PROCESSEDON",
                table: "INBOX_MESSAGES",
                newName: "PROCESSED_ON");

            migrationBuilder.RenameColumn(
                name: "HANDLERNAME",
                table: "INBOX_MESSAGES",
                newName: "HANDLER_NAME");

            migrationBuilder.RenameColumn(
                name: "EVENTID",
                table: "INBOX_MESSAGES",
                newName: "EVENT_ID");

            migrationBuilder.RenameColumn(
                name: "USERINFORMATIONENDPOINT",
                table: "IDENTITY_PROVIDERS",
                newName: "USER_INFORMATION_ENDPOINT");

            migrationBuilder.RenameColumn(
                name: "TOKENENDPOINT",
                table: "IDENTITY_PROVIDERS",
                newName: "TOKEN_ENDPOINT");

            migrationBuilder.RenameColumn(
                name: "TENANTID",
                table: "IDENTITY_PROVIDERS",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "SAMLSSOURL",
                table: "IDENTITY_PROVIDERS",
                newName: "SAML_SSO_URL");

            migrationBuilder.RenameColumn(
                name: "SAMLIDPENTITYID",
                table: "IDENTITY_PROVIDERS",
                newName: "SAML_IDP_ENTITY_ID");

            migrationBuilder.RenameColumn(
                name: "SAMLCERTIFICATE",
                table: "IDENTITY_PROVIDERS",
                newName: "SAML_CERTIFICATE");

            migrationBuilder.RenameColumn(
                name: "REDIRECTURI",
                table: "IDENTITY_PROVIDERS",
                newName: "REDIRECT_URI");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "IDENTITY_PROVIDERS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "IDENTITY_PROVIDERS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "IDENTITY_PROVIDERS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "IDENTITY_PROVIDERS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "ICONURL",
                table: "IDENTITY_PROVIDERS",
                newName: "ICON_URL");

            migrationBuilder.RenameColumn(
                name: "ENABLEDFORUSERS",
                table: "IDENTITY_PROVIDERS",
                newName: "ENABLED_FOR_USERS");

            migrationBuilder.RenameColumn(
                name: "ENABLEDFORADMINS",
                table: "IDENTITY_PROVIDERS",
                newName: "ENABLED_FOR_ADMINS");

            migrationBuilder.RenameColumn(
                name: "DISPLAYORDER",
                table: "IDENTITY_PROVIDERS",
                newName: "DISPLAY_ORDER");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "IDENTITY_PROVIDERS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "IDENTITY_PROVIDERS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "IDENTITY_PROVIDERS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "IDENTITY_PROVIDERS",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "CLIENTSECRETENCRYPTED",
                table: "IDENTITY_PROVIDERS",
                newName: "CLIENT_SECRET_ENCRYPTED");

            migrationBuilder.RenameColumn(
                name: "CLIENTID",
                table: "IDENTITY_PROVIDERS",
                newName: "CLIENT_ID");

            migrationBuilder.RenameColumn(
                name: "CLAIMMAPPINGJSON",
                table: "IDENTITY_PROVIDERS",
                newName: "CLAIM_MAPPING_JSON");

            migrationBuilder.RenameColumn(
                name: "BUTTONLABEL",
                table: "IDENTITY_PROVIDERS",
                newName: "BUTTON_LABEL");

            migrationBuilder.RenameColumn(
                name: "BUTTONCOLOR",
                table: "IDENTITY_PROVIDERS",
                newName: "BUTTON_COLOR");

            migrationBuilder.RenameColumn(
                name: "AUTHORIZATIONENDPOINT",
                table: "IDENTITY_PROVIDERS",
                newName: "AUTHORIZATION_ENDPOINT");

            migrationBuilder.RenameIndex(
                name: "IX_IDENTITYPROVIDERS_TENANTID",
                table: "IDENTITY_PROVIDERS",
                newName: "IX_IDENTITY_PROVIDERS_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_IDENTITYPROVIDERS_ENABLEDFORUSERS",
                table: "IDENTITY_PROVIDERS",
                newName: "IX_IDENTITY_PROVIDERS_ENABLED_FOR_USERS");

            migrationBuilder.RenameIndex(
                name: "IX_IDENTITYPROVIDERS_ENABLEDFORADMINS",
                table: "IDENTITY_PROVIDERS",
                newName: "IX_IDENTITY_PROVIDERS_ENABLED_FOR_ADMINS");

            migrationBuilder.RenameColumn(
                name: "USERID",
                table: "EXTERNAL_LOGINS",
                newName: "USER_ID");

            migrationBuilder.RenameColumn(
                name: "PROVIDERNAME",
                table: "EXTERNAL_LOGINS",
                newName: "PROVIDER_NAME");

            migrationBuilder.RenameColumn(
                name: "PROVIDERKEY",
                table: "EXTERNAL_LOGINS",
                newName: "PROVIDER_KEY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "EXTERNAL_LOGINS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "EXTERNAL_LOGINS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "LINKEDAT",
                table: "EXTERNAL_LOGINS",
                newName: "LINKED_AT");

            migrationBuilder.RenameColumn(
                name: "LASTUSEDAT",
                table: "EXTERNAL_LOGINS",
                newName: "LAST_USED_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "EXTERNAL_LOGINS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "EXTERNAL_LOGINS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "IDENTITYPROVIDERID",
                table: "EXTERNAL_LOGINS",
                newName: "IDENTITY_PROVIDER_ID");

            migrationBuilder.RenameColumn(
                name: "DISPLAYNAME",
                table: "EXTERNAL_LOGINS",
                newName: "DISPLAY_NAME");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "EXTERNAL_LOGINS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "EXTERNAL_LOGINS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "EXTERNAL_LOGINS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "EXTERNAL_LOGINS",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "ADMINID",
                table: "EXTERNAL_LOGINS",
                newName: "ADMIN_ID");

            migrationBuilder.RenameIndex(
                name: "IX_EXTERNALLOGINS_USERID",
                table: "EXTERNAL_LOGINS",
                newName: "IX_EXTERNAL_LOGINS_USER_ID");

            migrationBuilder.RenameIndex(
                name: "IX_EXTERNALLOGINS_PROVIDERNAME_PROVIDERKEY",
                table: "EXTERNAL_LOGINS",
                newName: "IX_EXTERNAL_LOGINS_PROVIDER_NAME_PROVIDER_KEY");

            migrationBuilder.RenameIndex(
                name: "IX_EXTERNALLOGINS_IDENTITYPROVIDERID",
                table: "EXTERNAL_LOGINS",
                newName: "IX_EXTERNAL_LOGINS_IDENTITY_PROVIDER_ID");

            migrationBuilder.RenameIndex(
                name: "IX_EXTERNALLOGINS_ADMINID",
                table: "EXTERNAL_LOGINS",
                newName: "IX_EXTERNAL_LOGINS_ADMIN_ID");

            migrationBuilder.RenameColumn(
                name: "USERID",
                table: "DEVICE_REGISTRATIONS",
                newName: "USER_ID");

            migrationBuilder.RenameColumn(
                name: "REVOKEDAT",
                table: "DEVICE_REGISTRATIONS",
                newName: "REVOKED_AT");

            migrationBuilder.RenameColumn(
                name: "REGISTEREDAT",
                table: "DEVICE_REGISTRATIONS",
                newName: "REGISTERED_AT");

            migrationBuilder.RenameColumn(
                name: "PUSHTOKEN",
                table: "DEVICE_REGISTRATIONS",
                newName: "PUSH_TOKEN");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "DEVICE_REGISTRATIONS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "DEVICE_REGISTRATIONS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "LASTSEENAT",
                table: "DEVICE_REGISTRATIONS",
                newName: "LAST_SEEN_AT");

            migrationBuilder.RenameColumn(
                name: "ISREVOKED",
                table: "DEVICE_REGISTRATIONS",
                newName: "IS_REVOKED");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "DEVICE_REGISTRATIONS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "DEVICE_REGISTRATIONS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "DEVICENAME",
                table: "DEVICE_REGISTRATIONS",
                newName: "DEVICE_NAME");

            migrationBuilder.RenameColumn(
                name: "DEVICEIDENTIFIER",
                table: "DEVICE_REGISTRATIONS",
                newName: "DEVICE_IDENTIFIER");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "DEVICE_REGISTRATIONS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "DEVICE_REGISTRATIONS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "DEVICE_REGISTRATIONS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "DEVICE_REGISTRATIONS",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "ADMINID",
                table: "DEVICE_REGISTRATIONS",
                newName: "ADMIN_ID");

            migrationBuilder.RenameIndex(
                name: "IX_DEVICEREGISTRATIONS_USERID",
                table: "DEVICE_REGISTRATIONS",
                newName: "IX_DEVICE_REGISTRATIONS_USER_ID");

            migrationBuilder.RenameIndex(
                name: "IX_DEVICEREGISTRATIONS_ISDELETED",
                table: "DEVICE_REGISTRATIONS",
                newName: "IX_DEVICE_REGISTRATIONS_IS_DELETED");

            migrationBuilder.RenameIndex(
                name: "IX_DEVICEREGISTRATIONS_DEVICEIDENTIFIER",
                table: "DEVICE_REGISTRATIONS",
                newName: "IX_DEVICE_REGISTRATIONS_DEVICE_IDENTIFIER");

            migrationBuilder.RenameIndex(
                name: "IX_DEVICEREGISTRATIONS_ADMINID",
                table: "DEVICE_REGISTRATIONS",
                newName: "IX_DEVICE_REGISTRATIONS_ADMIN_ID");

            migrationBuilder.RenameColumn(
                name: "THEMEDATAJSON",
                table: "DASHBOARD_PRESETS",
                newName: "THEME_DATA_JSON");

            migrationBuilder.RenameColumn(
                name: "TENANTID",
                table: "DASHBOARD_PRESETS",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "TAGSJSON",
                table: "DASHBOARD_PRESETS",
                newName: "TAGS_JSON");

            migrationBuilder.RenameColumn(
                name: "PREVIEWIMAGEURL",
                table: "DASHBOARD_PRESETS",
                newName: "PREVIEW_IMAGE_URL");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "DASHBOARD_PRESETS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "DASHBOARD_PRESETS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISSYSTEM",
                table: "DASHBOARD_PRESETS",
                newName: "IS_SYSTEM");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "DASHBOARD_PRESETS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "DASHBOARD_PRESETS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "DISPLAYORDER",
                table: "DASHBOARD_PRESETS",
                newName: "DISPLAY_ORDER");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "DASHBOARD_PRESETS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "DASHBOARD_PRESETS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBYADMINID",
                table: "DASHBOARD_PRESETS",
                newName: "CREATED_BY_ADMIN_ID");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "DASHBOARD_PRESETS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "DASHBOARD_PRESETS",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "ACCENTCOLOR",
                table: "DASHBOARD_PRESETS",
                newName: "ACCENT_COLOR");

            migrationBuilder.RenameIndex(
                name: "IX_DASHBOARDPRESETS_TENANTID_ISDELETED_ISACTIVE",
                table: "DASHBOARD_PRESETS",
                newName: "IX_DASHBOARD_PRESETS_TENANT_ID_IS_DELETED_IS_ACTIVE");

            migrationBuilder.RenameIndex(
                name: "IX_DASHBOARDPRESETS_TENANTID",
                table: "DASHBOARD_PRESETS",
                newName: "IX_DASHBOARD_PRESETS_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_DASHBOARDPRESETS_SLUG",
                table: "DASHBOARD_PRESETS",
                newName: "IX_DASHBOARD_PRESETS_SLUG");

            migrationBuilder.RenameIndex(
                name: "IX_DASHBOARDPRESETS_ISSYSTEM",
                table: "DASHBOARD_PRESETS",
                newName: "IX_DASHBOARD_PRESETS_IS_SYSTEM");

            migrationBuilder.RenameIndex(
                name: "IX_DASHBOARDPRESETS_ISDELETED",
                table: "DASHBOARD_PRESETS",
                newName: "IX_DASHBOARD_PRESETS_IS_DELETED");

            migrationBuilder.RenameIndex(
                name: "IX_DASHBOARDPRESETS_CATEGORY",
                table: "DASHBOARD_PRESETS",
                newName: "IX_DASHBOARD_PRESETS_CATEGORY");

            migrationBuilder.RenameColumn(
                name: "USERID",
                table: "AUDIT_LOGS",
                newName: "USER_ID");

            migrationBuilder.RenameColumn(
                name: "USERAGENT",
                table: "AUDIT_LOGS",
                newName: "USER_AGENT");

            migrationBuilder.RenameColumn(
                name: "TENANTID",
                table: "AUDIT_LOGS",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "STATUSCODE",
                table: "AUDIT_LOGS",
                newName: "STATUS_CODE");

            migrationBuilder.RenameColumn(
                name: "OLDVALUES",
                table: "AUDIT_LOGS",
                newName: "OLD_VALUES");

            migrationBuilder.RenameColumn(
                name: "NEWVALUES",
                table: "AUDIT_LOGS",
                newName: "NEW_VALUES");

            migrationBuilder.RenameColumn(
                name: "MODULETAG",
                table: "AUDIT_LOGS",
                newName: "MODULE_TAG");

            migrationBuilder.RenameColumn(
                name: "ISSUCCESS",
                table: "AUDIT_LOGS",
                newName: "IS_SUCCESS");

            migrationBuilder.RenameColumn(
                name: "ISADMIN",
                table: "AUDIT_LOGS",
                newName: "IS_ADMIN");

            migrationBuilder.RenameColumn(
                name: "IPADDRESS",
                table: "AUDIT_LOGS",
                newName: "IP_ADDRESS");

            migrationBuilder.RenameColumn(
                name: "HTTPMETHOD",
                table: "AUDIT_LOGS",
                newName: "HTTP_METHOD");

            migrationBuilder.RenameColumn(
                name: "EVENTTYPE",
                table: "AUDIT_LOGS",
                newName: "EVENT_TYPE");

            migrationBuilder.RenameColumn(
                name: "ERRORMESSAGE",
                table: "AUDIT_LOGS",
                newName: "ERROR_MESSAGE");

            migrationBuilder.RenameColumn(
                name: "ENTITYTYPE",
                table: "AUDIT_LOGS",
                newName: "ENTITY_TYPE");

            migrationBuilder.RenameColumn(
                name: "ENTITYID",
                table: "AUDIT_LOGS",
                newName: "ENTITY_ID");

            migrationBuilder.RenameColumn(
                name: "DURATIONMS",
                table: "AUDIT_LOGS",
                newName: "DURATION_MS");

            migrationBuilder.RenameColumn(
                name: "CORRELATIONID",
                table: "AUDIT_LOGS",
                newName: "CORRELATION_ID");

            migrationBuilder.RenameColumn(
                name: "CHANGEDPROPERTIES",
                table: "AUDIT_LOGS",
                newName: "CHANGED_PROPERTIES");

            migrationBuilder.RenameIndex(
                name: "IX_AUDITLOGS_USERID",
                table: "AUDIT_LOGS",
                newName: "IX_AUDIT_LOGS_USER_ID");

            migrationBuilder.RenameIndex(
                name: "IX_AUDITLOGS_TIMESTAMP",
                table: "AUDIT_LOGS",
                newName: "IX_AUDIT_LOGS_TIMESTAMP");

            migrationBuilder.RenameIndex(
                name: "IX_AUDITLOGS_TENANTID_TIMESTAMP",
                table: "AUDIT_LOGS",
                newName: "IX_AUDIT_LOGS_TENANT_ID_TIMESTAMP");

            migrationBuilder.RenameIndex(
                name: "IX_AUDITLOGS_TENANTID",
                table: "AUDIT_LOGS",
                newName: "IX_AUDIT_LOGS_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_AUDITLOGS_EVENTTYPE_TIMESTAMP",
                table: "AUDIT_LOGS",
                newName: "IX_AUDIT_LOGS_EVENT_TYPE_TIMESTAMP");

            migrationBuilder.RenameIndex(
                name: "IX_AUDITLOGS_EVENTTYPE",
                table: "AUDIT_LOGS",
                newName: "IX_AUDIT_LOGS_EVENT_TYPE");

            migrationBuilder.RenameIndex(
                name: "IX_AUDITLOGS_ENDPOINT_TIMESTAMP",
                table: "AUDIT_LOGS",
                newName: "IX_AUDIT_LOGS_ENDPOINT_TIMESTAMP");

            migrationBuilder.RenameIndex(
                name: "IX_AUDITLOGS_CORRELATIONID",
                table: "AUDIT_LOGS",
                newName: "IX_AUDIT_LOGS_CORRELATION_ID");

            migrationBuilder.RenameColumn(
                name: "WORKSPACEID",
                table: "ADMIN_WORKSPACE_PINS",
                newName: "WORKSPACE_ID");

            migrationBuilder.RenameColumn(
                name: "TENANTID",
                table: "ADMIN_WORKSPACE_PINS",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "SORTORDER",
                table: "ADMIN_WORKSPACE_PINS",
                newName: "SORT_ORDER");

            migrationBuilder.RenameColumn(
                name: "PINNEDAT",
                table: "ADMIN_WORKSPACE_PINS",
                newName: "PINNED_AT");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "ADMIN_WORKSPACE_PINS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "ADMIN_WORKSPACE_PINS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "ADMIN_WORKSPACE_PINS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "ADMIN_WORKSPACE_PINS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "ADMIN_WORKSPACE_PINS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "ADMIN_WORKSPACE_PINS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "ADMIN_WORKSPACE_PINS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "ADMIN_WORKSPACE_PINS",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "ADMINID",
                table: "ADMIN_WORKSPACE_PINS",
                newName: "ADMIN_ID");

            migrationBuilder.RenameIndex(
                name: "IX_ADMINWORKSPACEPINS_WORKSPACEID",
                table: "ADMIN_WORKSPACE_PINS",
                newName: "IX_ADMIN_WORKSPACE_PINS_WORKSPACE_ID");

            migrationBuilder.RenameIndex(
                name: "IX_ADMINWORKSPACEPINS_ADMINID_TENANTID",
                table: "ADMIN_WORKSPACE_PINS",
                newName: "IX_ADMIN_WORKSPACE_PINS_ADMIN_ID_TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "USERGROUPID",
                table: "ADMIN_USER_GROUPS",
                newName: "USER_GROUP_ID");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "ADMIN_USER_GROUPS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "ADMIN_USER_GROUPS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "ADMIN_USER_GROUPS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "ADMIN_USER_GROUPS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "ADMIN_USER_GROUPS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "ADMIN_USER_GROUPS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "ADMIN_USER_GROUPS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "ADMIN_USER_GROUPS",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "ADMINID",
                table: "ADMIN_USER_GROUPS",
                newName: "ADMIN_ID");

            migrationBuilder.RenameIndex(
                name: "IX_ADMINUSERGROUPS_USERGROUPID",
                table: "ADMIN_USER_GROUPS",
                newName: "IX_ADMIN_USER_GROUPS_USER_GROUP_ID");

            migrationBuilder.RenameIndex(
                name: "IX_ADMINUSERGROUPS_ISDELETED",
                table: "ADMIN_USER_GROUPS",
                newName: "IX_ADMIN_USER_GROUPS_IS_DELETED");

            migrationBuilder.RenameIndex(
                name: "IX_ADMINUSERGROUPS_ADMINID_USERGROUPID",
                table: "ADMIN_USER_GROUPS",
                newName: "IX_ADMIN_USER_GROUPS_ADMIN_ID_USER_GROUP_ID");

            migrationBuilder.RenameIndex(
                name: "IX_ADMINUSERGROUPS_ADMINID",
                table: "ADMIN_USER_GROUPS",
                newName: "IX_ADMIN_USER_GROUPS_ADMIN_ID");

            migrationBuilder.RenameColumn(
                name: "TENANTID",
                table: "ADMIN_ROLES",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "ROLEID",
                table: "ADMIN_ROLES",
                newName: "ROLE_ID");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "ADMIN_ROLES",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "ADMIN_ROLES",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "ADMIN_ROLES",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "ADMIN_ROLES",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "INHERITTOCHILDREN",
                table: "ADMIN_ROLES",
                newName: "INHERIT_TO_CHILDREN");

            migrationBuilder.RenameColumn(
                name: "EXPIRESAT",
                table: "ADMIN_ROLES",
                newName: "EXPIRES_AT");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "ADMIN_ROLES",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "ADMIN_ROLES",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "ADMIN_ROLES",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "ADMIN_ROLES",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "ASSIGNEDBY",
                table: "ADMIN_ROLES",
                newName: "ASSIGNED_BY");

            migrationBuilder.RenameColumn(
                name: "ADMINID",
                table: "ADMIN_ROLES",
                newName: "ADMIN_ID");

            migrationBuilder.RenameIndex(
                name: "IX_ADMINROLES_TENANTID",
                table: "ADMIN_ROLES",
                newName: "IX_ADMIN_ROLES_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_ADMINROLES_ROLEID",
                table: "ADMIN_ROLES",
                newName: "IX_ADMIN_ROLES_ROLE_ID");

            migrationBuilder.RenameIndex(
                name: "IX_ADMINROLES_ISDELETED",
                table: "ADMIN_ROLES",
                newName: "IX_ADMIN_ROLES_IS_DELETED");

            migrationBuilder.RenameIndex(
                name: "IX_ADMINROLES_EXPIRESAT",
                table: "ADMIN_ROLES",
                newName: "IX_ADMIN_ROLES_EXPIRES_AT");

            migrationBuilder.RenameIndex(
                name: "IX_ADMINROLES_ADMINID",
                table: "ADMIN_ROLES",
                newName: "IX_ADMIN_ROLES_ADMIN_ID");

            migrationBuilder.RenameColumn(
                name: "SIGNATURECOUNTER",
                table: "ADMIN_PASSKEYS",
                newName: "SIGNATURE_COUNTER");

            migrationBuilder.RenameColumn(
                name: "PUBLICKEY",
                table: "ADMIN_PASSKEYS",
                newName: "PUBLIC_KEY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "ADMIN_PASSKEYS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "ADMIN_PASSKEYS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "LASTUSEDAT",
                table: "ADMIN_PASSKEYS",
                newName: "LAST_USED_AT");

            migrationBuilder.RenameColumn(
                name: "ISDISCOVERABLE",
                table: "ADMIN_PASSKEYS",
                newName: "IS_DISCOVERABLE");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "ADMIN_PASSKEYS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "ADMIN_PASSKEYS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "DEVICENAME",
                table: "ADMIN_PASSKEYS",
                newName: "DEVICE_NAME");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "ADMIN_PASSKEYS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "ADMIN_PASSKEYS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREDENTIALID",
                table: "ADMIN_PASSKEYS",
                newName: "CREDENTIAL_ID");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "ADMIN_PASSKEYS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "ADMIN_PASSKEYS",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "ATTESTATIONTYPE",
                table: "ADMIN_PASSKEYS",
                newName: "ATTESTATION_TYPE");

            migrationBuilder.RenameColumn(
                name: "ADMINID",
                table: "ADMIN_PASSKEYS",
                newName: "ADMIN_ID");

            migrationBuilder.RenameIndex(
                name: "IX_ADMINPASSKEYS_CREDENTIALID",
                table: "ADMIN_PASSKEYS",
                newName: "IX_ADMIN_PASSKEYS_CREDENTIAL_ID");

            migrationBuilder.RenameIndex(
                name: "IX_ADMINPASSKEYS_ADMINID",
                table: "ADMIN_PASSKEYS",
                newName: "IX_ADMIN_PASSKEYS_ADMIN_ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_WEB_AUTHN_CHALLENGES",
                table: "WEB_AUTHN_CHALLENGES",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_USER_NOTIFICATIONS",
                table: "USER_NOTIFICATIONS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_USER_GROUPS",
                table: "USER_GROUPS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_USER_GROUP_ROLES",
                table: "USER_GROUP_ROLES",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_USER_GROUP_RESTRICTIONS",
                table: "USER_GROUP_RESTRICTIONS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_THEME_APPLY_LOGS",
                table: "THEME_APPLY_LOGS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_TENANT_THEME_FAVORITES",
                table: "TENANT_THEME_FAVORITES",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_TENANT_SETTINGS",
                table: "TENANT_SETTINGS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_TENANT_PERMISSIONS",
                table: "TENANT_PERMISSIONS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_TENANT_MENU_OVERRIDES",
                table: "TENANT_MENU_OVERRIDES",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_TENANT_MEMBERSHIPS",
                table: "TENANT_MEMBERSHIPS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_TENANT_DOMAIN",
                table: "TENANT_DOMAIN",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_SYSTEM_SETTINGS",
                table: "SYSTEM_SETTINGS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_SIGNUP_SESSIONS",
                table: "SIGNUP_SESSIONS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_SETTINGS_AUDIT_LOGS",
                table: "SETTINGS_AUDIT_LOGS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_SCOPE_GRANTS",
                table: "SCOPE_GRANTS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_ROLE_PERMISSIONS",
                table: "ROLE_PERMISSIONS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_ROLE_MENU_ITEMS",
                table: "ROLE_MENU_ITEMS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_REFRESH_TOKENS",
                table: "REFRESH_TOKENS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_QR_LOGIN_SESSIONS",
                table: "QR_LOGIN_SESSIONS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_OUTBOX_MESSAGES",
                table: "OUTBOX_MESSAGES",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_OTP_CODES",
                table: "OTP_CODES",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_O_AUTH_APPLICATIONS",
                table: "O_AUTH_APPLICATIONS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_NOTIFICATION_PREFERENCES",
                table: "NOTIFICATION_PREFERENCES",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_MENU_ITEMS",
                table: "MENU_ITEMS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_LOGIN_THEMES",
                table: "LOGIN_THEMES",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_LOGIN_THEME_PURCHASES",
                table: "LOGIN_THEME_PURCHASES",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_INBOX_MESSAGES",
                table: "INBOX_MESSAGES",
                columns: new[] { "EVENT_ID", "HANDLER_NAME" });

            migrationBuilder.AddPrimaryKey(
                name: "PK_IDENTITY_PROVIDERS",
                table: "IDENTITY_PROVIDERS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_EXTERNAL_LOGINS",
                table: "EXTERNAL_LOGINS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_DEVICE_REGISTRATIONS",
                table: "DEVICE_REGISTRATIONS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_DASHBOARD_PRESETS",
                table: "DASHBOARD_PRESETS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_AUDIT_LOGS",
                table: "AUDIT_LOGS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_ADMIN_WORKSPACE_PINS",
                table: "ADMIN_WORKSPACE_PINS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_ADMIN_USER_GROUPS",
                table: "ADMIN_USER_GROUPS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_ADMIN_ROLES",
                table: "ADMIN_ROLES",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_ADMIN_PASSKEYS",
                table: "ADMIN_PASSKEYS",
                column: "ID");

            migrationBuilder.CreateIndex(
                name: "IX_ROLES_CODE_TENANT_ID",
                table: "ROLES",
                columns: new[] { "CODE", "TENANT_ID" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ADMINS_TENANT_ID_EMAIL",
                table: "ADMINS",
                columns: new[] { "TENANT_ID", "EMAIL" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_USER_GROUPS_TENANT_ID_CODE",
                table: "USER_GROUPS",
                columns: new[] { "TENANT_ID", "CODE" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_TENANT_MENU_OVERRIDES_MENU_ITEM_ID_TENANT_ID_ADMIN_ID",
                table: "TENANT_MENU_OVERRIDES",
                columns: new[] { "MENU_ITEM_ID", "TENANT_ID", "ADMIN_ID" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL AND \"ADMIN_ID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_IDENTITY_PROVIDERS_SLUG_TENANT_ID",
                table: "IDENTITY_PROVIDERS",
                columns: new[] { "SLUG", "TENANT_ID" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ADMIN_WORKSPACE_PINS_ADMIN_ID_TENANT_ID_WORKSPACE_ID",
                table: "ADMIN_WORKSPACE_PINS",
                columns: new[] { "ADMIN_ID", "TENANT_ID", "WORKSPACE_ID" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ADMIN_ROLES_ADMIN_ID_ROLE_ID_TENANT_ID",
                table: "ADMIN_ROLES",
                columns: new[] { "ADMIN_ID", "ROLE_ID", "TENANT_ID" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_ADMIN_PASSKEYS_ADMINS_ADMIN_ID",
                table: "ADMIN_PASSKEYS",
                column: "ADMIN_ID",
                principalTable: "ADMINS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_ADMIN_ROLES_ADMINS_ADMIN_ID",
                table: "ADMIN_ROLES",
                column: "ADMIN_ID",
                principalTable: "ADMINS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_ADMIN_ROLES_ROLES_ROLE_ID",
                table: "ADMIN_ROLES",
                column: "ROLE_ID",
                principalTable: "ROLES",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_ADMIN_ROLES_TENANTS_TENANT_ID",
                table: "ADMIN_ROLES",
                column: "TENANT_ID",
                principalTable: "TENANTS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ADMIN_USER_GROUPS_ADMINS_ADMIN_ID",
                table: "ADMIN_USER_GROUPS",
                column: "ADMIN_ID",
                principalTable: "ADMINS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_ADMIN_USER_GROUPS_USER_GROUPS_USER_GROUP_ID",
                table: "ADMIN_USER_GROUPS",
                column: "USER_GROUP_ID",
                principalTable: "USER_GROUPS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_ADMIN_WORKSPACE_PINS_ADMINS_ADMIN_ID",
                table: "ADMIN_WORKSPACE_PINS",
                column: "ADMIN_ID",
                principalTable: "ADMINS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_ADMIN_WORKSPACE_PINS_WORKSPACES_WORKSPACE_ID",
                table: "ADMIN_WORKSPACE_PINS",
                column: "WORKSPACE_ID",
                principalTable: "WORKSPACES",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_ADMINS_TENANTS_TENANT_ID",
                table: "ADMINS",
                column: "TENANT_ID",
                principalTable: "TENANTS",
                principalColumn: "ID");

            migrationBuilder.AddForeignKey(
                name: "FK_DASHBOARD_PRESETS_TENANTS_TENANT_ID",
                table: "DASHBOARD_PRESETS",
                column: "TENANT_ID",
                principalTable: "TENANTS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_DEVICE_REGISTRATIONS_ADMINS_ADMIN_ID",
                table: "DEVICE_REGISTRATIONS",
                column: "ADMIN_ID",
                principalTable: "ADMINS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_DEVICE_REGISTRATIONS_USERS_USER_ID",
                table: "DEVICE_REGISTRATIONS",
                column: "USER_ID",
                principalTable: "USERS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_EXTERNAL_LOGINS_ADMINS_ADMIN_ID",
                table: "EXTERNAL_LOGINS",
                column: "ADMIN_ID",
                principalTable: "ADMINS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_EXTERNAL_LOGINS_IDENTITY_PROVIDERS_IDENTITY_PROVIDER_ID",
                table: "EXTERNAL_LOGINS",
                column: "IDENTITY_PROVIDER_ID",
                principalTable: "IDENTITY_PROVIDERS",
                principalColumn: "ID",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_EXTERNAL_LOGINS_USERS_USER_ID",
                table: "EXTERNAL_LOGINS",
                column: "USER_ID",
                principalTable: "USERS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_IDENTITY_PROVIDERS_TENANTS_TENANT_ID",
                table: "IDENTITY_PROVIDERS",
                column: "TENANT_ID",
                principalTable: "TENANTS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_LOGIN_THEME_PURCHASES_LOGIN_THEMES_LOGIN_THEME_ID",
                table: "LOGIN_THEME_PURCHASES",
                column: "LOGIN_THEME_ID",
                principalTable: "LOGIN_THEMES",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_MENU_ITEMS_MENU_ITEMS_PARENT_MENU_ITEM_ID",
                table: "MENU_ITEMS",
                column: "PARENT_MENU_ITEM_ID",
                principalTable: "MENU_ITEMS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_MENU_ITEMS_WORKSPACES_WORKSPACE_ID",
                table: "MENU_ITEMS",
                column: "WORKSPACE_ID",
                principalTable: "WORKSPACES",
                principalColumn: "ID",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_O_AUTH_APPLICATIONS_TENANTS_TENANT_ID",
                table: "O_AUTH_APPLICATIONS",
                column: "TENANT_ID",
                principalTable: "TENANTS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_OTP_CODES_ADMINS_ADMIN_ID",
                table: "OTP_CODES",
                column: "ADMIN_ID",
                principalTable: "ADMINS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_OTP_CODES_USERS_USER_ID",
                table: "OTP_CODES",
                column: "USER_ID",
                principalTable: "USERS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_QR_LOGIN_SESSIONS_ADMINS_APPROVED_BY_ADMIN_ID",
                table: "QR_LOGIN_SESSIONS",
                column: "APPROVED_BY_ADMIN_ID",
                principalTable: "ADMINS",
                principalColumn: "ID",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_REFRESH_TOKENS_ADMINS_ADMIN_ID",
                table: "REFRESH_TOKENS",
                column: "ADMIN_ID",
                principalTable: "ADMINS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_REFRESH_TOKENS_USERS_USER_ID",
                table: "REFRESH_TOKENS",
                column: "USER_ID",
                principalTable: "USERS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_ROLE_MENU_ITEMS_MENU_ITEMS_MENU_ITEM_ID",
                table: "ROLE_MENU_ITEMS",
                column: "MENU_ITEM_ID",
                principalTable: "MENU_ITEMS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_ROLE_MENU_ITEMS_ROLES_ROLE_ID",
                table: "ROLE_MENU_ITEMS",
                column: "ROLE_ID",
                principalTable: "ROLES",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_ROLE_PERMISSIONS_PERMISSIONS_PERMISSION_ID",
                table: "ROLE_PERMISSIONS",
                column: "PERMISSION_ID",
                principalTable: "PERMISSIONS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_ROLE_PERMISSIONS_ROLES_ROLE_ID",
                table: "ROLE_PERMISSIONS",
                column: "ROLE_ID",
                principalTable: "ROLES",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_ROLES_TENANTS_TENANT_ID",
                table: "ROLES",
                column: "TENANT_ID",
                principalTable: "TENANTS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SCOPE_GRANTS_ADMINS_ADMIN_ID",
                table: "SCOPE_GRANTS",
                column: "ADMIN_ID",
                principalTable: "ADMINS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_SCOPE_GRANTS_PERMISSIONS_PERMISSION_ID",
                table: "SCOPE_GRANTS",
                column: "PERMISSION_ID",
                principalTable: "PERMISSIONS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_SETTINGS_AUDIT_LOGS_ADMINS_CHANGED_BY_ADMIN_ID",
                table: "SETTINGS_AUDIT_LOGS",
                column: "CHANGED_BY_ADMIN_ID",
                principalTable: "ADMINS",
                principalColumn: "ID");

            migrationBuilder.AddForeignKey(
                name: "FK_SETTINGS_AUDIT_LOGS_TENANTS_TENANT_ID",
                table: "SETTINGS_AUDIT_LOGS",
                column: "TENANT_ID",
                principalTable: "TENANTS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_TENANT_DOMAIN_TENANTS_TENANT_ID",
                table: "TENANT_DOMAIN",
                column: "TENANT_ID",
                principalTable: "TENANTS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_TENANT_MEMBERSHIPS_ADMINS_ADMIN_ID",
                table: "TENANT_MEMBERSHIPS",
                column: "ADMIN_ID",
                principalTable: "ADMINS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_TENANT_MEMBERSHIPS_TENANTS_MEMBER_TENANT_ID",
                table: "TENANT_MEMBERSHIPS",
                column: "MEMBER_TENANT_ID",
                principalTable: "TENANTS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_TENANT_MENU_OVERRIDES_MENU_ITEMS_MENU_ITEM_ID",
                table: "TENANT_MENU_OVERRIDES",
                column: "MENU_ITEM_ID",
                principalTable: "MENU_ITEMS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_TENANT_PERMISSIONS_PERMISSIONS_PERMISSION_ID",
                table: "TENANT_PERMISSIONS",
                column: "PERMISSION_ID",
                principalTable: "PERMISSIONS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_TENANT_PERMISSIONS_TENANTS_TENANT_ID",
                table: "TENANT_PERMISSIONS",
                column: "TENANT_ID",
                principalTable: "TENANTS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_TENANT_SETTINGS_TENANTS_TENANT_ID",
                table: "TENANT_SETTINGS",
                column: "TENANT_ID",
                principalTable: "TENANTS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_TENANT_THEME_FAVORITES_ADMINS_ADMIN_ID",
                table: "TENANT_THEME_FAVORITES",
                column: "ADMIN_ID",
                principalTable: "ADMINS",
                principalColumn: "ID");

            migrationBuilder.AddForeignKey(
                name: "FK_TENANT_THEME_FAVORITES_LOGIN_THEMES_LOGIN_THEME_ID",
                table: "TENANT_THEME_FAVORITES",
                column: "LOGIN_THEME_ID",
                principalTable: "LOGIN_THEMES",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_TENANT_THEME_FAVORITES_TENANTS_TENANT_ID",
                table: "TENANT_THEME_FAVORITES",
                column: "TENANT_ID",
                principalTable: "TENANTS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_TENANTS_TENANTS_PARENT_TENANT_ID",
                table: "TENANTS",
                column: "PARENT_TENANT_ID",
                principalTable: "TENANTS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_THEME_APPLY_LOGS_ADMINS_ADMIN_ID",
                table: "THEME_APPLY_LOGS",
                column: "ADMIN_ID",
                principalTable: "ADMINS",
                principalColumn: "ID");

            migrationBuilder.AddForeignKey(
                name: "FK_THEME_APPLY_LOGS_LOGIN_THEMES_LOGIN_THEME_ID",
                table: "THEME_APPLY_LOGS",
                column: "LOGIN_THEME_ID",
                principalTable: "LOGIN_THEMES",
                principalColumn: "ID");

            migrationBuilder.AddForeignKey(
                name: "FK_THEME_APPLY_LOGS_TENANTS_TENANT_ID",
                table: "THEME_APPLY_LOGS",
                column: "TENANT_ID",
                principalTable: "TENANTS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_USER_GROUP_RESTRICTIONS_USER_GROUPS_USER_GROUP_ID",
                table: "USER_GROUP_RESTRICTIONS",
                column: "USER_GROUP_ID",
                principalTable: "USER_GROUPS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_USER_GROUP_ROLES_ROLES_ROLE_ID",
                table: "USER_GROUP_ROLES",
                column: "ROLE_ID",
                principalTable: "ROLES",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_USER_GROUP_ROLES_USER_GROUPS_USER_GROUP_ID",
                table: "USER_GROUP_ROLES",
                column: "USER_GROUP_ID",
                principalTable: "USER_GROUPS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_USER_GROUPS_TENANTS_TENANT_ID",
                table: "USER_GROUPS",
                column: "TENANT_ID",
                principalTable: "TENANTS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_USERS_TENANTS_TENANT_ID",
                table: "USERS",
                column: "TENANT_ID",
                principalTable: "TENANTS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_WEB_AUTHN_CHALLENGES_ADMINS_ADMIN_ID",
                table: "WEB_AUTHN_CHALLENGES",
                column: "ADMIN_ID",
                principalTable: "ADMINS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ADMIN_PASSKEYS_ADMINS_ADMIN_ID",
                table: "ADMIN_PASSKEYS");

            migrationBuilder.DropForeignKey(
                name: "FK_ADMIN_ROLES_ADMINS_ADMIN_ID",
                table: "ADMIN_ROLES");

            migrationBuilder.DropForeignKey(
                name: "FK_ADMIN_ROLES_ROLES_ROLE_ID",
                table: "ADMIN_ROLES");

            migrationBuilder.DropForeignKey(
                name: "FK_ADMIN_ROLES_TENANTS_TENANT_ID",
                table: "ADMIN_ROLES");

            migrationBuilder.DropForeignKey(
                name: "FK_ADMIN_USER_GROUPS_ADMINS_ADMIN_ID",
                table: "ADMIN_USER_GROUPS");

            migrationBuilder.DropForeignKey(
                name: "FK_ADMIN_USER_GROUPS_USER_GROUPS_USER_GROUP_ID",
                table: "ADMIN_USER_GROUPS");

            migrationBuilder.DropForeignKey(
                name: "FK_ADMIN_WORKSPACE_PINS_ADMINS_ADMIN_ID",
                table: "ADMIN_WORKSPACE_PINS");

            migrationBuilder.DropForeignKey(
                name: "FK_ADMIN_WORKSPACE_PINS_WORKSPACES_WORKSPACE_ID",
                table: "ADMIN_WORKSPACE_PINS");

            migrationBuilder.DropForeignKey(
                name: "FK_ADMINS_TENANTS_TENANT_ID",
                table: "ADMINS");

            migrationBuilder.DropForeignKey(
                name: "FK_DASHBOARD_PRESETS_TENANTS_TENANT_ID",
                table: "DASHBOARD_PRESETS");

            migrationBuilder.DropForeignKey(
                name: "FK_DEVICE_REGISTRATIONS_ADMINS_ADMIN_ID",
                table: "DEVICE_REGISTRATIONS");

            migrationBuilder.DropForeignKey(
                name: "FK_DEVICE_REGISTRATIONS_USERS_USER_ID",
                table: "DEVICE_REGISTRATIONS");

            migrationBuilder.DropForeignKey(
                name: "FK_EXTERNAL_LOGINS_ADMINS_ADMIN_ID",
                table: "EXTERNAL_LOGINS");

            migrationBuilder.DropForeignKey(
                name: "FK_EXTERNAL_LOGINS_IDENTITY_PROVIDERS_IDENTITY_PROVIDER_ID",
                table: "EXTERNAL_LOGINS");

            migrationBuilder.DropForeignKey(
                name: "FK_EXTERNAL_LOGINS_USERS_USER_ID",
                table: "EXTERNAL_LOGINS");

            migrationBuilder.DropForeignKey(
                name: "FK_IDENTITY_PROVIDERS_TENANTS_TENANT_ID",
                table: "IDENTITY_PROVIDERS");

            migrationBuilder.DropForeignKey(
                name: "FK_LOGIN_THEME_PURCHASES_LOGIN_THEMES_LOGIN_THEME_ID",
                table: "LOGIN_THEME_PURCHASES");

            migrationBuilder.DropForeignKey(
                name: "FK_MENU_ITEMS_MENU_ITEMS_PARENT_MENU_ITEM_ID",
                table: "MENU_ITEMS");

            migrationBuilder.DropForeignKey(
                name: "FK_MENU_ITEMS_WORKSPACES_WORKSPACE_ID",
                table: "MENU_ITEMS");

            migrationBuilder.DropForeignKey(
                name: "FK_O_AUTH_APPLICATIONS_TENANTS_TENANT_ID",
                table: "O_AUTH_APPLICATIONS");

            migrationBuilder.DropForeignKey(
                name: "FK_OTP_CODES_ADMINS_ADMIN_ID",
                table: "OTP_CODES");

            migrationBuilder.DropForeignKey(
                name: "FK_OTP_CODES_USERS_USER_ID",
                table: "OTP_CODES");

            migrationBuilder.DropForeignKey(
                name: "FK_QR_LOGIN_SESSIONS_ADMINS_APPROVED_BY_ADMIN_ID",
                table: "QR_LOGIN_SESSIONS");

            migrationBuilder.DropForeignKey(
                name: "FK_REFRESH_TOKENS_ADMINS_ADMIN_ID",
                table: "REFRESH_TOKENS");

            migrationBuilder.DropForeignKey(
                name: "FK_REFRESH_TOKENS_USERS_USER_ID",
                table: "REFRESH_TOKENS");

            migrationBuilder.DropForeignKey(
                name: "FK_ROLE_MENU_ITEMS_MENU_ITEMS_MENU_ITEM_ID",
                table: "ROLE_MENU_ITEMS");

            migrationBuilder.DropForeignKey(
                name: "FK_ROLE_MENU_ITEMS_ROLES_ROLE_ID",
                table: "ROLE_MENU_ITEMS");

            migrationBuilder.DropForeignKey(
                name: "FK_ROLE_PERMISSIONS_PERMISSIONS_PERMISSION_ID",
                table: "ROLE_PERMISSIONS");

            migrationBuilder.DropForeignKey(
                name: "FK_ROLE_PERMISSIONS_ROLES_ROLE_ID",
                table: "ROLE_PERMISSIONS");

            migrationBuilder.DropForeignKey(
                name: "FK_ROLES_TENANTS_TENANT_ID",
                table: "ROLES");

            migrationBuilder.DropForeignKey(
                name: "FK_SCOPE_GRANTS_ADMINS_ADMIN_ID",
                table: "SCOPE_GRANTS");

            migrationBuilder.DropForeignKey(
                name: "FK_SCOPE_GRANTS_PERMISSIONS_PERMISSION_ID",
                table: "SCOPE_GRANTS");

            migrationBuilder.DropForeignKey(
                name: "FK_SETTINGS_AUDIT_LOGS_ADMINS_CHANGED_BY_ADMIN_ID",
                table: "SETTINGS_AUDIT_LOGS");

            migrationBuilder.DropForeignKey(
                name: "FK_SETTINGS_AUDIT_LOGS_TENANTS_TENANT_ID",
                table: "SETTINGS_AUDIT_LOGS");

            migrationBuilder.DropForeignKey(
                name: "FK_TENANT_DOMAIN_TENANTS_TENANT_ID",
                table: "TENANT_DOMAIN");

            migrationBuilder.DropForeignKey(
                name: "FK_TENANT_MEMBERSHIPS_ADMINS_ADMIN_ID",
                table: "TENANT_MEMBERSHIPS");

            migrationBuilder.DropForeignKey(
                name: "FK_TENANT_MEMBERSHIPS_TENANTS_MEMBER_TENANT_ID",
                table: "TENANT_MEMBERSHIPS");

            migrationBuilder.DropForeignKey(
                name: "FK_TENANT_MENU_OVERRIDES_MENU_ITEMS_MENU_ITEM_ID",
                table: "TENANT_MENU_OVERRIDES");

            migrationBuilder.DropForeignKey(
                name: "FK_TENANT_PERMISSIONS_PERMISSIONS_PERMISSION_ID",
                table: "TENANT_PERMISSIONS");

            migrationBuilder.DropForeignKey(
                name: "FK_TENANT_PERMISSIONS_TENANTS_TENANT_ID",
                table: "TENANT_PERMISSIONS");

            migrationBuilder.DropForeignKey(
                name: "FK_TENANT_SETTINGS_TENANTS_TENANT_ID",
                table: "TENANT_SETTINGS");

            migrationBuilder.DropForeignKey(
                name: "FK_TENANT_THEME_FAVORITES_ADMINS_ADMIN_ID",
                table: "TENANT_THEME_FAVORITES");

            migrationBuilder.DropForeignKey(
                name: "FK_TENANT_THEME_FAVORITES_LOGIN_THEMES_LOGIN_THEME_ID",
                table: "TENANT_THEME_FAVORITES");

            migrationBuilder.DropForeignKey(
                name: "FK_TENANT_THEME_FAVORITES_TENANTS_TENANT_ID",
                table: "TENANT_THEME_FAVORITES");

            migrationBuilder.DropForeignKey(
                name: "FK_TENANTS_TENANTS_PARENT_TENANT_ID",
                table: "TENANTS");

            migrationBuilder.DropForeignKey(
                name: "FK_THEME_APPLY_LOGS_ADMINS_ADMIN_ID",
                table: "THEME_APPLY_LOGS");

            migrationBuilder.DropForeignKey(
                name: "FK_THEME_APPLY_LOGS_LOGIN_THEMES_LOGIN_THEME_ID",
                table: "THEME_APPLY_LOGS");

            migrationBuilder.DropForeignKey(
                name: "FK_THEME_APPLY_LOGS_TENANTS_TENANT_ID",
                table: "THEME_APPLY_LOGS");

            migrationBuilder.DropForeignKey(
                name: "FK_USER_GROUP_RESTRICTIONS_USER_GROUPS_USER_GROUP_ID",
                table: "USER_GROUP_RESTRICTIONS");

            migrationBuilder.DropForeignKey(
                name: "FK_USER_GROUP_ROLES_ROLES_ROLE_ID",
                table: "USER_GROUP_ROLES");

            migrationBuilder.DropForeignKey(
                name: "FK_USER_GROUP_ROLES_USER_GROUPS_USER_GROUP_ID",
                table: "USER_GROUP_ROLES");

            migrationBuilder.DropForeignKey(
                name: "FK_USER_GROUPS_TENANTS_TENANT_ID",
                table: "USER_GROUPS");

            migrationBuilder.DropForeignKey(
                name: "FK_USERS_TENANTS_TENANT_ID",
                table: "USERS");

            migrationBuilder.DropForeignKey(
                name: "FK_WEB_AUTHN_CHALLENGES_ADMINS_ADMIN_ID",
                table: "WEB_AUTHN_CHALLENGES");

            migrationBuilder.DropIndex(
                name: "IX_ROLES_CODE_TENANT_ID",
                table: "ROLES");

            migrationBuilder.DropIndex(
                name: "IX_ADMINS_TENANT_ID_EMAIL",
                table: "ADMINS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_WEB_AUTHN_CHALLENGES",
                table: "WEB_AUTHN_CHALLENGES");

            migrationBuilder.DropPrimaryKey(
                name: "PK_USER_NOTIFICATIONS",
                table: "USER_NOTIFICATIONS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_USER_GROUPS",
                table: "USER_GROUPS");

            migrationBuilder.DropIndex(
                name: "IX_USER_GROUPS_TENANT_ID_CODE",
                table: "USER_GROUPS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_USER_GROUP_ROLES",
                table: "USER_GROUP_ROLES");

            migrationBuilder.DropPrimaryKey(
                name: "PK_USER_GROUP_RESTRICTIONS",
                table: "USER_GROUP_RESTRICTIONS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_THEME_APPLY_LOGS",
                table: "THEME_APPLY_LOGS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_TENANT_THEME_FAVORITES",
                table: "TENANT_THEME_FAVORITES");

            migrationBuilder.DropPrimaryKey(
                name: "PK_TENANT_SETTINGS",
                table: "TENANT_SETTINGS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_TENANT_PERMISSIONS",
                table: "TENANT_PERMISSIONS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_TENANT_MENU_OVERRIDES",
                table: "TENANT_MENU_OVERRIDES");

            migrationBuilder.DropIndex(
                name: "IX_TENANT_MENU_OVERRIDES_MENU_ITEM_ID_TENANT_ID_ADMIN_ID",
                table: "TENANT_MENU_OVERRIDES");

            migrationBuilder.DropPrimaryKey(
                name: "PK_TENANT_MEMBERSHIPS",
                table: "TENANT_MEMBERSHIPS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_TENANT_DOMAIN",
                table: "TENANT_DOMAIN");

            migrationBuilder.DropPrimaryKey(
                name: "PK_SYSTEM_SETTINGS",
                table: "SYSTEM_SETTINGS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_SIGNUP_SESSIONS",
                table: "SIGNUP_SESSIONS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_SETTINGS_AUDIT_LOGS",
                table: "SETTINGS_AUDIT_LOGS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_SCOPE_GRANTS",
                table: "SCOPE_GRANTS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_ROLE_PERMISSIONS",
                table: "ROLE_PERMISSIONS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_ROLE_MENU_ITEMS",
                table: "ROLE_MENU_ITEMS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_REFRESH_TOKENS",
                table: "REFRESH_TOKENS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_QR_LOGIN_SESSIONS",
                table: "QR_LOGIN_SESSIONS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_OUTBOX_MESSAGES",
                table: "OUTBOX_MESSAGES");

            migrationBuilder.DropPrimaryKey(
                name: "PK_OTP_CODES",
                table: "OTP_CODES");

            migrationBuilder.DropPrimaryKey(
                name: "PK_O_AUTH_APPLICATIONS",
                table: "O_AUTH_APPLICATIONS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_NOTIFICATION_PREFERENCES",
                table: "NOTIFICATION_PREFERENCES");

            migrationBuilder.DropPrimaryKey(
                name: "PK_MENU_ITEMS",
                table: "MENU_ITEMS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_LOGIN_THEMES",
                table: "LOGIN_THEMES");

            migrationBuilder.DropPrimaryKey(
                name: "PK_LOGIN_THEME_PURCHASES",
                table: "LOGIN_THEME_PURCHASES");

            migrationBuilder.DropPrimaryKey(
                name: "PK_INBOX_MESSAGES",
                table: "INBOX_MESSAGES");

            migrationBuilder.DropPrimaryKey(
                name: "PK_IDENTITY_PROVIDERS",
                table: "IDENTITY_PROVIDERS");

            migrationBuilder.DropIndex(
                name: "IX_IDENTITY_PROVIDERS_SLUG_TENANT_ID",
                table: "IDENTITY_PROVIDERS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_EXTERNAL_LOGINS",
                table: "EXTERNAL_LOGINS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_DEVICE_REGISTRATIONS",
                table: "DEVICE_REGISTRATIONS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_DASHBOARD_PRESETS",
                table: "DASHBOARD_PRESETS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_AUDIT_LOGS",
                table: "AUDIT_LOGS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_ADMIN_WORKSPACE_PINS",
                table: "ADMIN_WORKSPACE_PINS");

            migrationBuilder.DropIndex(
                name: "IX_ADMIN_WORKSPACE_PINS_ADMIN_ID_TENANT_ID_WORKSPACE_ID",
                table: "ADMIN_WORKSPACE_PINS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_ADMIN_USER_GROUPS",
                table: "ADMIN_USER_GROUPS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_ADMIN_ROLES",
                table: "ADMIN_ROLES");

            migrationBuilder.DropIndex(
                name: "IX_ADMIN_ROLES_ADMIN_ID_ROLE_ID_TENANT_ID",
                table: "ADMIN_ROLES");

            migrationBuilder.DropPrimaryKey(
                name: "PK_ADMIN_PASSKEYS",
                table: "ADMIN_PASSKEYS");

            migrationBuilder.RenameTable(
                name: "WEB_AUTHN_CHALLENGES",
                newName: "WEBAUTHNCHALLENGES");

            migrationBuilder.RenameTable(
                name: "USER_NOTIFICATIONS",
                newName: "USERNOTIFICATIONS");

            migrationBuilder.RenameTable(
                name: "USER_GROUPS",
                newName: "USERGROUPS");

            migrationBuilder.RenameTable(
                name: "USER_GROUP_ROLES",
                newName: "USERGROUPROLES");

            migrationBuilder.RenameTable(
                name: "USER_GROUP_RESTRICTIONS",
                newName: "USERGROUPRESTRICTIONS");

            migrationBuilder.RenameTable(
                name: "THEME_APPLY_LOGS",
                newName: "THEMEAPPLYLOGS");

            migrationBuilder.RenameTable(
                name: "TENANT_THEME_FAVORITES",
                newName: "TENANTTHEMEFAVORITES");

            migrationBuilder.RenameTable(
                name: "TENANT_SETTINGS",
                newName: "TENANTSETTINGS");

            migrationBuilder.RenameTable(
                name: "TENANT_PERMISSIONS",
                newName: "TENANTPERMISSIONS");

            migrationBuilder.RenameTable(
                name: "TENANT_MENU_OVERRIDES",
                newName: "TENANTMENUOVERRIDES");

            migrationBuilder.RenameTable(
                name: "TENANT_MEMBERSHIPS",
                newName: "TENANTMEMBERSHIPS");

            migrationBuilder.RenameTable(
                name: "TENANT_DOMAIN",
                newName: "TENANTDOMAINS");

            migrationBuilder.RenameTable(
                name: "SYSTEM_SETTINGS",
                newName: "SYSTEMSETTINGS");

            migrationBuilder.RenameTable(
                name: "SIGNUP_SESSIONS",
                newName: "SIGNUPSESSIONS");

            migrationBuilder.RenameTable(
                name: "SETTINGS_AUDIT_LOGS",
                newName: "SETTINGSAUDITLOGS");

            migrationBuilder.RenameTable(
                name: "SCOPE_GRANTS",
                newName: "SCOPEGRANTS");

            migrationBuilder.RenameTable(
                name: "ROLE_PERMISSIONS",
                newName: "ROLEPERMISSIONS");

            migrationBuilder.RenameTable(
                name: "ROLE_MENU_ITEMS",
                newName: "ROLEMENUITEMS");

            migrationBuilder.RenameTable(
                name: "REFRESH_TOKENS",
                newName: "REFRESHTOKENS");

            migrationBuilder.RenameTable(
                name: "QR_LOGIN_SESSIONS",
                newName: "QRLOGINSESSIONS");

            migrationBuilder.RenameTable(
                name: "OUTBOX_MESSAGES",
                newName: "OUTBOXMESSAGES");

            migrationBuilder.RenameTable(
                name: "OTP_CODES",
                newName: "OTPCODES");

            migrationBuilder.RenameTable(
                name: "O_AUTH_APPLICATIONS",
                newName: "OAUTHAPPLICATIONS");

            migrationBuilder.RenameTable(
                name: "NOTIFICATION_PREFERENCES",
                newName: "NOTIFICATIONPREFERENCES");

            migrationBuilder.RenameTable(
                name: "MENU_ITEMS",
                newName: "MENUITEMS");

            migrationBuilder.RenameTable(
                name: "LOGIN_THEMES",
                newName: "LOGINTHEMES");

            migrationBuilder.RenameTable(
                name: "LOGIN_THEME_PURCHASES",
                newName: "LOGINTHEMEPURCHASES");

            migrationBuilder.RenameTable(
                name: "INBOX_MESSAGES",
                newName: "INBOXMESSAGES");

            migrationBuilder.RenameTable(
                name: "IDENTITY_PROVIDERS",
                newName: "IDENTITYPROVIDERS");

            migrationBuilder.RenameTable(
                name: "EXTERNAL_LOGINS",
                newName: "EXTERNALLOGINS");

            migrationBuilder.RenameTable(
                name: "DEVICE_REGISTRATIONS",
                newName: "DEVICEREGISTRATIONS");

            migrationBuilder.RenameTable(
                name: "DASHBOARD_PRESETS",
                newName: "DASHBOARDPRESETS");

            migrationBuilder.RenameTable(
                name: "AUDIT_LOGS",
                newName: "AUDITLOGS");

            migrationBuilder.RenameTable(
                name: "ADMIN_WORKSPACE_PINS",
                newName: "ADMINWORKSPACEPINS");

            migrationBuilder.RenameTable(
                name: "ADMIN_USER_GROUPS",
                newName: "ADMINUSERGROUPS");

            migrationBuilder.RenameTable(
                name: "ADMIN_ROLES",
                newName: "ADMINROLES");

            migrationBuilder.RenameTable(
                name: "ADMIN_PASSKEYS",
                newName: "ADMINPASSKEYS");

            migrationBuilder.RenameColumn(
                name: "SORT_ORDER",
                table: "WORKSPACES",
                newName: "SORTORDER");

            migrationBuilder.RenameColumn(
                name: "REQUIRED_PERMISSION",
                table: "WORKSPACES",
                newName: "REQUIREDPERMISSION");

            migrationBuilder.RenameColumn(
                name: "PLATFORM_HOME_ROUTE",
                table: "WORKSPACES",
                newName: "PLATFORMHOMEROUTE");

            migrationBuilder.RenameColumn(
                name: "NAME_EN",
                table: "WORKSPACES",
                newName: "NAMEEN");

            migrationBuilder.RenameColumn(
                name: "NAME_AR",
                table: "WORKSPACES",
                newName: "NAMEAR");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "WORKSPACES",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "WORKSPACES",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_SYSTEM",
                table: "WORKSPACES",
                newName: "ISSYSTEM");

            migrationBuilder.RenameColumn(
                name: "IS_ENABLED",
                table: "WORKSPACES",
                newName: "ISENABLED");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "WORKSPACES",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "WORKSPACES",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "HOME_ROUTE",
                table: "WORKSPACES",
                newName: "HOMEROUTE");

            migrationBuilder.RenameColumn(
                name: "FEATURE_FLAG",
                table: "WORKSPACES",
                newName: "FEATUREFLAG");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "WORKSPACES",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "WORKSPACES",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "WORKSPACES",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "WORKSPACES",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "CONTEXT_SCOPE",
                table: "WORKSPACES",
                newName: "CONTEXTSCOPE");

            migrationBuilder.RenameColumn(
                name: "COLOR_HUE",
                table: "WORKSPACES",
                newName: "COLORHUE");

            migrationBuilder.RenameColumn(
                name: "COLOR_CHROMA",
                table: "WORKSPACES",
                newName: "COLORCHROMA");

            migrationBuilder.RenameIndex(
                name: "IX_WORKSPACES_SORT_ORDER",
                table: "WORKSPACES",
                newName: "IX_WORKSPACES_SORTORDER");

            migrationBuilder.RenameIndex(
                name: "IX_WORKSPACES_IS_ENABLED",
                table: "WORKSPACES",
                newName: "IX_WORKSPACES_ISENABLED");

            migrationBuilder.RenameIndex(
                name: "IX_WORKSPACES_IS_DELETED",
                table: "WORKSPACES",
                newName: "IX_WORKSPACES_ISDELETED");

            migrationBuilder.RenameColumn(
                name: "TWO_FACTOR_SECRET",
                table: "USERS",
                newName: "TWOFACTORSECRET");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                table: "USERS",
                newName: "TENANTID");

            migrationBuilder.RenameColumn(
                name: "PHONE_NUMBER",
                table: "USERS",
                newName: "PHONENUMBER");

            migrationBuilder.RenameColumn(
                name: "PASSWORD_HASH",
                table: "USERS",
                newName: "PASSWORDHASH");

            migrationBuilder.RenameColumn(
                name: "NATIONAL_ID",
                table: "USERS",
                newName: "NATIONALID");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "USERS",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "USERS",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "MIDDLE_NAME",
                table: "USERS",
                newName: "MIDDLENAME");

            migrationBuilder.RenameColumn(
                name: "LOCKOUT_END",
                table: "USERS",
                newName: "LOCKOUTEND");

            migrationBuilder.RenameColumn(
                name: "LAST_TWO_FACTOR_CODE_USED_AT",
                table: "USERS",
                newName: "LASTTWOFACTORCODEUSEDAT");

            migrationBuilder.RenameColumn(
                name: "LAST_TWO_FACTOR_CODE_USED",
                table: "USERS",
                newName: "LASTTWOFACTORCODEUSED");

            migrationBuilder.RenameColumn(
                name: "LAST_NAME",
                table: "USERS",
                newName: "LASTNAME");

            migrationBuilder.RenameColumn(
                name: "LAST_LOGIN_AT",
                table: "USERS",
                newName: "LASTLOGINAT");

            migrationBuilder.RenameColumn(
                name: "IS_TWO_FACTOR_ENABLED",
                table: "USERS",
                newName: "ISTWOFACTORENABLED");

            migrationBuilder.RenameColumn(
                name: "IS_PROCESSING_RESTRICTED",
                table: "USERS",
                newName: "ISPROCESSINGRESTRICTED");

            migrationBuilder.RenameColumn(
                name: "IS_PHONE_VERIFIED",
                table: "USERS",
                newName: "ISPHONEVERIFIED");

            migrationBuilder.RenameColumn(
                name: "IS_EMAIL_VERIFIED",
                table: "USERS",
                newName: "ISEMAILVERIFIED");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "USERS",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "USERS",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "IMAGE_PATH",
                table: "USERS",
                newName: "IMAGEPATH");

            migrationBuilder.RenameColumn(
                name: "FIRST_NAME",
                table: "USERS",
                newName: "FIRSTNAME");

            migrationBuilder.RenameColumn(
                name: "FAILED_LOGIN_ATTEMPTS",
                table: "USERS",
                newName: "FAILEDLOGINATTEMPTS");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "USERS",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "USERS",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "USERS",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "USERS",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "BIRTH_DATE",
                table: "USERS",
                newName: "BIRTHDATE");

            migrationBuilder.RenameColumn(
                name: "BACKUP_CODES_JSON",
                table: "USERS",
                newName: "BACKUPCODESJSON");

            migrationBuilder.RenameIndex(
                name: "IX_USERS_TENANT_ID_IS_ACTIVE_IS_DELETED",
                table: "USERS",
                newName: "IX_USERS_TENANTID_ISACTIVE_ISDELETED");

            migrationBuilder.RenameIndex(
                name: "IX_USERS_TENANT_ID",
                table: "USERS",
                newName: "IX_USERS_TENANTID");

            migrationBuilder.RenameIndex(
                name: "IX_USERS_PHONE_NUMBER",
                table: "USERS",
                newName: "IX_USERS_PHONENUMBER");

            migrationBuilder.RenameIndex(
                name: "IX_USERS_IS_DELETED",
                table: "USERS",
                newName: "IX_USERS_ISDELETED");

            migrationBuilder.RenameColumn(
                name: "SUSPENSION_TYPE",
                table: "TENANTS",
                newName: "SUSPENSIONTYPE");

            migrationBuilder.RenameColumn(
                name: "SUSPENSION_REASON",
                table: "TENANTS",
                newName: "SUSPENSIONREASON");

            migrationBuilder.RenameColumn(
                name: "PARENT_TENANT_ID",
                table: "TENANTS",
                newName: "PARENTTENANTID");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "TENANTS",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "TENANTS",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_SUSPENDED",
                table: "TENANTS",
                newName: "ISSUSPENDED");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "TENANTS",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "TENANTS",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "HIERARCHY_PATH",
                table: "TENANTS",
                newName: "HIERARCHYPATH");

            migrationBuilder.RenameColumn(
                name: "HIERARCHY_LEVEL",
                table: "TENANTS",
                newName: "HIERARCHYLEVEL");

            migrationBuilder.RenameColumn(
                name: "EDITION_NAME",
                table: "TENANTS",
                newName: "EDITIONNAME");

            migrationBuilder.RenameColumn(
                name: "EDITION_END_DATE",
                table: "TENANTS",
                newName: "EDITIONENDDATE");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "TENANTS",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "TENANTS",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "TENANTS",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "TENANTS",
                newName: "CREATEDAT");

            migrationBuilder.RenameIndex(
                name: "IX_TENANTS_PARENT_TENANT_ID",
                table: "TENANTS",
                newName: "IX_TENANTS_PARENTTENANTID");

            migrationBuilder.RenameIndex(
                name: "IX_TENANTS_IS_DELETED_PARENT_TENANT_ID",
                table: "TENANTS",
                newName: "IX_TENANTS_ISDELETED_PARENTTENANTID");

            migrationBuilder.RenameIndex(
                name: "IX_TENANTS_IS_DELETED_HIERARCHY_PATH",
                table: "TENANTS",
                newName: "IX_TENANTS_ISDELETED_HIERARCHYPATH");

            migrationBuilder.RenameIndex(
                name: "IX_TENANTS_IS_DELETED",
                table: "TENANTS",
                newName: "IX_TENANTS_ISDELETED");

            migrationBuilder.RenameIndex(
                name: "IX_TENANTS_HIERARCHY_PATH",
                table: "TENANTS",
                newName: "IX_TENANTS_HIERARCHYPATH");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                table: "ROLES",
                newName: "TENANTID");

            migrationBuilder.RenameColumn(
                name: "NAME_EN",
                table: "ROLES",
                newName: "NAMEEN");

            migrationBuilder.RenameColumn(
                name: "NAME_AR",
                table: "ROLES",
                newName: "NAMEAR");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "ROLES",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "ROLES",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_TENANT_SUPER_ADMIN",
                table: "ROLES",
                newName: "ISTENANTSUPERADMIN");

            migrationBuilder.RenameColumn(
                name: "IS_SYSTEM",
                table: "ROLES",
                newName: "ISSYSTEM");

            migrationBuilder.RenameColumn(
                name: "IS_PERMISSION_LOCKED",
                table: "ROLES",
                newName: "ISPERMISSIONLOCKED");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "ROLES",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_DELETABLE",
                table: "ROLES",
                newName: "ISDELETABLE");

            migrationBuilder.RenameColumn(
                name: "IS_DEFAULT_ROLE",
                table: "ROLES",
                newName: "ISDEFAULTROLE");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "ROLES",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "DESCRIPTION_EN",
                table: "ROLES",
                newName: "DESCRIPTIONEN");

            migrationBuilder.RenameColumn(
                name: "DESCRIPTION_AR",
                table: "ROLES",
                newName: "DESCRIPTIONAR");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "ROLES",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "ROLES",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "ROLES",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "ROLES",
                newName: "CREATEDAT");

            migrationBuilder.RenameIndex(
                name: "IX_ROLES_TENANT_ID_IS_DELETED",
                table: "ROLES",
                newName: "IX_ROLES_TENANTID_ISDELETED");

            migrationBuilder.RenameIndex(
                name: "IX_ROLES_TENANT_ID",
                table: "ROLES",
                newName: "IX_ROLES_TENANTID");

            migrationBuilder.RenameIndex(
                name: "IX_ROLES_IS_DELETED",
                table: "ROLES",
                newName: "IX_ROLES_ISDELETED");

            migrationBuilder.RenameColumn(
                name: "REQUIRED_MODULE",
                table: "PERMISSIONS",
                newName: "REQUIREDMODULE");

            migrationBuilder.RenameColumn(
                name: "REQUIRED_FEATURE",
                table: "PERMISSIONS",
                newName: "REQUIREDFEATURE");

            migrationBuilder.RenameColumn(
                name: "NAME_EN",
                table: "PERMISSIONS",
                newName: "NAMEEN");

            migrationBuilder.RenameColumn(
                name: "NAME_AR",
                table: "PERMISSIONS",
                newName: "NAMEAR");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "PERMISSIONS",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "PERMISSIONS",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_SYSTEM",
                table: "PERMISSIONS",
                newName: "ISSYSTEM");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "PERMISSIONS",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "PERMISSIONS",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "DISPLAY_ORDER",
                table: "PERMISSIONS",
                newName: "DISPLAYORDER");

            migrationBuilder.RenameColumn(
                name: "DESCRIPTION_EN",
                table: "PERMISSIONS",
                newName: "DESCRIPTIONEN");

            migrationBuilder.RenameColumn(
                name: "DESCRIPTION_AR",
                table: "PERMISSIONS",
                newName: "DESCRIPTIONAR");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "PERMISSIONS",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "PERMISSIONS",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "DEFAULT_SCOPE",
                table: "PERMISSIONS",
                newName: "DEFAULTSCOPE");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "PERMISSIONS",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "PERMISSIONS",
                newName: "CREATEDAT");

            migrationBuilder.RenameIndex(
                name: "IX_PERMISSIONS_REQUIRED_MODULE",
                table: "PERMISSIONS",
                newName: "IX_PERMISSIONS_REQUIREDMODULE");

            migrationBuilder.RenameIndex(
                name: "IX_PERMISSIONS_REQUIRED_FEATURE",
                table: "PERMISSIONS",
                newName: "IX_PERMISSIONS_REQUIREDFEATURE");

            migrationBuilder.RenameColumn(
                name: "USERNAME_LAST_CHANGED",
                table: "ADMINS",
                newName: "USERNAMELASTCHANGED");

            migrationBuilder.RenameColumn(
                name: "TWO_FACTOR_SECRET",
                table: "ADMINS",
                newName: "TWOFACTORSECRET");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                table: "ADMINS",
                newName: "TENANTID");

            migrationBuilder.RenameColumn(
                name: "PROFILE_IMAGE_URL",
                table: "ADMINS",
                newName: "PROFILEIMAGEURL");

            migrationBuilder.RenameColumn(
                name: "PHONE_NUMBER",
                table: "ADMINS",
                newName: "PHONENUMBER");

            migrationBuilder.RenameColumn(
                name: "PASSWORD_LAST_CHANGED",
                table: "ADMINS",
                newName: "PASSWORDLASTCHANGED");

            migrationBuilder.RenameColumn(
                name: "PASSWORD_HASH",
                table: "ADMINS",
                newName: "PASSWORDHASH");

            migrationBuilder.RenameColumn(
                name: "MUST_CHANGE_PASSWORD",
                table: "ADMINS",
                newName: "MUSTCHANGEPASSWORD");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "ADMINS",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "ADMINS",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "MAGIC_LINK_TOKEN_HASH",
                table: "ADMINS",
                newName: "MAGICLINKTOKENHASH");

            migrationBuilder.RenameColumn(
                name: "MAGIC_LINK_TOKEN_EXPIRY",
                table: "ADMINS",
                newName: "MAGICLINKTOKENEXPIRY");

            migrationBuilder.RenameColumn(
                name: "LOCKOUT_END",
                table: "ADMINS",
                newName: "LOCKOUTEND");

            migrationBuilder.RenameColumn(
                name: "LAST_TWO_FACTOR_CODE_USED_AT",
                table: "ADMINS",
                newName: "LASTTWOFACTORCODEUSEDAT");

            migrationBuilder.RenameColumn(
                name: "LAST_TWO_FACTOR_CODE_USED",
                table: "ADMINS",
                newName: "LASTTWOFACTORCODEUSED");

            migrationBuilder.RenameColumn(
                name: "LAST_NAME",
                table: "ADMINS",
                newName: "LASTNAME");

            migrationBuilder.RenameColumn(
                name: "LAST_LOGIN_AT",
                table: "ADMINS",
                newName: "LASTLOGINAT");

            migrationBuilder.RenameColumn(
                name: "IS_TWO_FACTOR_ENABLED",
                table: "ADMINS",
                newName: "ISTWOFACTORENABLED");

            migrationBuilder.RenameColumn(
                name: "IS_SUPER_ADMIN",
                table: "ADMINS",
                newName: "ISSUPERADMIN");

            migrationBuilder.RenameColumn(
                name: "IS_PROTECTED",
                table: "ADMINS",
                newName: "ISPROTECTED");

            migrationBuilder.RenameColumn(
                name: "IS_PROCESSING_RESTRICTED",
                table: "ADMINS",
                newName: "ISPROCESSINGRESTRICTED");

            migrationBuilder.RenameColumn(
                name: "IS_LAST_SUPER_ADMIN_IN_TENANT",
                table: "ADMINS",
                newName: "ISLASTSUPERADMININTENANT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "ADMINS",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "ADMINS",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "IS_ACCOUNT_ACTIVATED",
                table: "ADMINS",
                newName: "ISACCOUNTACTIVATED");

            migrationBuilder.RenameColumn(
                name: "FIRST_NAME",
                table: "ADMINS",
                newName: "FIRSTNAME");

            migrationBuilder.RenameColumn(
                name: "FAILED_LOGIN_ATTEMPTS",
                table: "ADMINS",
                newName: "FAILEDLOGINATTEMPTS");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "ADMINS",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "ADMINS",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "DEACTIVATION_REASON",
                table: "ADMINS",
                newName: "DEACTIVATIONREASON");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "ADMINS",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "ADMINS",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "BACKUP_CODES_JSON",
                table: "ADMINS",
                newName: "BACKUPCODESJSON");

            migrationBuilder.RenameColumn(
                name: "ADMIN_SETTINGS_JSON",
                table: "ADMINS",
                newName: "ADMINSETTINGSJSON");

            migrationBuilder.RenameColumn(
                name: "ACCOUNT_SETUP_TOKEN_HASH",
                table: "ADMINS",
                newName: "ACCOUNTSETUPTOKENHASH");

            migrationBuilder.RenameColumn(
                name: "ACCOUNT_SETUP_TOKEN_EXPIRY",
                table: "ADMINS",
                newName: "ACCOUNTSETUPTOKENEXPIRY");

            migrationBuilder.RenameIndex(
                name: "IX_ADMINS_TENANT_ID_IS_ACTIVE_IS_DELETED",
                table: "ADMINS",
                newName: "IX_ADMINS_TENANTID_ISACTIVE_ISDELETED");

            migrationBuilder.RenameIndex(
                name: "IX_ADMINS_TENANT_ID",
                table: "ADMINS",
                newName: "IX_ADMINS_TENANTID");

            migrationBuilder.RenameIndex(
                name: "IX_ADMINS_MAGIC_LINK_TOKEN_HASH",
                table: "ADMINS",
                newName: "IX_ADMINS_MAGICLINKTOKENHASH");

            migrationBuilder.RenameIndex(
                name: "IX_ADMINS_IS_DELETED",
                table: "ADMINS",
                newName: "IX_ADMINS_ISDELETED");

            migrationBuilder.RenameIndex(
                name: "IX_ADMINS_IS_ACTIVE",
                table: "ADMINS",
                newName: "IX_ADMINS_ISACTIVE");

            migrationBuilder.RenameIndex(
                name: "IX_ADMINS_ACCOUNT_SETUP_TOKEN_HASH",
                table: "ADMINS",
                newName: "IX_ADMINS_ACCOUNTSETUPTOKENHASH");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "WEBAUTHNCHALLENGES",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "WEBAUTHNCHALLENGES",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_USED",
                table: "WEBAUTHNCHALLENGES",
                newName: "ISUSED");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "WEBAUTHNCHALLENGES",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "WEBAUTHNCHALLENGES",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "EXPIRES_AT",
                table: "WEBAUTHNCHALLENGES",
                newName: "EXPIRESAT");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "WEBAUTHNCHALLENGES",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "WEBAUTHNCHALLENGES",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "WEBAUTHNCHALLENGES",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "WEBAUTHNCHALLENGES",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "CEREMONY_TYPE",
                table: "WEBAUTHNCHALLENGES",
                newName: "CEREMONYTYPE");

            migrationBuilder.RenameColumn(
                name: "ADMIN_ID",
                table: "WEBAUTHNCHALLENGES",
                newName: "ADMINID");

            migrationBuilder.RenameIndex(
                name: "IX_WEB_AUTHN_CHALLENGES_EXPIRES_AT",
                table: "WEBAUTHNCHALLENGES",
                newName: "IX_WEBAUTHNCHALLENGES_EXPIRESAT");

            migrationBuilder.RenameIndex(
                name: "IX_WEB_AUTHN_CHALLENGES_ADMIN_ID_CEREMONY_TYPE",
                table: "WEBAUTHNCHALLENGES",
                newName: "IX_WEBAUTHNCHALLENGES_ADMINID_CEREMONYTYPE");

            migrationBuilder.RenameColumn(
                name: "USER_ID",
                table: "USERNOTIFICATIONS",
                newName: "USERID");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                table: "USERNOTIFICATIONS",
                newName: "TENANTID");

            migrationBuilder.RenameColumn(
                name: "READ_AT",
                table: "USERNOTIFICATIONS",
                newName: "READAT");

            migrationBuilder.RenameColumn(
                name: "METADATA_JSON",
                table: "USERNOTIFICATIONS",
                newName: "METADATAJSON");

            migrationBuilder.RenameColumn(
                name: "IS_READ",
                table: "USERNOTIFICATIONS",
                newName: "ISREAD");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "USERNOTIFICATIONS",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "ACTION_URL",
                table: "USERNOTIFICATIONS",
                newName: "ACTIONURL");

            migrationBuilder.RenameIndex(
                name: "IX_USER_NOTIFICATIONS_USER_ID_IS_READ_CREATED_AT",
                table: "USERNOTIFICATIONS",
                newName: "IX_USERNOTIFICATIONS_USERID_ISREAD_CREATEDAT");

            migrationBuilder.RenameIndex(
                name: "IX_USER_NOTIFICATIONS_CREATED_AT",
                table: "USERNOTIFICATIONS",
                newName: "IX_USERNOTIFICATIONS_CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                table: "USERGROUPS",
                newName: "TENANTID");

            migrationBuilder.RenameColumn(
                name: "NAME_EN",
                table: "USERGROUPS",
                newName: "NAMEEN");

            migrationBuilder.RenameColumn(
                name: "NAME_AR",
                table: "USERGROUPS",
                newName: "NAMEAR");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "USERGROUPS",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "USERGROUPS",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "USERGROUPS",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "USERGROUPS",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "DESCRIPTION_EN",
                table: "USERGROUPS",
                newName: "DESCRIPTIONEN");

            migrationBuilder.RenameColumn(
                name: "DESCRIPTION_AR",
                table: "USERGROUPS",
                newName: "DESCRIPTIONAR");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "USERGROUPS",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "USERGROUPS",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "USERGROUPS",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "USERGROUPS",
                newName: "CREATEDAT");

            migrationBuilder.RenameIndex(
                name: "IX_USER_GROUPS_TENANT_ID",
                table: "USERGROUPS",
                newName: "IX_USERGROUPS_TENANTID");

            migrationBuilder.RenameIndex(
                name: "IX_USER_GROUPS_IS_DELETED",
                table: "USERGROUPS",
                newName: "IX_USERGROUPS_ISDELETED");

            migrationBuilder.RenameIndex(
                name: "IX_USER_GROUPS_IS_ACTIVE",
                table: "USERGROUPS",
                newName: "IX_USERGROUPS_ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "USER_GROUP_ID",
                table: "USERGROUPROLES",
                newName: "USERGROUPID");

            migrationBuilder.RenameColumn(
                name: "ROLE_ID",
                table: "USERGROUPROLES",
                newName: "ROLEID");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "USERGROUPROLES",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "USERGROUPROLES",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "USERGROUPROLES",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "USERGROUPROLES",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "USERGROUPROLES",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "USERGROUPROLES",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "USERGROUPROLES",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "USERGROUPROLES",
                newName: "CREATEDAT");

            migrationBuilder.RenameIndex(
                name: "IX_USER_GROUP_ROLES_USER_GROUP_ID_ROLE_ID",
                table: "USERGROUPROLES",
                newName: "IX_USERGROUPROLES_USERGROUPID_ROLEID");

            migrationBuilder.RenameIndex(
                name: "IX_USER_GROUP_ROLES_USER_GROUP_ID",
                table: "USERGROUPROLES",
                newName: "IX_USERGROUPROLES_USERGROUPID");

            migrationBuilder.RenameIndex(
                name: "IX_USER_GROUP_ROLES_ROLE_ID",
                table: "USERGROUPROLES",
                newName: "IX_USERGROUPROLES_ROLEID");

            migrationBuilder.RenameIndex(
                name: "IX_USER_GROUP_ROLES_IS_DELETED",
                table: "USERGROUPROLES",
                newName: "IX_USERGROUPROLES_ISDELETED");

            migrationBuilder.RenameColumn(
                name: "USER_GROUP_ID",
                table: "USERGROUPRESTRICTIONS",
                newName: "USERGROUPID");

            migrationBuilder.RenameColumn(
                name: "RESTRICTED_FIELDS_JSON",
                table: "USERGROUPRESTRICTIONS",
                newName: "RESTRICTEDFIELDSJSON");

            migrationBuilder.RenameColumn(
                name: "PERMISSION_CODE",
                table: "USERGROUPRESTRICTIONS",
                newName: "PERMISSIONCODE");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "USERGROUPRESTRICTIONS",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "USERGROUPRESTRICTIONS",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "USERGROUPRESTRICTIONS",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "USERGROUPRESTRICTIONS",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "USERGROUPRESTRICTIONS",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "USERGROUPRESTRICTIONS",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "USERGROUPRESTRICTIONS",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "USERGROUPRESTRICTIONS",
                newName: "CREATEDAT");

            migrationBuilder.RenameIndex(
                name: "IX_USER_GROUP_RESTRICTIONS_USER_GROUP_ID",
                table: "USERGROUPRESTRICTIONS",
                newName: "IX_USERGROUPRESTRICTIONS_USERGROUPID");

            migrationBuilder.RenameIndex(
                name: "IX_USER_GROUP_RESTRICTIONS_IS_DELETED",
                table: "USERGROUPRESTRICTIONS",
                newName: "IX_USERGROUPRESTRICTIONS_ISDELETED");

            migrationBuilder.RenameColumn(
                name: "WAS_PUBLISHED",
                table: "THEMEAPPLYLOGS",
                newName: "WASPUBLISHED");

            migrationBuilder.RenameColumn(
                name: "THEME_SLUG",
                table: "THEMEAPPLYLOGS",
                newName: "THEMESLUG");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                table: "THEMEAPPLYLOGS",
                newName: "TENANTID");

            migrationBuilder.RenameColumn(
                name: "PREVIOUS_THEME_SLUG",
                table: "THEMEAPPLYLOGS",
                newName: "PREVIOUSTHEMESLUG");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "THEMEAPPLYLOGS",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "THEMEAPPLYLOGS",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "MERGE_MODE",
                table: "THEMEAPPLYLOGS",
                newName: "MERGEMODE");

            migrationBuilder.RenameColumn(
                name: "LOGIN_THEME_ID",
                table: "THEMEAPPLYLOGS",
                newName: "LOGINTHEMEID");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "THEMEAPPLYLOGS",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "THEMEAPPLYLOGS",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "THEMEAPPLYLOGS",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "THEMEAPPLYLOGS",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "THEMEAPPLYLOGS",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "THEMEAPPLYLOGS",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "APPLIED_AT",
                table: "THEMEAPPLYLOGS",
                newName: "APPLIEDAT");

            migrationBuilder.RenameColumn(
                name: "ADMIN_ID",
                table: "THEMEAPPLYLOGS",
                newName: "ADMINID");

            migrationBuilder.RenameIndex(
                name: "IX_THEME_APPLY_LOGS_THEME_SLUG",
                table: "THEMEAPPLYLOGS",
                newName: "IX_THEMEAPPLYLOGS_THEMESLUG");

            migrationBuilder.RenameIndex(
                name: "IX_THEME_APPLY_LOGS_TENANT_ID_APPLIED_AT",
                table: "THEMEAPPLYLOGS",
                newName: "IX_THEMEAPPLYLOGS_TENANTID_APPLIEDAT");

            migrationBuilder.RenameIndex(
                name: "IX_THEME_APPLY_LOGS_TENANT_ID",
                table: "THEMEAPPLYLOGS",
                newName: "IX_THEMEAPPLYLOGS_TENANTID");

            migrationBuilder.RenameIndex(
                name: "IX_THEME_APPLY_LOGS_LOGIN_THEME_ID",
                table: "THEMEAPPLYLOGS",
                newName: "IX_THEMEAPPLYLOGS_LOGINTHEMEID");

            migrationBuilder.RenameIndex(
                name: "IX_THEME_APPLY_LOGS_ADMIN_ID",
                table: "THEMEAPPLYLOGS",
                newName: "IX_THEMEAPPLYLOGS_ADMINID");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                table: "TENANTTHEMEFAVORITES",
                newName: "TENANTID");

            migrationBuilder.RenameColumn(
                name: "LOGIN_THEME_ID",
                table: "TENANTTHEMEFAVORITES",
                newName: "LOGINTHEMEID");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "TENANTTHEMEFAVORITES",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "TENANTTHEMEFAVORITES",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "FAVORITED_AT",
                table: "TENANTTHEMEFAVORITES",
                newName: "FAVORITEDAT");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "TENANTTHEMEFAVORITES",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "TENANTTHEMEFAVORITES",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "ADMIN_ID",
                table: "TENANTTHEMEFAVORITES",
                newName: "ADMINID");

            migrationBuilder.RenameIndex(
                name: "IX_TENANT_THEME_FAVORITES_TENANT_ID",
                table: "TENANTTHEMEFAVORITES",
                newName: "IX_TENANTTHEMEFAVORITES_TENANTID");

            migrationBuilder.RenameIndex(
                name: "IX_TENANT_THEME_FAVORITES_LOGIN_THEME_ID",
                table: "TENANTTHEMEFAVORITES",
                newName: "IX_TENANTTHEMEFAVORITES_LOGINTHEMEID");

            migrationBuilder.RenameIndex(
                name: "IX_TENANT_THEME_FAVORITES_ADMIN_ID_LOGIN_THEME_ID",
                table: "TENANTTHEMEFAVORITES",
                newName: "IX_TENANTTHEMEFAVORITES_ADMINID_LOGINTHEMEID");

            migrationBuilder.RenameIndex(
                name: "IX_TENANT_THEME_FAVORITES_ADMIN_ID",
                table: "TENANTTHEMEFAVORITES",
                newName: "IX_TENANTTHEMEFAVORITES_ADMINID");

            migrationBuilder.RenameColumn(
                name: "TERMS_OF_SERVICE_URL",
                table: "TENANTSETTINGS",
                newName: "TERMSOFSERVICEURL");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                table: "TENANTSETTINGS",
                newName: "TENANTID");

            migrationBuilder.RenameColumn(
                name: "SLOT_CONFIG_JSON",
                table: "TENANTSETTINGS",
                newName: "SLOTCONFIGJSON");

            migrationBuilder.RenameColumn(
                name: "SETTINGS_VERSION",
                table: "TENANTSETTINGS",
                newName: "SETTINGSVERSION");

            migrationBuilder.RenameColumn(
                name: "SECONDARY_COLOR",
                table: "TENANTSETTINGS",
                newName: "SECONDARYCOLOR");

            migrationBuilder.RenameColumn(
                name: "REQUIRE2_F_A",
                table: "TENANTSETTINGS",
                newName: "REQUIRE2FA");

            migrationBuilder.RenameColumn(
                name: "PRIVACY_POLICY_URL",
                table: "TENANTSETTINGS",
                newName: "PRIVACYPOLICYURL");

            migrationBuilder.RenameColumn(
                name: "PRIMARY_COLOR",
                table: "TENANTSETTINGS",
                newName: "PRIMARYCOLOR");

            migrationBuilder.RenameColumn(
                name: "PASSWORD_REQUIRE_UPPERCASE",
                table: "TENANTSETTINGS",
                newName: "PASSWORDREQUIREUPPERCASE");

            migrationBuilder.RenameColumn(
                name: "PASSWORD_REQUIRE_SPECIAL",
                table: "TENANTSETTINGS",
                newName: "PASSWORDREQUIRESPECIAL");

            migrationBuilder.RenameColumn(
                name: "PASSWORD_REQUIRE_NUMBER",
                table: "TENANTSETTINGS",
                newName: "PASSWORDREQUIRENUMBER");

            migrationBuilder.RenameColumn(
                name: "PASSWORD_MIN_LENGTH",
                table: "TENANTSETTINGS",
                newName: "PASSWORDMINLENGTH");

            migrationBuilder.RenameColumn(
                name: "PASSWORD_EXPIRY_DAYS",
                table: "TENANTSETTINGS",
                newName: "PASSWORDEXPIRYDAYS");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "TENANTSETTINGS",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "TENANTSETTINGS",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "MAX_SUB_TENANTS",
                table: "TENANTSETTINGS",
                newName: "MAXSUBTENANTS");

            migrationBuilder.RenameColumn(
                name: "MAX_ROLES",
                table: "TENANTSETTINGS",
                newName: "MAXROLES");

            migrationBuilder.RenameColumn(
                name: "MAX_ADMINS",
                table: "TENANTSETTINGS",
                newName: "MAXADMINS");

            migrationBuilder.RenameColumn(
                name: "LOGO_URL",
                table: "TENANTSETTINGS",
                newName: "LOGOURL");

            migrationBuilder.RenameColumn(
                name: "LOGIN_TEXT_OVERRIDES_JSON",
                table: "TENANTSETTINGS",
                newName: "LOGINTEXTOVERRIDESJSON");

            migrationBuilder.RenameColumn(
                name: "LOGIN_SUBTITLE",
                table: "TENANTSETTINGS",
                newName: "LOGINSUBTITLE");

            migrationBuilder.RenameColumn(
                name: "LOGIN_LOCKOUT_THRESHOLD",
                table: "TENANTSETTINGS",
                newName: "LOGINLOCKOUTTHRESHOLD");

            migrationBuilder.RenameColumn(
                name: "LOGIN_LOCKOUT_MINUTES",
                table: "TENANTSETTINGS",
                newName: "LOGINLOCKOUTMINUTES");

            migrationBuilder.RenameColumn(
                name: "LOGIN_HEADLINE",
                table: "TENANTSETTINGS",
                newName: "LOGINHEADLINE");

            migrationBuilder.RenameColumn(
                name: "LOGIN_BRANDING_JSON",
                table: "TENANTSETTINGS",
                newName: "LOGINBRANDINGJSON");

            migrationBuilder.RenameColumn(
                name: "IS_SAFE_MODE",
                table: "TENANTSETTINGS",
                newName: "ISSAFEMODE");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "TENANTSETTINGS",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "TENANTSETTINGS",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "IDENTITY_PROVIDER_MODE",
                table: "TENANTSETTINGS",
                newName: "IDENTITYPROVIDERMODE");

            migrationBuilder.RenameColumn(
                name: "FAVICON_URL",
                table: "TENANTSETTINGS",
                newName: "FAVICONURL");

            migrationBuilder.RenameColumn(
                name: "DRAFT_DASHBOARD_THEME_JSON",
                table: "TENANTSETTINGS",
                newName: "DRAFTDASHBOARDTHEMEJSON");

            migrationBuilder.RenameColumn(
                name: "DRAFT_BRANDING_JSON",
                table: "TENANTSETTINGS",
                newName: "DRAFTBRANDINGJSON");

            migrationBuilder.RenameColumn(
                name: "DRAFT_AUTH_PAGES_BRANDING_JSON",
                table: "TENANTSETTINGS",
                newName: "DRAFTAUTHPAGESBRANDINGJSON");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "TENANTSETTINGS",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "TENANTSETTINGS",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "DASHBOARD_THEME_JSON",
                table: "TENANTSETTINGS",
                newName: "DASHBOARDTHEMEJSON");

            migrationBuilder.RenameColumn(
                name: "CUSTOM_FEATURES_JSON",
                table: "TENANTSETTINGS",
                newName: "CUSTOMFEATURESJSON");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "TENANTSETTINGS",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "TENANTSETTINGS",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "COMPANY_NAME",
                table: "TENANTSETTINGS",
                newName: "COMPANYNAME");

            migrationBuilder.RenameColumn(
                name: "AUTH_PAGES_BRANDING_JSON",
                table: "TENANTSETTINGS",
                newName: "AUTHPAGESBRANDINGJSON");

            migrationBuilder.RenameColumn(
                name: "AUDIT_RETENTION_DAYS",
                table: "TENANTSETTINGS",
                newName: "AUDITRETENTIONDAYS");

            migrationBuilder.RenameColumn(
                name: "AUDIT_ENABLED",
                table: "TENANTSETTINGS",
                newName: "AUDITENABLED");

            migrationBuilder.RenameColumn(
                name: "ALLOW_ADMIN_THEME_OVERRIDE",
                table: "TENANTSETTINGS",
                newName: "ALLOWADMINTHEMEOVERRIDE");

            migrationBuilder.RenameColumn(
                name: "ALLOWED_LAYOUTS_JSON",
                table: "TENANTSETTINGS",
                newName: "ALLOWEDLAYOUTSJSON");

            migrationBuilder.RenameColumn(
                name: "ALLOWED_ADMIN_SETTINGS_JSON",
                table: "TENANTSETTINGS",
                newName: "ALLOWEDADMINSETTINGSJSON");

            migrationBuilder.RenameIndex(
                name: "IX_TENANT_SETTINGS_TENANT_ID",
                table: "TENANTSETTINGS",
                newName: "IX_TENANTSETTINGS_TENANTID");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                table: "TENANTPERMISSIONS",
                newName: "TENANTID");

            migrationBuilder.RenameColumn(
                name: "PERMISSION_ID",
                table: "TENANTPERMISSIONS",
                newName: "PERMISSIONID");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "TENANTPERMISSIONS",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "TENANTPERMISSIONS",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "TENANTPERMISSIONS",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "TENANTPERMISSIONS",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "TENANTPERMISSIONS",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "TENANTPERMISSIONS",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "TENANTPERMISSIONS",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "TENANTPERMISSIONS",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "ASSIGNED_BY",
                table: "TENANTPERMISSIONS",
                newName: "ASSIGNEDBY");

            migrationBuilder.RenameColumn(
                name: "ASSIGNED_AT",
                table: "TENANTPERMISSIONS",
                newName: "ASSIGNEDAT");

            migrationBuilder.RenameIndex(
                name: "IX_TENANT_PERMISSIONS_TENANT_ID_PERMISSION_ID",
                table: "TENANTPERMISSIONS",
                newName: "IX_TENANTPERMISSIONS_TENANTID_PERMISSIONID");

            migrationBuilder.RenameIndex(
                name: "IX_TENANT_PERMISSIONS_TENANT_ID",
                table: "TENANTPERMISSIONS",
                newName: "IX_TENANTPERMISSIONS_TENANTID");

            migrationBuilder.RenameIndex(
                name: "IX_TENANT_PERMISSIONS_PERMISSION_ID",
                table: "TENANTPERMISSIONS",
                newName: "IX_TENANTPERMISSIONS_PERMISSIONID");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                table: "TENANTMENUOVERRIDES",
                newName: "TENANTID");

            migrationBuilder.RenameColumn(
                name: "PARENT_MENU_ITEM_ID_OVERRIDE",
                table: "TENANTMENUOVERRIDES",
                newName: "PARENTMENUITEMIDOVERRIDE");

            migrationBuilder.RenameColumn(
                name: "ORDER_OVERRIDE",
                table: "TENANTMENUOVERRIDES",
                newName: "ORDEROVERRIDE");

            migrationBuilder.RenameColumn(
                name: "NAME_EN_OVERRIDE",
                table: "TENANTMENUOVERRIDES",
                newName: "NAMEENOVERRIDE");

            migrationBuilder.RenameColumn(
                name: "NAME_AR_OVERRIDE",
                table: "TENANTMENUOVERRIDES",
                newName: "NAMEAROVERRIDE");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "TENANTMENUOVERRIDES",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "TENANTMENUOVERRIDES",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "MENU_ITEM_ID",
                table: "TENANTMENUOVERRIDES",
                newName: "MENUITEMID");

            migrationBuilder.RenameColumn(
                name: "IS_HIDDEN",
                table: "TENANTMENUOVERRIDES",
                newName: "ISHIDDEN");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "TENANTMENUOVERRIDES",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "TENANTMENUOVERRIDES",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "TENANTMENUOVERRIDES",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "TENANTMENUOVERRIDES",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "TENANTMENUOVERRIDES",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "TENANTMENUOVERRIDES",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "ADMIN_ID",
                table: "TENANTMENUOVERRIDES",
                newName: "ADMINID");

            migrationBuilder.RenameIndex(
                name: "IX_TENANT_MENU_OVERRIDES_TENANT_ID",
                table: "TENANTMENUOVERRIDES",
                newName: "IX_TENANTMENUOVERRIDES_TENANTID");

            migrationBuilder.RenameIndex(
                name: "IX_TENANT_MENU_OVERRIDES_SCOPE",
                table: "TENANTMENUOVERRIDES",
                newName: "IX_TENANTMENUOVERRIDES_SCOPE");

            migrationBuilder.RenameIndex(
                name: "IX_TENANT_MENU_OVERRIDES_ADMIN_ID",
                table: "TENANTMENUOVERRIDES",
                newName: "IX_TENANTMENUOVERRIDES_ADMINID");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "TENANTMEMBERSHIPS",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "TENANTMEMBERSHIPS",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "MEMBER_TENANT_ID",
                table: "TENANTMEMBERSHIPS",
                newName: "MEMBERTENANTID");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "TENANTMEMBERSHIPS",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "TENANTMEMBERSHIPS",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "GRANTED_BY_ADMIN_ID",
                table: "TENANTMEMBERSHIPS",
                newName: "GRANTEDBYADMINID");

            migrationBuilder.RenameColumn(
                name: "GRANTED_AT",
                table: "TENANTMEMBERSHIPS",
                newName: "GRANTEDAT");

            migrationBuilder.RenameColumn(
                name: "EXPIRES_AT",
                table: "TENANTMEMBERSHIPS",
                newName: "EXPIRESAT");

            migrationBuilder.RenameColumn(
                name: "EFFECTIVE_ROLE_CODE",
                table: "TENANTMEMBERSHIPS",
                newName: "EFFECTIVEROLECODE");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "TENANTMEMBERSHIPS",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "TENANTMEMBERSHIPS",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "TENANTMEMBERSHIPS",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "TENANTMEMBERSHIPS",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "ADMIN_ID",
                table: "TENANTMEMBERSHIPS",
                newName: "ADMINID");

            migrationBuilder.RenameIndex(
                name: "IX_TENANT_MEMBERSHIPS_MEMBER_TENANT_ID",
                table: "TENANTMEMBERSHIPS",
                newName: "IX_TENANTMEMBERSHIPS_MEMBERTENANTID");

            migrationBuilder.RenameIndex(
                name: "IX_TENANT_MEMBERSHIPS_IS_DELETED",
                table: "TENANTMEMBERSHIPS",
                newName: "IX_TENANTMEMBERSHIPS_ISDELETED");

            migrationBuilder.RenameIndex(
                name: "IX_TENANT_MEMBERSHIPS_EXPIRES_AT",
                table: "TENANTMEMBERSHIPS",
                newName: "IX_TENANTMEMBERSHIPS_EXPIRESAT");

            migrationBuilder.RenameIndex(
                name: "IX_TENANT_MEMBERSHIPS_ADMIN_ID_MEMBER_TENANT_ID",
                table: "TENANTMEMBERSHIPS",
                newName: "IX_TENANTMEMBERSHIPS_ADMINID_MEMBERTENANTID");

            migrationBuilder.RenameIndex(
                name: "IX_TENANT_MEMBERSHIPS_ADMIN_ID",
                table: "TENANTMEMBERSHIPS",
                newName: "IX_TENANTMEMBERSHIPS_ADMINID");

            migrationBuilder.RenameColumn(
                name: "VERIFIED_AT",
                table: "TENANTDOMAINS",
                newName: "VERIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "VERIFICATION_TOKEN",
                table: "TENANTDOMAINS",
                newName: "VERIFICATIONTOKEN");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                table: "TENANTDOMAINS",
                newName: "TENANTID");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "TENANTDOMAINS",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "TENANTDOMAINS",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_VERIFIED",
                table: "TENANTDOMAINS",
                newName: "ISVERIFIED");

            migrationBuilder.RenameColumn(
                name: "IS_PRIMARY",
                table: "TENANTDOMAINS",
                newName: "ISPRIMARY");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "TENANTDOMAINS",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "TENANTDOMAINS",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "TENANTDOMAINS",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "TENANTDOMAINS",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "TENANTDOMAINS",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "TENANTDOMAINS",
                newName: "CREATEDAT");

            migrationBuilder.RenameIndex(
                name: "IX_TENANT_DOMAIN_TENANT_ID_IS_PRIMARY",
                table: "TENANTDOMAINS",
                newName: "IX_TENANTDOMAINS_TENANTID_ISPRIMARY");

            migrationBuilder.RenameIndex(
                name: "IX_TENANT_DOMAIN_TENANT_ID",
                table: "TENANTDOMAINS",
                newName: "IX_TENANTDOMAINS_TENANTID");

            migrationBuilder.RenameIndex(
                name: "IX_TENANT_DOMAIN_DOMAIN",
                table: "TENANTDOMAINS",
                newName: "IX_TENANTDOMAINS_DOMAIN");

            migrationBuilder.RenameColumn(
                name: "SLOT_REGISTRY_JSON",
                table: "SYSTEMSETTINGS",
                newName: "SLOTREGISTRYJSON");

            migrationBuilder.RenameColumn(
                name: "SLOT_CONFIG_JSON",
                table: "SYSTEMSETTINGS",
                newName: "SLOTCONFIGJSON");

            migrationBuilder.RenameColumn(
                name: "SETTINGS_VERSION",
                table: "SYSTEMSETTINGS",
                newName: "SETTINGSVERSION");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "SYSTEMSETTINGS",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "SYSTEMSETTINGS",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "LOGIN_BRANDING_JSON",
                table: "SYSTEMSETTINGS",
                newName: "LOGINBRANDINGJSON");

            migrationBuilder.RenameColumn(
                name: "LAYOUT_CATALOG_JSON",
                table: "SYSTEMSETTINGS",
                newName: "LAYOUTCATALOGJSON");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "SYSTEMSETTINGS",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "SYSTEMSETTINGS",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "DRAFT_DASHBOARD_THEME_JSON",
                table: "SYSTEMSETTINGS",
                newName: "DRAFTDASHBOARDTHEMEJSON");

            migrationBuilder.RenameColumn(
                name: "DRAFT_BRANDING_JSON",
                table: "SYSTEMSETTINGS",
                newName: "DRAFTBRANDINGJSON");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "SYSTEMSETTINGS",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "SYSTEMSETTINGS",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "DEFAULT_THEME_JSON",
                table: "SYSTEMSETTINGS",
                newName: "DEFAULTTHEMEJSON");

            migrationBuilder.RenameColumn(
                name: "DEFAULT_TERMS_OF_SERVICE_URL",
                table: "SYSTEMSETTINGS",
                newName: "DEFAULTTERMSOFSERVICEURL");

            migrationBuilder.RenameColumn(
                name: "DEFAULT_SECONDARY_COLOR",
                table: "SYSTEMSETTINGS",
                newName: "DEFAULTSECONDARYCOLOR");

            migrationBuilder.RenameColumn(
                name: "DEFAULT_PRIVACY_POLICY_URL",
                table: "SYSTEMSETTINGS",
                newName: "DEFAULTPRIVACYPOLICYURL");

            migrationBuilder.RenameColumn(
                name: "DEFAULT_PRIMARY_COLOR",
                table: "SYSTEMSETTINGS",
                newName: "DEFAULTPRIMARYCOLOR");

            migrationBuilder.RenameColumn(
                name: "DEFAULT_LOGO_URL",
                table: "SYSTEMSETTINGS",
                newName: "DEFAULTLOGOURL");

            migrationBuilder.RenameColumn(
                name: "DEFAULT_LOGIN_SUBTITLE",
                table: "SYSTEMSETTINGS",
                newName: "DEFAULTLOGINSUBTITLE");

            migrationBuilder.RenameColumn(
                name: "DEFAULT_LOGIN_HEADLINE",
                table: "SYSTEMSETTINGS",
                newName: "DEFAULTLOGINHEADLINE");

            migrationBuilder.RenameColumn(
                name: "DEFAULT_FAVICON_URL",
                table: "SYSTEMSETTINGS",
                newName: "DEFAULTFAVICONURL");

            migrationBuilder.RenameColumn(
                name: "DEFAULT_COMPANY_NAME",
                table: "SYSTEMSETTINGS",
                newName: "DEFAULTCOMPANYNAME");

            migrationBuilder.RenameColumn(
                name: "DASHBOARD_THEME_JSON",
                table: "SYSTEMSETTINGS",
                newName: "DASHBOARDTHEMEJSON");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "SYSTEMSETTINGS",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "SYSTEMSETTINGS",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "USED_AT",
                table: "SIGNUPSESSIONS",
                newName: "USEDAT");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                table: "SIGNUPSESSIONS",
                newName: "TENANTID");

            migrationBuilder.RenameColumn(
                name: "SUBSCRIPTION_ID",
                table: "SIGNUPSESSIONS",
                newName: "SUBSCRIPTIONID");

            migrationBuilder.RenameColumn(
                name: "ROW_VERSION",
                table: "SIGNUPSESSIONS",
                newName: "ROWVERSION");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "SIGNUPSESSIONS",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "SIGNUPSESSIONS",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "EXPIRES_AT",
                table: "SIGNUPSESSIONS",
                newName: "EXPIRESAT");

            migrationBuilder.RenameColumn(
                name: "EDITION_ID",
                table: "SIGNUPSESSIONS",
                newName: "EDITIONID");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "SIGNUPSESSIONS",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "SIGNUPSESSIONS",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "DEFAULT_LOCALE",
                table: "SIGNUPSESSIONS",
                newName: "DEFAULTLOCALE");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "SIGNUPSESSIONS",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "BILLING_CYCLE",
                table: "SIGNUPSESSIONS",
                newName: "BILLINGCYCLE");

            migrationBuilder.RenameColumn(
                name: "ACTIVE_CHECKOUT_SESSION_ID",
                table: "SIGNUPSESSIONS",
                newName: "ACTIVECHECKOUTSESSIONID");

            migrationBuilder.RenameIndex(
                name: "IX_SIGNUP_SESSIONS_TENANT_ID",
                table: "SIGNUPSESSIONS",
                newName: "IX_SIGNUPSESSIONS_TENANTID");

            migrationBuilder.RenameIndex(
                name: "IX_SIGNUP_SESSIONS_STATUS_EXPIRES_AT",
                table: "SIGNUPSESSIONS",
                newName: "IX_SIGNUPSESSIONS_STATUS_EXPIRESAT");

            migrationBuilder.RenameIndex(
                name: "IX_SIGNUP_SESSIONS_REF",
                table: "SIGNUPSESSIONS",
                newName: "IX_SIGNUPSESSIONS_REF");

            migrationBuilder.RenameIndex(
                name: "IX_SIGNUP_SESSIONS_ACTIVE_CHECKOUT_SESSION_ID",
                table: "SIGNUPSESSIONS",
                newName: "IX_SIGNUPSESSIONS_ACTIVECHECKOUTSESSIONID");

            migrationBuilder.RenameColumn(
                name: "VERSION_NUMBER",
                table: "SETTINGSAUDITLOGS",
                newName: "VERSIONNUMBER");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                table: "SETTINGSAUDITLOGS",
                newName: "TENANTID");

            migrationBuilder.RenameColumn(
                name: "PREVIOUS_VALUE_JSON",
                table: "SETTINGSAUDITLOGS",
                newName: "PREVIOUSVALUEJSON");

            migrationBuilder.RenameColumn(
                name: "NEW_VALUE_JSON",
                table: "SETTINGSAUDITLOGS",
                newName: "NEWVALUEJSON");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "SETTINGSAUDITLOGS",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "SETTINGSAUDITLOGS",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "SETTINGSAUDITLOGS",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "SETTINGSAUDITLOGS",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "SETTINGSAUDITLOGS",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "SETTINGSAUDITLOGS",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "SETTINGSAUDITLOGS",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "SETTINGSAUDITLOGS",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "CHANGE_TYPE",
                table: "SETTINGSAUDITLOGS",
                newName: "CHANGETYPE");

            migrationBuilder.RenameColumn(
                name: "CHANGED_BY_ADMIN_ID",
                table: "SETTINGSAUDITLOGS",
                newName: "CHANGEDBYADMINID");

            migrationBuilder.RenameColumn(
                name: "CHANGED_AT",
                table: "SETTINGSAUDITLOGS",
                newName: "CHANGEDAT");

            migrationBuilder.RenameIndex(
                name: "IX_SETTINGS_AUDIT_LOGS_TENANT_ID_VERSION_NUMBER",
                table: "SETTINGSAUDITLOGS",
                newName: "IX_SETTINGSAUDITLOGS_TENANTID_VERSIONNUMBER");

            migrationBuilder.RenameIndex(
                name: "IX_SETTINGS_AUDIT_LOGS_TENANT_ID_CHANGED_AT",
                table: "SETTINGSAUDITLOGS",
                newName: "IX_SETTINGSAUDITLOGS_TENANTID_CHANGEDAT");

            migrationBuilder.RenameIndex(
                name: "IX_SETTINGS_AUDIT_LOGS_TENANT_ID",
                table: "SETTINGSAUDITLOGS",
                newName: "IX_SETTINGSAUDITLOGS_TENANTID");

            migrationBuilder.RenameIndex(
                name: "IX_SETTINGS_AUDIT_LOGS_CHANGED_BY_ADMIN_ID",
                table: "SETTINGSAUDITLOGS",
                newName: "IX_SETTINGSAUDITLOGS_CHANGEDBYADMINID");

            migrationBuilder.RenameColumn(
                name: "REVOKED_BY_ADMIN_ID",
                table: "SCOPEGRANTS",
                newName: "REVOKEDBYADMINID");

            migrationBuilder.RenameColumn(
                name: "REVOKED_AT",
                table: "SCOPEGRANTS",
                newName: "REVOKEDAT");

            migrationBuilder.RenameColumn(
                name: "PERMISSION_ID",
                table: "SCOPEGRANTS",
                newName: "PERMISSIONID");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "SCOPEGRANTS",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "SCOPEGRANTS",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_REVOKED",
                table: "SCOPEGRANTS",
                newName: "ISREVOKED");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "SCOPEGRANTS",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "SCOPEGRANTS",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "GRANTED_BY_ADMIN_ID",
                table: "SCOPEGRANTS",
                newName: "GRANTEDBYADMINID");

            migrationBuilder.RenameColumn(
                name: "GRANTED_AT",
                table: "SCOPEGRANTS",
                newName: "GRANTEDAT");

            migrationBuilder.RenameColumn(
                name: "EXPIRES_AT",
                table: "SCOPEGRANTS",
                newName: "EXPIRESAT");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "SCOPEGRANTS",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "SCOPEGRANTS",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "SCOPEGRANTS",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "SCOPEGRANTS",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "ADMIN_ID",
                table: "SCOPEGRANTS",
                newName: "ADMINID");

            migrationBuilder.RenameIndex(
                name: "IX_SCOPE_GRANTS_PERMISSION_ID",
                table: "SCOPEGRANTS",
                newName: "IX_SCOPEGRANTS_PERMISSIONID");

            migrationBuilder.RenameIndex(
                name: "IX_SCOPE_GRANTS_IS_DELETED",
                table: "SCOPEGRANTS",
                newName: "IX_SCOPEGRANTS_ISDELETED");

            migrationBuilder.RenameIndex(
                name: "IX_SCOPE_GRANTS_EXPIRES_AT",
                table: "SCOPEGRANTS",
                newName: "IX_SCOPEGRANTS_EXPIRESAT");

            migrationBuilder.RenameIndex(
                name: "IX_SCOPE_GRANTS_ADMIN_ID_PERMISSION_ID_IS_REVOKED",
                table: "SCOPEGRANTS",
                newName: "IX_SCOPEGRANTS_ADMINID_PERMISSIONID_ISREVOKED");

            migrationBuilder.RenameIndex(
                name: "IX_SCOPE_GRANTS_ADMIN_ID",
                table: "SCOPEGRANTS",
                newName: "IX_SCOPEGRANTS_ADMINID");

            migrationBuilder.RenameColumn(
                name: "SCOPE_OVERRIDE",
                table: "ROLEPERMISSIONS",
                newName: "SCOPEOVERRIDE");

            migrationBuilder.RenameColumn(
                name: "ROLE_ID",
                table: "ROLEPERMISSIONS",
                newName: "ROLEID");

            migrationBuilder.RenameColumn(
                name: "RESTRICTED_FIELDS_JSON",
                table: "ROLEPERMISSIONS",
                newName: "RESTRICTEDFIELDSJSON");

            migrationBuilder.RenameColumn(
                name: "PERMISSION_ID",
                table: "ROLEPERMISSIONS",
                newName: "PERMISSIONID");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "ROLEPERMISSIONS",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "ROLEPERMISSIONS",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "ROLEPERMISSIONS",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "ROLEPERMISSIONS",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "ROLEPERMISSIONS",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "ROLEPERMISSIONS",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "ROLEPERMISSIONS",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "ROLEPERMISSIONS",
                newName: "CREATEDAT");

            migrationBuilder.RenameIndex(
                name: "IX_ROLE_PERMISSIONS_ROLE_ID_PERMISSION_ID",
                table: "ROLEPERMISSIONS",
                newName: "IX_ROLEPERMISSIONS_ROLEID_PERMISSIONID");

            migrationBuilder.RenameIndex(
                name: "IX_ROLE_PERMISSIONS_PERMISSION_ID",
                table: "ROLEPERMISSIONS",
                newName: "IX_ROLEPERMISSIONS_PERMISSIONID");

            migrationBuilder.RenameIndex(
                name: "IX_ROLE_PERMISSIONS_IS_DELETED",
                table: "ROLEPERMISSIONS",
                newName: "IX_ROLEPERMISSIONS_ISDELETED");

            migrationBuilder.RenameColumn(
                name: "ROLE_ID",
                table: "ROLEMENUITEMS",
                newName: "ROLEID");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "ROLEMENUITEMS",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "ROLEMENUITEMS",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "MENU_ITEM_ID",
                table: "ROLEMENUITEMS",
                newName: "MENUITEMID");

            migrationBuilder.RenameColumn(
                name: "IS_VISIBLE",
                table: "ROLEMENUITEMS",
                newName: "ISVISIBLE");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "ROLEMENUITEMS",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "ROLEMENUITEMS",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "ROLEMENUITEMS",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "ROLEMENUITEMS",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "ROLEMENUITEMS",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "ROLEMENUITEMS",
                newName: "CREATEDAT");

            migrationBuilder.RenameIndex(
                name: "IX_ROLE_MENU_ITEMS_ROLE_ID_MENU_ITEM_ID",
                table: "ROLEMENUITEMS",
                newName: "IX_ROLEMENUITEMS_ROLEID_MENUITEMID");

            migrationBuilder.RenameIndex(
                name: "IX_ROLE_MENU_ITEMS_ROLE_ID",
                table: "ROLEMENUITEMS",
                newName: "IX_ROLEMENUITEMS_ROLEID");

            migrationBuilder.RenameIndex(
                name: "IX_ROLE_MENU_ITEMS_MENU_ITEM_ID",
                table: "ROLEMENUITEMS",
                newName: "IX_ROLEMENUITEMS_MENUITEMID");

            migrationBuilder.RenameColumn(
                name: "USER_ID",
                table: "REFRESHTOKENS",
                newName: "USERID");

            migrationBuilder.RenameColumn(
                name: "STAY_SIGNED_IN",
                table: "REFRESHTOKENS",
                newName: "STAYSIGNEDIN");

            migrationBuilder.RenameColumn(
                name: "REVOKED_REASON",
                table: "REFRESHTOKENS",
                newName: "REVOKEDREASON");

            migrationBuilder.RenameColumn(
                name: "REVOKED_AT",
                table: "REFRESHTOKENS",
                newName: "REVOKEDAT");

            migrationBuilder.RenameColumn(
                name: "REPLACED_BY_TOKEN",
                table: "REFRESHTOKENS",
                newName: "REPLACEDBYTOKEN");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "REFRESHTOKENS",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "REFRESHTOKENS",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "REFRESHTOKENS",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "REFRESHTOKENS",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "IP_ADDRESS",
                table: "REFRESHTOKENS",
                newName: "IPADDRESS");

            migrationBuilder.RenameColumn(
                name: "IMPERSONATOR_ADMIN_ID",
                table: "REFRESHTOKENS",
                newName: "IMPERSONATORADMINID");

            migrationBuilder.RenameColumn(
                name: "EXPIRES_AT",
                table: "REFRESHTOKENS",
                newName: "EXPIRESAT");

            migrationBuilder.RenameColumn(
                name: "DEVICE_INFO",
                table: "REFRESHTOKENS",
                newName: "DEVICEINFO");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "REFRESHTOKENS",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "REFRESHTOKENS",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "REFRESHTOKENS",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "REFRESHTOKENS",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "ADMIN_ID",
                table: "REFRESHTOKENS",
                newName: "ADMINID");

            migrationBuilder.RenameIndex(
                name: "IX_REFRESH_TOKENS_USER_ID",
                table: "REFRESHTOKENS",
                newName: "IX_REFRESHTOKENS_USERID");

            migrationBuilder.RenameIndex(
                name: "IX_REFRESH_TOKENS_TOKEN",
                table: "REFRESHTOKENS",
                newName: "IX_REFRESHTOKENS_TOKEN");

            migrationBuilder.RenameIndex(
                name: "IX_REFRESH_TOKENS_EXPIRES_AT",
                table: "REFRESHTOKENS",
                newName: "IX_REFRESHTOKENS_EXPIRESAT");

            migrationBuilder.RenameIndex(
                name: "IX_REFRESH_TOKENS_ADMIN_ID",
                table: "REFRESHTOKENS",
                newName: "IX_REFRESHTOKENS_ADMINID");

            migrationBuilder.RenameColumn(
                name: "TOKEN_EXPIRES_AT",
                table: "QRLOGINSESSIONS",
                newName: "TOKENEXPIRESAT");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                table: "QRLOGINSESSIONS",
                newName: "TENANTID");

            migrationBuilder.RenameColumn(
                name: "SESSION_TOKEN",
                table: "QRLOGINSESSIONS",
                newName: "SESSIONTOKEN");

            migrationBuilder.RenameColumn(
                name: "REFRESH_TOKEN_VALUE",
                table: "QRLOGINSESSIONS",
                newName: "REFRESHTOKENVALUE");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "QRLOGINSESSIONS",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "QRLOGINSESSIONS",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "QRLOGINSESSIONS",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "QRLOGINSESSIONS",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "INITIATOR_USER_AGENT",
                table: "QRLOGINSESSIONS",
                newName: "INITIATORUSERAGENT");

            migrationBuilder.RenameColumn(
                name: "INITIATOR_IP",
                table: "QRLOGINSESSIONS",
                newName: "INITIATORIP");

            migrationBuilder.RenameColumn(
                name: "EXPIRES_AT",
                table: "QRLOGINSESSIONS",
                newName: "EXPIRESAT");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "QRLOGINSESSIONS",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "QRLOGINSESSIONS",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "QRLOGINSESSIONS",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "QRLOGINSESSIONS",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "APPROVED_BY_ADMIN_ID",
                table: "QRLOGINSESSIONS",
                newName: "APPROVEDBYADMINID");

            migrationBuilder.RenameColumn(
                name: "APPROVED_AT",
                table: "QRLOGINSESSIONS",
                newName: "APPROVEDAT");

            migrationBuilder.RenameColumn(
                name: "ACCESS_TOKEN",
                table: "QRLOGINSESSIONS",
                newName: "ACCESSTOKEN");

            migrationBuilder.RenameIndex(
                name: "IX_QR_LOGIN_SESSIONS_STATUS",
                table: "QRLOGINSESSIONS",
                newName: "IX_QRLOGINSESSIONS_STATUS");

            migrationBuilder.RenameIndex(
                name: "IX_QR_LOGIN_SESSIONS_SESSION_TOKEN",
                table: "QRLOGINSESSIONS",
                newName: "IX_QRLOGINSESSIONS_SESSIONTOKEN");

            migrationBuilder.RenameIndex(
                name: "IX_QR_LOGIN_SESSIONS_EXPIRES_AT",
                table: "QRLOGINSESSIONS",
                newName: "IX_QRLOGINSESSIONS_EXPIRESAT");

            migrationBuilder.RenameIndex(
                name: "IX_QR_LOGIN_SESSIONS_APPROVED_BY_ADMIN_ID",
                table: "QRLOGINSESSIONS",
                newName: "IX_QRLOGINSESSIONS_APPROVEDBYADMINID");

            migrationBuilder.RenameColumn(
                name: "RETRY_COUNT",
                table: "OUTBOXMESSAGES",
                newName: "RETRYCOUNT");

            migrationBuilder.RenameColumn(
                name: "PROCESSED_ON",
                table: "OUTBOXMESSAGES",
                newName: "PROCESSEDON");

            migrationBuilder.RenameColumn(
                name: "OCCURRED_ON",
                table: "OUTBOXMESSAGES",
                newName: "OCCURREDON");

            migrationBuilder.RenameColumn(
                name: "USER_ID",
                table: "OTPCODES",
                newName: "USERID");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "OTPCODES",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "OTPCODES",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "MAX_ATTEMPTS",
                table: "OTPCODES",
                newName: "MAXATTEMPTS");

            migrationBuilder.RenameColumn(
                name: "IS_USED",
                table: "OTPCODES",
                newName: "ISUSED");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "OTPCODES",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "OTPCODES",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "EXPIRES_AT",
                table: "OTPCODES",
                newName: "EXPIRESAT");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "OTPCODES",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "OTPCODES",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "OTPCODES",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "OTPCODES",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "ADMIN_ID",
                table: "OTPCODES",
                newName: "ADMINID");

            migrationBuilder.RenameIndex(
                name: "IX_OTP_CODES_USER_ID",
                table: "OTPCODES",
                newName: "IX_OTPCODES_USERID");

            migrationBuilder.RenameIndex(
                name: "IX_OTP_CODES_EXPIRES_AT",
                table: "OTPCODES",
                newName: "IX_OTPCODES_EXPIRESAT");

            migrationBuilder.RenameIndex(
                name: "IX_OTP_CODES_EMAIL_PURPOSE_EXPIRES_AT",
                table: "OTPCODES",
                newName: "IX_OTPCODES_EMAIL_PURPOSE_EXPIRESAT");

            migrationBuilder.RenameIndex(
                name: "IX_OTP_CODES_ADMIN_ID",
                table: "OTPCODES",
                newName: "IX_OTPCODES_ADMINID");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                table: "OAUTHAPPLICATIONS",
                newName: "TENANTID");

            migrationBuilder.RenameColumn(
                name: "SAML_SP_ENTITY_ID",
                table: "OAUTHAPPLICATIONS",
                newName: "SAMLSPENTITYID");

            migrationBuilder.RenameColumn(
                name: "SAML_SP_CERTIFICATE",
                table: "OAUTHAPPLICATIONS",
                newName: "SAMLSPCERTIFICATE");

            migrationBuilder.RenameColumn(
                name: "SAML_ACS_URL",
                table: "OAUTHAPPLICATIONS",
                newName: "SAMLACSURL");

            migrationBuilder.RenameColumn(
                name: "REQUIRE_PKCE",
                table: "OAUTHAPPLICATIONS",
                newName: "REQUIREPKCE");

            migrationBuilder.RenameColumn(
                name: "REQUIRE_CONSENT",
                table: "OAUTHAPPLICATIONS",
                newName: "REQUIRECONSENT");

            migrationBuilder.RenameColumn(
                name: "REFRESH_TOKEN_LIFETIME_DAYS",
                table: "OAUTHAPPLICATIONS",
                newName: "REFRESHTOKENLIFETIMEDAYS");

            migrationBuilder.RenameColumn(
                name: "REDIRECT_URIS_JSON",
                table: "OAUTHAPPLICATIONS",
                newName: "REDIRECTURISJSON");

            migrationBuilder.RenameColumn(
                name: "POST_LOGOUT_REDIRECT_URIS_JSON",
                table: "OAUTHAPPLICATIONS",
                newName: "POSTLOGOUTREDIRECTURISJSON");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "OAUTHAPPLICATIONS",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "OAUTHAPPLICATIONS",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "LOGO_URI",
                table: "OAUTHAPPLICATIONS",
                newName: "LOGOURI");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "OAUTHAPPLICATIONS",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "OAUTHAPPLICATIONS",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "DISPLAY_NAME",
                table: "OAUTHAPPLICATIONS",
                newName: "DISPLAYNAME");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "OAUTHAPPLICATIONS",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "OAUTHAPPLICATIONS",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "OAUTHAPPLICATIONS",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "OAUTHAPPLICATIONS",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "CLIENT_TYPE",
                table: "OAUTHAPPLICATIONS",
                newName: "CLIENTTYPE");

            migrationBuilder.RenameColumn(
                name: "CLIENT_SECRET_HASH",
                table: "OAUTHAPPLICATIONS",
                newName: "CLIENTSECRETHASH");

            migrationBuilder.RenameColumn(
                name: "CLIENT_ID",
                table: "OAUTHAPPLICATIONS",
                newName: "CLIENTID");

            migrationBuilder.RenameColumn(
                name: "ALLOWED_SCOPES",
                table: "OAUTHAPPLICATIONS",
                newName: "ALLOWEDSCOPES");

            migrationBuilder.RenameColumn(
                name: "ALLOWED_GRANT_TYPES",
                table: "OAUTHAPPLICATIONS",
                newName: "ALLOWEDGRANTTYPES");

            migrationBuilder.RenameColumn(
                name: "ACCESS_TOKEN_LIFETIME_MINUTES",
                table: "OAUTHAPPLICATIONS",
                newName: "ACCESSTOKENLIFETIMEMINUTES");

            migrationBuilder.RenameIndex(
                name: "IX_O_AUTH_APPLICATIONS_TENANT_ID",
                table: "OAUTHAPPLICATIONS",
                newName: "IX_OAUTHAPPLICATIONS_TENANTID");

            migrationBuilder.RenameIndex(
                name: "IX_O_AUTH_APPLICATIONS_CLIENT_ID",
                table: "OAUTHAPPLICATIONS",
                newName: "IX_OAUTHAPPLICATIONS_CLIENTID");

            migrationBuilder.RenameColumn(
                name: "USER_ID",
                table: "NOTIFICATIONPREFERENCES",
                newName: "USERID");

            migrationBuilder.RenameColumn(
                name: "QUIET_HOURS_START",
                table: "NOTIFICATIONPREFERENCES",
                newName: "QUIETHOURSSTART");

            migrationBuilder.RenameColumn(
                name: "QUIET_HOURS_END",
                table: "NOTIFICATIONPREFERENCES",
                newName: "QUIETHOURSEND");

            migrationBuilder.RenameIndex(
                name: "IX_NOTIFICATION_PREFERENCES_USER_ID_CHANNEL_CATEGORY",
                table: "NOTIFICATIONPREFERENCES",
                newName: "IX_NOTIFICATIONPREFERENCES_USERID_CHANNEL_CATEGORY");

            migrationBuilder.RenameColumn(
                name: "WORKSPACE_ID",
                table: "MENUITEMS",
                newName: "WORKSPACEID");

            migrationBuilder.RenameColumn(
                name: "TENANT_SCOPE_JSON",
                table: "MENUITEMS",
                newName: "TENANTSCOPEJSON");

            migrationBuilder.RenameColumn(
                name: "REQUIRES_TENANT_CONTEXT",
                table: "MENUITEMS",
                newName: "REQUIRESTENANTCONTEXT");

            migrationBuilder.RenameColumn(
                name: "REQUIRES_PLATFORM_CONTEXT",
                table: "MENUITEMS",
                newName: "REQUIRESPLATFORMCONTEXT");

            migrationBuilder.RenameColumn(
                name: "PARENT_MENU_ITEM_ID",
                table: "MENUITEMS",
                newName: "PARENTMENUITEMID");

            migrationBuilder.RenameColumn(
                name: "NAME_EN",
                table: "MENUITEMS",
                newName: "NAMEEN");

            migrationBuilder.RenameColumn(
                name: "NAME_AR",
                table: "MENUITEMS",
                newName: "NAMEAR");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "MENUITEMS",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "MENUITEMS",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_SYSTEM",
                table: "MENUITEMS",
                newName: "ISSYSTEM");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "MENUITEMS",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "MENUITEMS",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "FEATURE_FLAG",
                table: "MENUITEMS",
                newName: "FEATUREFLAG");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "MENUITEMS",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "MENUITEMS",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "MENUITEMS",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "MENUITEMS",
                newName: "CREATEDAT");

            migrationBuilder.RenameIndex(
                name: "IX_MENU_ITEMS_WORKSPACE_ID",
                table: "MENUITEMS",
                newName: "IX_MENUITEMS_WORKSPACEID");

            migrationBuilder.RenameIndex(
                name: "IX_MENU_ITEMS_SLUG",
                table: "MENUITEMS",
                newName: "IX_MENUITEMS_SLUG");

            migrationBuilder.RenameIndex(
                name: "IX_MENU_ITEMS_PARENT_MENU_ITEM_ID",
                table: "MENUITEMS",
                newName: "IX_MENUITEMS_PARENTMENUITEMID");

            migrationBuilder.RenameIndex(
                name: "IX_MENU_ITEMS_IS_DELETED",
                table: "MENUITEMS",
                newName: "IX_MENUITEMS_ISDELETED");

            migrationBuilder.RenameColumn(
                name: "USAGE_COUNT",
                table: "LOGINTHEMES",
                newName: "USAGECOUNT");

            migrationBuilder.RenameColumn(
                name: "THUMBNAIL_IMAGE_URL",
                table: "LOGINTHEMES",
                newName: "THUMBNAILIMAGEURL");

            migrationBuilder.RenameColumn(
                name: "THEME_SCHEMA_VERSION",
                table: "LOGINTHEMES",
                newName: "THEMESCHEMAVERSION");

            migrationBuilder.RenameColumn(
                name: "THEME_DATA_JSON",
                table: "LOGINTHEMES",
                newName: "THEMEDATAJSON");

            migrationBuilder.RenameColumn(
                name: "TARGET_INDUSTRY",
                table: "LOGINTHEMES",
                newName: "TARGETINDUSTRY");

            migrationBuilder.RenameColumn(
                name: "TAGS_JSON",
                table: "LOGINTHEMES",
                newName: "TAGSJSON");

            migrationBuilder.RenameColumn(
                name: "SCREENSHOTS_JSON",
                table: "LOGINTHEMES",
                newName: "SCREENSHOTSJSON");

            migrationBuilder.RenameColumn(
                name: "REPLACED_BY_SLUG",
                table: "LOGINTHEMES",
                newName: "REPLACEDBYSLUG");

            migrationBuilder.RenameColumn(
                name: "PUBLISHED_AT",
                table: "LOGINTHEMES",
                newName: "PUBLISHEDAT");

            migrationBuilder.RenameColumn(
                name: "PRICING_TYPE",
                table: "LOGINTHEMES",
                newName: "PRICINGTYPE");

            migrationBuilder.RenameColumn(
                name: "PRICE_CURRENCY",
                table: "LOGINTHEMES",
                newName: "PRICECURRENCY");

            migrationBuilder.RenameColumn(
                name: "PREVIEW_IMAGE_URL",
                table: "LOGINTHEMES",
                newName: "PREVIEWIMAGEURL");

            migrationBuilder.RenameColumn(
                name: "PREVIEW_DARK_IMAGE_URL",
                table: "LOGINTHEMES",
                newName: "PREVIEWDARKIMAGEURL");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "LOGINTHEMES",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "LOGINTHEMES",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "MIN_TIER_LEVEL",
                table: "LOGINTHEMES",
                newName: "MINTIERLEVEL");

            migrationBuilder.RenameColumn(
                name: "LONG_DESCRIPTION",
                table: "LOGINTHEMES",
                newName: "LONGDESCRIPTION");

            migrationBuilder.RenameColumn(
                name: "LIKE_COUNT",
                table: "LOGINTHEMES",
                newName: "LIKECOUNT");

            migrationBuilder.RenameColumn(
                name: "IS_SYSTEM",
                table: "LOGINTHEMES",
                newName: "ISSYSTEM");

            migrationBuilder.RenameColumn(
                name: "IS_NEW",
                table: "LOGINTHEMES",
                newName: "ISNEW");

            migrationBuilder.RenameColumn(
                name: "IS_FREE",
                table: "LOGINTHEMES",
                newName: "ISFREE");

            migrationBuilder.RenameColumn(
                name: "IS_FEATURED",
                table: "LOGINTHEMES",
                newName: "ISFEATURED");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "LOGINTHEMES",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ALSO_BUYABLE",
                table: "LOGINTHEMES",
                newName: "ISALSOBUYABLE");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "LOGINTHEMES",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "HAS_DARK_MODE",
                table: "LOGINTHEMES",
                newName: "HASDARKMODE");

            migrationBuilder.RenameColumn(
                name: "HAS_CONTENT_BLOCKS",
                table: "LOGINTHEMES",
                newName: "HASCONTENTBLOCKS");

            migrationBuilder.RenameColumn(
                name: "HAS_ACCESSIBILITY_PRESET",
                table: "LOGINTHEMES",
                newName: "HASACCESSIBILITYPRESET");

            migrationBuilder.RenameColumn(
                name: "FEATURED_UNTIL",
                table: "LOGINTHEMES",
                newName: "FEATUREDUNTIL");

            migrationBuilder.RenameColumn(
                name: "DISPLAY_ORDER",
                table: "LOGINTHEMES",
                newName: "DISPLAYORDER");

            migrationBuilder.RenameColumn(
                name: "DEPRECATION_NOTICE",
                table: "LOGINTHEMES",
                newName: "DEPRECATIONNOTICE");

            migrationBuilder.RenameColumn(
                name: "DEPRECATED_AT",
                table: "LOGINTHEMES",
                newName: "DEPRECATEDAT");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "LOGINTHEMES",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "LOGINTHEMES",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "LOGINTHEMES",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "LOGINTHEMES",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "COMPATIBLE_LAYOUTS",
                table: "LOGINTHEMES",
                newName: "COMPATIBLELAYOUTS");

            migrationBuilder.RenameColumn(
                name: "AUTHOR_NAME",
                table: "LOGINTHEMES",
                newName: "AUTHORNAME");

            migrationBuilder.RenameColumn(
                name: "ACCENT_COLOR",
                table: "LOGINTHEMES",
                newName: "ACCENTCOLOR");

            migrationBuilder.RenameIndex(
                name: "IX_LOGIN_THEMES_TARGET_INDUSTRY",
                table: "LOGINTHEMES",
                newName: "IX_LOGINTHEMES_TARGETINDUSTRY");

            migrationBuilder.RenameIndex(
                name: "IX_LOGIN_THEMES_SLUG",
                table: "LOGINTHEMES",
                newName: "IX_LOGINTHEMES_SLUG");

            migrationBuilder.RenameIndex(
                name: "IX_LOGIN_THEMES_PRICING_TYPE",
                table: "LOGINTHEMES",
                newName: "IX_LOGINTHEMES_PRICINGTYPE");

            migrationBuilder.RenameIndex(
                name: "IX_LOGIN_THEMES_MIN_TIER_LEVEL",
                table: "LOGINTHEMES",
                newName: "IX_LOGINTHEMES_MINTIERLEVEL");

            migrationBuilder.RenameIndex(
                name: "IX_LOGIN_THEMES_IS_NEW",
                table: "LOGINTHEMES",
                newName: "IX_LOGINTHEMES_ISNEW");

            migrationBuilder.RenameIndex(
                name: "IX_LOGIN_THEMES_IS_FEATURED",
                table: "LOGINTHEMES",
                newName: "IX_LOGINTHEMES_ISFEATURED");

            migrationBuilder.RenameIndex(
                name: "IX_LOGIN_THEMES_IS_ACTIVE_USAGE_COUNT",
                table: "LOGINTHEMES",
                newName: "IX_LOGINTHEMES_ISACTIVE_USAGECOUNT");

            migrationBuilder.RenameIndex(
                name: "IX_LOGIN_THEMES_IS_ACTIVE_LIKE_COUNT",
                table: "LOGINTHEMES",
                newName: "IX_LOGINTHEMES_ISACTIVE_LIKECOUNT");

            migrationBuilder.RenameIndex(
                name: "IX_LOGIN_THEMES_IS_ACTIVE",
                table: "LOGINTHEMES",
                newName: "IX_LOGINTHEMES_ISACTIVE");

            migrationBuilder.RenameIndex(
                name: "IX_LOGIN_THEMES_CATEGORY",
                table: "LOGINTHEMES",
                newName: "IX_LOGINTHEMES_CATEGORY");

            migrationBuilder.RenameColumn(
                name: "TRANSACTION_REF",
                table: "LOGINTHEMEPURCHASES",
                newName: "TRANSACTIONREF");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                table: "LOGINTHEMEPURCHASES",
                newName: "TENANTID");

            migrationBuilder.RenameColumn(
                name: "REFUNDED_AT",
                table: "LOGINTHEMEPURCHASES",
                newName: "REFUNDEDAT");

            migrationBuilder.RenameColumn(
                name: "PURCHASED_BY_ADMIN_ID",
                table: "LOGINTHEMEPURCHASES",
                newName: "PURCHASEDBYADMINID");

            migrationBuilder.RenameColumn(
                name: "PURCHASED_AT",
                table: "LOGINTHEMEPURCHASES",
                newName: "PURCHASEDAT");

            migrationBuilder.RenameColumn(
                name: "PAID_AMOUNT",
                table: "LOGINTHEMEPURCHASES",
                newName: "PAIDAMOUNT");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "LOGINTHEMEPURCHASES",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "LOGINTHEMEPURCHASES",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "LOGIN_THEME_ID",
                table: "LOGINTHEMEPURCHASES",
                newName: "LOGINTHEMEID");

            migrationBuilder.RenameColumn(
                name: "IS_REFUNDED",
                table: "LOGINTHEMEPURCHASES",
                newName: "ISREFUNDED");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "LOGINTHEMEPURCHASES",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "LOGINTHEMEPURCHASES",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "LOGINTHEMEPURCHASES",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "LOGINTHEMEPURCHASES",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "LOGINTHEMEPURCHASES",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "LOGINTHEMEPURCHASES",
                newName: "CREATEDAT");

            migrationBuilder.RenameIndex(
                name: "IX_LOGIN_THEME_PURCHASES_TENANT_ID_LOGIN_THEME_ID",
                table: "LOGINTHEMEPURCHASES",
                newName: "IX_LOGINTHEMEPURCHASES_TENANTID_LOGINTHEMEID");

            migrationBuilder.RenameIndex(
                name: "IX_LOGIN_THEME_PURCHASES_TENANT_ID",
                table: "LOGINTHEMEPURCHASES",
                newName: "IX_LOGINTHEMEPURCHASES_TENANTID");

            migrationBuilder.RenameIndex(
                name: "IX_LOGIN_THEME_PURCHASES_LOGIN_THEME_ID",
                table: "LOGINTHEMEPURCHASES",
                newName: "IX_LOGINTHEMEPURCHASES_LOGINTHEMEID");

            migrationBuilder.RenameColumn(
                name: "PROCESSED_ON",
                table: "INBOXMESSAGES",
                newName: "PROCESSEDON");

            migrationBuilder.RenameColumn(
                name: "HANDLER_NAME",
                table: "INBOXMESSAGES",
                newName: "HANDLERNAME");

            migrationBuilder.RenameColumn(
                name: "EVENT_ID",
                table: "INBOXMESSAGES",
                newName: "EVENTID");

            migrationBuilder.RenameColumn(
                name: "USER_INFORMATION_ENDPOINT",
                table: "IDENTITYPROVIDERS",
                newName: "USERINFORMATIONENDPOINT");

            migrationBuilder.RenameColumn(
                name: "TOKEN_ENDPOINT",
                table: "IDENTITYPROVIDERS",
                newName: "TOKENENDPOINT");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                table: "IDENTITYPROVIDERS",
                newName: "TENANTID");

            migrationBuilder.RenameColumn(
                name: "SAML_SSO_URL",
                table: "IDENTITYPROVIDERS",
                newName: "SAMLSSOURL");

            migrationBuilder.RenameColumn(
                name: "SAML_IDP_ENTITY_ID",
                table: "IDENTITYPROVIDERS",
                newName: "SAMLIDPENTITYID");

            migrationBuilder.RenameColumn(
                name: "SAML_CERTIFICATE",
                table: "IDENTITYPROVIDERS",
                newName: "SAMLCERTIFICATE");

            migrationBuilder.RenameColumn(
                name: "REDIRECT_URI",
                table: "IDENTITYPROVIDERS",
                newName: "REDIRECTURI");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "IDENTITYPROVIDERS",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "IDENTITYPROVIDERS",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "IDENTITYPROVIDERS",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "IDENTITYPROVIDERS",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "ICON_URL",
                table: "IDENTITYPROVIDERS",
                newName: "ICONURL");

            migrationBuilder.RenameColumn(
                name: "ENABLED_FOR_USERS",
                table: "IDENTITYPROVIDERS",
                newName: "ENABLEDFORUSERS");

            migrationBuilder.RenameColumn(
                name: "ENABLED_FOR_ADMINS",
                table: "IDENTITYPROVIDERS",
                newName: "ENABLEDFORADMINS");

            migrationBuilder.RenameColumn(
                name: "DISPLAY_ORDER",
                table: "IDENTITYPROVIDERS",
                newName: "DISPLAYORDER");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "IDENTITYPROVIDERS",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "IDENTITYPROVIDERS",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "IDENTITYPROVIDERS",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "IDENTITYPROVIDERS",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "CLIENT_SECRET_ENCRYPTED",
                table: "IDENTITYPROVIDERS",
                newName: "CLIENTSECRETENCRYPTED");

            migrationBuilder.RenameColumn(
                name: "CLIENT_ID",
                table: "IDENTITYPROVIDERS",
                newName: "CLIENTID");

            migrationBuilder.RenameColumn(
                name: "CLAIM_MAPPING_JSON",
                table: "IDENTITYPROVIDERS",
                newName: "CLAIMMAPPINGJSON");

            migrationBuilder.RenameColumn(
                name: "BUTTON_LABEL",
                table: "IDENTITYPROVIDERS",
                newName: "BUTTONLABEL");

            migrationBuilder.RenameColumn(
                name: "BUTTON_COLOR",
                table: "IDENTITYPROVIDERS",
                newName: "BUTTONCOLOR");

            migrationBuilder.RenameColumn(
                name: "AUTHORIZATION_ENDPOINT",
                table: "IDENTITYPROVIDERS",
                newName: "AUTHORIZATIONENDPOINT");

            migrationBuilder.RenameIndex(
                name: "IX_IDENTITY_PROVIDERS_TENANT_ID",
                table: "IDENTITYPROVIDERS",
                newName: "IX_IDENTITYPROVIDERS_TENANTID");

            migrationBuilder.RenameIndex(
                name: "IX_IDENTITY_PROVIDERS_ENABLED_FOR_USERS",
                table: "IDENTITYPROVIDERS",
                newName: "IX_IDENTITYPROVIDERS_ENABLEDFORUSERS");

            migrationBuilder.RenameIndex(
                name: "IX_IDENTITY_PROVIDERS_ENABLED_FOR_ADMINS",
                table: "IDENTITYPROVIDERS",
                newName: "IX_IDENTITYPROVIDERS_ENABLEDFORADMINS");

            migrationBuilder.RenameColumn(
                name: "USER_ID",
                table: "EXTERNALLOGINS",
                newName: "USERID");

            migrationBuilder.RenameColumn(
                name: "PROVIDER_NAME",
                table: "EXTERNALLOGINS",
                newName: "PROVIDERNAME");

            migrationBuilder.RenameColumn(
                name: "PROVIDER_KEY",
                table: "EXTERNALLOGINS",
                newName: "PROVIDERKEY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "EXTERNALLOGINS",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "EXTERNALLOGINS",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "LINKED_AT",
                table: "EXTERNALLOGINS",
                newName: "LINKEDAT");

            migrationBuilder.RenameColumn(
                name: "LAST_USED_AT",
                table: "EXTERNALLOGINS",
                newName: "LASTUSEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "EXTERNALLOGINS",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "EXTERNALLOGINS",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "IDENTITY_PROVIDER_ID",
                table: "EXTERNALLOGINS",
                newName: "IDENTITYPROVIDERID");

            migrationBuilder.RenameColumn(
                name: "DISPLAY_NAME",
                table: "EXTERNALLOGINS",
                newName: "DISPLAYNAME");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "EXTERNALLOGINS",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "EXTERNALLOGINS",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "EXTERNALLOGINS",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "EXTERNALLOGINS",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "ADMIN_ID",
                table: "EXTERNALLOGINS",
                newName: "ADMINID");

            migrationBuilder.RenameIndex(
                name: "IX_EXTERNAL_LOGINS_USER_ID",
                table: "EXTERNALLOGINS",
                newName: "IX_EXTERNALLOGINS_USERID");

            migrationBuilder.RenameIndex(
                name: "IX_EXTERNAL_LOGINS_PROVIDER_NAME_PROVIDER_KEY",
                table: "EXTERNALLOGINS",
                newName: "IX_EXTERNALLOGINS_PROVIDERNAME_PROVIDERKEY");

            migrationBuilder.RenameIndex(
                name: "IX_EXTERNAL_LOGINS_IDENTITY_PROVIDER_ID",
                table: "EXTERNALLOGINS",
                newName: "IX_EXTERNALLOGINS_IDENTITYPROVIDERID");

            migrationBuilder.RenameIndex(
                name: "IX_EXTERNAL_LOGINS_ADMIN_ID",
                table: "EXTERNALLOGINS",
                newName: "IX_EXTERNALLOGINS_ADMINID");

            migrationBuilder.RenameColumn(
                name: "USER_ID",
                table: "DEVICEREGISTRATIONS",
                newName: "USERID");

            migrationBuilder.RenameColumn(
                name: "REVOKED_AT",
                table: "DEVICEREGISTRATIONS",
                newName: "REVOKEDAT");

            migrationBuilder.RenameColumn(
                name: "REGISTERED_AT",
                table: "DEVICEREGISTRATIONS",
                newName: "REGISTEREDAT");

            migrationBuilder.RenameColumn(
                name: "PUSH_TOKEN",
                table: "DEVICEREGISTRATIONS",
                newName: "PUSHTOKEN");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "DEVICEREGISTRATIONS",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "DEVICEREGISTRATIONS",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "LAST_SEEN_AT",
                table: "DEVICEREGISTRATIONS",
                newName: "LASTSEENAT");

            migrationBuilder.RenameColumn(
                name: "IS_REVOKED",
                table: "DEVICEREGISTRATIONS",
                newName: "ISREVOKED");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "DEVICEREGISTRATIONS",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "DEVICEREGISTRATIONS",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "DEVICE_NAME",
                table: "DEVICEREGISTRATIONS",
                newName: "DEVICENAME");

            migrationBuilder.RenameColumn(
                name: "DEVICE_IDENTIFIER",
                table: "DEVICEREGISTRATIONS",
                newName: "DEVICEIDENTIFIER");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "DEVICEREGISTRATIONS",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "DEVICEREGISTRATIONS",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "DEVICEREGISTRATIONS",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "DEVICEREGISTRATIONS",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "ADMIN_ID",
                table: "DEVICEREGISTRATIONS",
                newName: "ADMINID");

            migrationBuilder.RenameIndex(
                name: "IX_DEVICE_REGISTRATIONS_USER_ID",
                table: "DEVICEREGISTRATIONS",
                newName: "IX_DEVICEREGISTRATIONS_USERID");

            migrationBuilder.RenameIndex(
                name: "IX_DEVICE_REGISTRATIONS_IS_DELETED",
                table: "DEVICEREGISTRATIONS",
                newName: "IX_DEVICEREGISTRATIONS_ISDELETED");

            migrationBuilder.RenameIndex(
                name: "IX_DEVICE_REGISTRATIONS_DEVICE_IDENTIFIER",
                table: "DEVICEREGISTRATIONS",
                newName: "IX_DEVICEREGISTRATIONS_DEVICEIDENTIFIER");

            migrationBuilder.RenameIndex(
                name: "IX_DEVICE_REGISTRATIONS_ADMIN_ID",
                table: "DEVICEREGISTRATIONS",
                newName: "IX_DEVICEREGISTRATIONS_ADMINID");

            migrationBuilder.RenameColumn(
                name: "THEME_DATA_JSON",
                table: "DASHBOARDPRESETS",
                newName: "THEMEDATAJSON");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                table: "DASHBOARDPRESETS",
                newName: "TENANTID");

            migrationBuilder.RenameColumn(
                name: "TAGS_JSON",
                table: "DASHBOARDPRESETS",
                newName: "TAGSJSON");

            migrationBuilder.RenameColumn(
                name: "PREVIEW_IMAGE_URL",
                table: "DASHBOARDPRESETS",
                newName: "PREVIEWIMAGEURL");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "DASHBOARDPRESETS",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "DASHBOARDPRESETS",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_SYSTEM",
                table: "DASHBOARDPRESETS",
                newName: "ISSYSTEM");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "DASHBOARDPRESETS",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "DASHBOARDPRESETS",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "DISPLAY_ORDER",
                table: "DASHBOARDPRESETS",
                newName: "DISPLAYORDER");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "DASHBOARDPRESETS",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "DASHBOARDPRESETS",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY_ADMIN_ID",
                table: "DASHBOARDPRESETS",
                newName: "CREATEDBYADMINID");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "DASHBOARDPRESETS",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "DASHBOARDPRESETS",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "ACCENT_COLOR",
                table: "DASHBOARDPRESETS",
                newName: "ACCENTCOLOR");

            migrationBuilder.RenameIndex(
                name: "IX_DASHBOARD_PRESETS_TENANT_ID_IS_DELETED_IS_ACTIVE",
                table: "DASHBOARDPRESETS",
                newName: "IX_DASHBOARDPRESETS_TENANTID_ISDELETED_ISACTIVE");

            migrationBuilder.RenameIndex(
                name: "IX_DASHBOARD_PRESETS_TENANT_ID",
                table: "DASHBOARDPRESETS",
                newName: "IX_DASHBOARDPRESETS_TENANTID");

            migrationBuilder.RenameIndex(
                name: "IX_DASHBOARD_PRESETS_SLUG",
                table: "DASHBOARDPRESETS",
                newName: "IX_DASHBOARDPRESETS_SLUG");

            migrationBuilder.RenameIndex(
                name: "IX_DASHBOARD_PRESETS_IS_SYSTEM",
                table: "DASHBOARDPRESETS",
                newName: "IX_DASHBOARDPRESETS_ISSYSTEM");

            migrationBuilder.RenameIndex(
                name: "IX_DASHBOARD_PRESETS_IS_DELETED",
                table: "DASHBOARDPRESETS",
                newName: "IX_DASHBOARDPRESETS_ISDELETED");

            migrationBuilder.RenameIndex(
                name: "IX_DASHBOARD_PRESETS_CATEGORY",
                table: "DASHBOARDPRESETS",
                newName: "IX_DASHBOARDPRESETS_CATEGORY");

            migrationBuilder.RenameColumn(
                name: "USER_ID",
                table: "AUDITLOGS",
                newName: "USERID");

            migrationBuilder.RenameColumn(
                name: "USER_AGENT",
                table: "AUDITLOGS",
                newName: "USERAGENT");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                table: "AUDITLOGS",
                newName: "TENANTID");

            migrationBuilder.RenameColumn(
                name: "STATUS_CODE",
                table: "AUDITLOGS",
                newName: "STATUSCODE");

            migrationBuilder.RenameColumn(
                name: "OLD_VALUES",
                table: "AUDITLOGS",
                newName: "OLDVALUES");

            migrationBuilder.RenameColumn(
                name: "NEW_VALUES",
                table: "AUDITLOGS",
                newName: "NEWVALUES");

            migrationBuilder.RenameColumn(
                name: "MODULE_TAG",
                table: "AUDITLOGS",
                newName: "MODULETAG");

            migrationBuilder.RenameColumn(
                name: "IS_SUCCESS",
                table: "AUDITLOGS",
                newName: "ISSUCCESS");

            migrationBuilder.RenameColumn(
                name: "IS_ADMIN",
                table: "AUDITLOGS",
                newName: "ISADMIN");

            migrationBuilder.RenameColumn(
                name: "IP_ADDRESS",
                table: "AUDITLOGS",
                newName: "IPADDRESS");

            migrationBuilder.RenameColumn(
                name: "HTTP_METHOD",
                table: "AUDITLOGS",
                newName: "HTTPMETHOD");

            migrationBuilder.RenameColumn(
                name: "EVENT_TYPE",
                table: "AUDITLOGS",
                newName: "EVENTTYPE");

            migrationBuilder.RenameColumn(
                name: "ERROR_MESSAGE",
                table: "AUDITLOGS",
                newName: "ERRORMESSAGE");

            migrationBuilder.RenameColumn(
                name: "ENTITY_TYPE",
                table: "AUDITLOGS",
                newName: "ENTITYTYPE");

            migrationBuilder.RenameColumn(
                name: "ENTITY_ID",
                table: "AUDITLOGS",
                newName: "ENTITYID");

            migrationBuilder.RenameColumn(
                name: "DURATION_MS",
                table: "AUDITLOGS",
                newName: "DURATIONMS");

            migrationBuilder.RenameColumn(
                name: "CORRELATION_ID",
                table: "AUDITLOGS",
                newName: "CORRELATIONID");

            migrationBuilder.RenameColumn(
                name: "CHANGED_PROPERTIES",
                table: "AUDITLOGS",
                newName: "CHANGEDPROPERTIES");

            migrationBuilder.RenameIndex(
                name: "IX_AUDIT_LOGS_USER_ID",
                table: "AUDITLOGS",
                newName: "IX_AUDITLOGS_USERID");

            migrationBuilder.RenameIndex(
                name: "IX_AUDIT_LOGS_TIMESTAMP",
                table: "AUDITLOGS",
                newName: "IX_AUDITLOGS_TIMESTAMP");

            migrationBuilder.RenameIndex(
                name: "IX_AUDIT_LOGS_TENANT_ID_TIMESTAMP",
                table: "AUDITLOGS",
                newName: "IX_AUDITLOGS_TENANTID_TIMESTAMP");

            migrationBuilder.RenameIndex(
                name: "IX_AUDIT_LOGS_TENANT_ID",
                table: "AUDITLOGS",
                newName: "IX_AUDITLOGS_TENANTID");

            migrationBuilder.RenameIndex(
                name: "IX_AUDIT_LOGS_EVENT_TYPE_TIMESTAMP",
                table: "AUDITLOGS",
                newName: "IX_AUDITLOGS_EVENTTYPE_TIMESTAMP");

            migrationBuilder.RenameIndex(
                name: "IX_AUDIT_LOGS_EVENT_TYPE",
                table: "AUDITLOGS",
                newName: "IX_AUDITLOGS_EVENTTYPE");

            migrationBuilder.RenameIndex(
                name: "IX_AUDIT_LOGS_ENDPOINT_TIMESTAMP",
                table: "AUDITLOGS",
                newName: "IX_AUDITLOGS_ENDPOINT_TIMESTAMP");

            migrationBuilder.RenameIndex(
                name: "IX_AUDIT_LOGS_CORRELATION_ID",
                table: "AUDITLOGS",
                newName: "IX_AUDITLOGS_CORRELATIONID");

            migrationBuilder.RenameColumn(
                name: "WORKSPACE_ID",
                table: "ADMINWORKSPACEPINS",
                newName: "WORKSPACEID");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                table: "ADMINWORKSPACEPINS",
                newName: "TENANTID");

            migrationBuilder.RenameColumn(
                name: "SORT_ORDER",
                table: "ADMINWORKSPACEPINS",
                newName: "SORTORDER");

            migrationBuilder.RenameColumn(
                name: "PINNED_AT",
                table: "ADMINWORKSPACEPINS",
                newName: "PINNEDAT");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "ADMINWORKSPACEPINS",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "ADMINWORKSPACEPINS",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "ADMINWORKSPACEPINS",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "ADMINWORKSPACEPINS",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "ADMINWORKSPACEPINS",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "ADMINWORKSPACEPINS",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "ADMINWORKSPACEPINS",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "ADMINWORKSPACEPINS",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "ADMIN_ID",
                table: "ADMINWORKSPACEPINS",
                newName: "ADMINID");

            migrationBuilder.RenameIndex(
                name: "IX_ADMIN_WORKSPACE_PINS_WORKSPACE_ID",
                table: "ADMINWORKSPACEPINS",
                newName: "IX_ADMINWORKSPACEPINS_WORKSPACEID");

            migrationBuilder.RenameIndex(
                name: "IX_ADMIN_WORKSPACE_PINS_ADMIN_ID_TENANT_ID",
                table: "ADMINWORKSPACEPINS",
                newName: "IX_ADMINWORKSPACEPINS_ADMINID_TENANTID");

            migrationBuilder.RenameColumn(
                name: "USER_GROUP_ID",
                table: "ADMINUSERGROUPS",
                newName: "USERGROUPID");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "ADMINUSERGROUPS",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "ADMINUSERGROUPS",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "ADMINUSERGROUPS",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "ADMINUSERGROUPS",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "ADMINUSERGROUPS",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "ADMINUSERGROUPS",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "ADMINUSERGROUPS",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "ADMINUSERGROUPS",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "ADMIN_ID",
                table: "ADMINUSERGROUPS",
                newName: "ADMINID");

            migrationBuilder.RenameIndex(
                name: "IX_ADMIN_USER_GROUPS_USER_GROUP_ID",
                table: "ADMINUSERGROUPS",
                newName: "IX_ADMINUSERGROUPS_USERGROUPID");

            migrationBuilder.RenameIndex(
                name: "IX_ADMIN_USER_GROUPS_IS_DELETED",
                table: "ADMINUSERGROUPS",
                newName: "IX_ADMINUSERGROUPS_ISDELETED");

            migrationBuilder.RenameIndex(
                name: "IX_ADMIN_USER_GROUPS_ADMIN_ID_USER_GROUP_ID",
                table: "ADMINUSERGROUPS",
                newName: "IX_ADMINUSERGROUPS_ADMINID_USERGROUPID");

            migrationBuilder.RenameIndex(
                name: "IX_ADMIN_USER_GROUPS_ADMIN_ID",
                table: "ADMINUSERGROUPS",
                newName: "IX_ADMINUSERGROUPS_ADMINID");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                table: "ADMINROLES",
                newName: "TENANTID");

            migrationBuilder.RenameColumn(
                name: "ROLE_ID",
                table: "ADMINROLES",
                newName: "ROLEID");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "ADMINROLES",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "ADMINROLES",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "ADMINROLES",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "ADMINROLES",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "INHERIT_TO_CHILDREN",
                table: "ADMINROLES",
                newName: "INHERITTOCHILDREN");

            migrationBuilder.RenameColumn(
                name: "EXPIRES_AT",
                table: "ADMINROLES",
                newName: "EXPIRESAT");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "ADMINROLES",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "ADMINROLES",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "ADMINROLES",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "ADMINROLES",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "ASSIGNED_BY",
                table: "ADMINROLES",
                newName: "ASSIGNEDBY");

            migrationBuilder.RenameColumn(
                name: "ADMIN_ID",
                table: "ADMINROLES",
                newName: "ADMINID");

            migrationBuilder.RenameIndex(
                name: "IX_ADMIN_ROLES_TENANT_ID",
                table: "ADMINROLES",
                newName: "IX_ADMINROLES_TENANTID");

            migrationBuilder.RenameIndex(
                name: "IX_ADMIN_ROLES_ROLE_ID",
                table: "ADMINROLES",
                newName: "IX_ADMINROLES_ROLEID");

            migrationBuilder.RenameIndex(
                name: "IX_ADMIN_ROLES_IS_DELETED",
                table: "ADMINROLES",
                newName: "IX_ADMINROLES_ISDELETED");

            migrationBuilder.RenameIndex(
                name: "IX_ADMIN_ROLES_EXPIRES_AT",
                table: "ADMINROLES",
                newName: "IX_ADMINROLES_EXPIRESAT");

            migrationBuilder.RenameIndex(
                name: "IX_ADMIN_ROLES_ADMIN_ID",
                table: "ADMINROLES",
                newName: "IX_ADMINROLES_ADMINID");

            migrationBuilder.RenameColumn(
                name: "SIGNATURE_COUNTER",
                table: "ADMINPASSKEYS",
                newName: "SIGNATURECOUNTER");

            migrationBuilder.RenameColumn(
                name: "PUBLIC_KEY",
                table: "ADMINPASSKEYS",
                newName: "PUBLICKEY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "ADMINPASSKEYS",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "ADMINPASSKEYS",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "LAST_USED_AT",
                table: "ADMINPASSKEYS",
                newName: "LASTUSEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_DISCOVERABLE",
                table: "ADMINPASSKEYS",
                newName: "ISDISCOVERABLE");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "ADMINPASSKEYS",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "ADMINPASSKEYS",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "DEVICE_NAME",
                table: "ADMINPASSKEYS",
                newName: "DEVICENAME");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "ADMINPASSKEYS",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "ADMINPASSKEYS",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREDENTIAL_ID",
                table: "ADMINPASSKEYS",
                newName: "CREDENTIALID");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "ADMINPASSKEYS",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "ADMINPASSKEYS",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "ATTESTATION_TYPE",
                table: "ADMINPASSKEYS",
                newName: "ATTESTATIONTYPE");

            migrationBuilder.RenameColumn(
                name: "ADMIN_ID",
                table: "ADMINPASSKEYS",
                newName: "ADMINID");

            migrationBuilder.RenameIndex(
                name: "IX_ADMIN_PASSKEYS_CREDENTIAL_ID",
                table: "ADMINPASSKEYS",
                newName: "IX_ADMINPASSKEYS_CREDENTIALID");

            migrationBuilder.RenameIndex(
                name: "IX_ADMIN_PASSKEYS_ADMIN_ID",
                table: "ADMINPASSKEYS",
                newName: "IX_ADMINPASSKEYS_ADMINID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_WEBAUTHNCHALLENGES",
                table: "WEBAUTHNCHALLENGES",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_USERNOTIFICATIONS",
                table: "USERNOTIFICATIONS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_USERGROUPS",
                table: "USERGROUPS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_USERGROUPROLES",
                table: "USERGROUPROLES",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_USERGROUPRESTRICTIONS",
                table: "USERGROUPRESTRICTIONS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_THEMEAPPLYLOGS",
                table: "THEMEAPPLYLOGS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_TENANTTHEMEFAVORITES",
                table: "TENANTTHEMEFAVORITES",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_TENANTSETTINGS",
                table: "TENANTSETTINGS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_TENANTPERMISSIONS",
                table: "TENANTPERMISSIONS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_TENANTMENUOVERRIDES",
                table: "TENANTMENUOVERRIDES",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_TENANTMEMBERSHIPS",
                table: "TENANTMEMBERSHIPS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_TENANTDOMAINS",
                table: "TENANTDOMAINS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_SYSTEMSETTINGS",
                table: "SYSTEMSETTINGS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_SIGNUPSESSIONS",
                table: "SIGNUPSESSIONS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_SETTINGSAUDITLOGS",
                table: "SETTINGSAUDITLOGS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_SCOPEGRANTS",
                table: "SCOPEGRANTS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_ROLEPERMISSIONS",
                table: "ROLEPERMISSIONS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_ROLEMENUITEMS",
                table: "ROLEMENUITEMS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_REFRESHTOKENS",
                table: "REFRESHTOKENS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_QRLOGINSESSIONS",
                table: "QRLOGINSESSIONS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_OUTBOXMESSAGES",
                table: "OUTBOXMESSAGES",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_OTPCODES",
                table: "OTPCODES",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_OAUTHAPPLICATIONS",
                table: "OAUTHAPPLICATIONS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_NOTIFICATIONPREFERENCES",
                table: "NOTIFICATIONPREFERENCES",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_MENUITEMS",
                table: "MENUITEMS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_LOGINTHEMES",
                table: "LOGINTHEMES",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_LOGINTHEMEPURCHASES",
                table: "LOGINTHEMEPURCHASES",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_INBOXMESSAGES",
                table: "INBOXMESSAGES",
                columns: new[] { "EVENTID", "HANDLERNAME" });

            migrationBuilder.AddPrimaryKey(
                name: "PK_IDENTITYPROVIDERS",
                table: "IDENTITYPROVIDERS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_EXTERNALLOGINS",
                table: "EXTERNALLOGINS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_DEVICEREGISTRATIONS",
                table: "DEVICEREGISTRATIONS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_DASHBOARDPRESETS",
                table: "DASHBOARDPRESETS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_AUDITLOGS",
                table: "AUDITLOGS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_ADMINWORKSPACEPINS",
                table: "ADMINWORKSPACEPINS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_ADMINUSERGROUPS",
                table: "ADMINUSERGROUPS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_ADMINROLES",
                table: "ADMINROLES",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_ADMINPASSKEYS",
                table: "ADMINPASSKEYS",
                column: "ID");

            migrationBuilder.CreateIndex(
                name: "IX_ROLES_CODE_TENANTID",
                table: "ROLES",
                columns: new[] { "CODE", "TENANTID" },
                unique: true,
                filter: "\"TENANTID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ADMINS_TENANTID_EMAIL",
                table: "ADMINS",
                columns: new[] { "TENANTID", "EMAIL" },
                unique: true,
                filter: "\"TENANTID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_USERGROUPS_TENANTID_CODE",
                table: "USERGROUPS",
                columns: new[] { "TENANTID", "CODE" },
                unique: true,
                filter: "\"TENANTID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_TENANTMENUOVERRIDES_MENUITEMID_TENANTID_ADMINID",
                table: "TENANTMENUOVERRIDES",
                columns: new[] { "MENUITEMID", "TENANTID", "ADMINID" },
                unique: true,
                filter: "\"TENANTID\" IS NOT NULL AND \"ADMINID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_IDENTITYPROVIDERS_SLUG_TENANTID",
                table: "IDENTITYPROVIDERS",
                columns: new[] { "SLUG", "TENANTID" },
                unique: true,
                filter: "\"TENANTID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ADMINWORKSPACEPINS_ADMINID_TENANTID_WORKSPACEID",
                table: "ADMINWORKSPACEPINS",
                columns: new[] { "ADMINID", "TENANTID", "WORKSPACEID" },
                unique: true,
                filter: "\"TENANTID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ADMINROLES_ADMINID_ROLEID_TENANTID",
                table: "ADMINROLES",
                columns: new[] { "ADMINID", "ROLEID", "TENANTID" },
                unique: true,
                filter: "\"TENANTID\" IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_ADMINPASSKEYS_ADMINS_ADMINID",
                table: "ADMINPASSKEYS",
                column: "ADMINID",
                principalTable: "ADMINS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_ADMINROLES_ADMINS_ADMINID",
                table: "ADMINROLES",
                column: "ADMINID",
                principalTable: "ADMINS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_ADMINROLES_ROLES_ROLEID",
                table: "ADMINROLES",
                column: "ROLEID",
                principalTable: "ROLES",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_ADMINROLES_TENANTS_TENANTID",
                table: "ADMINROLES",
                column: "TENANTID",
                principalTable: "TENANTS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ADMINS_TENANTS_TENANTID",
                table: "ADMINS",
                column: "TENANTID",
                principalTable: "TENANTS",
                principalColumn: "ID");

            migrationBuilder.AddForeignKey(
                name: "FK_ADMINUSERGROUPS_ADMINS_ADMINID",
                table: "ADMINUSERGROUPS",
                column: "ADMINID",
                principalTable: "ADMINS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_ADMINUSERGROUPS_USERGROUPS_USERGROUPID",
                table: "ADMINUSERGROUPS",
                column: "USERGROUPID",
                principalTable: "USERGROUPS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_ADMINWORKSPACEPINS_ADMINS_ADMINID",
                table: "ADMINWORKSPACEPINS",
                column: "ADMINID",
                principalTable: "ADMINS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_ADMINWORKSPACEPINS_WORKSPACES_WORKSPACEID",
                table: "ADMINWORKSPACEPINS",
                column: "WORKSPACEID",
                principalTable: "WORKSPACES",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_DASHBOARDPRESETS_TENANTS_TENANTID",
                table: "DASHBOARDPRESETS",
                column: "TENANTID",
                principalTable: "TENANTS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_DEVICEREGISTRATIONS_ADMINS_ADMINID",
                table: "DEVICEREGISTRATIONS",
                column: "ADMINID",
                principalTable: "ADMINS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_DEVICEREGISTRATIONS_USERS_USERID",
                table: "DEVICEREGISTRATIONS",
                column: "USERID",
                principalTable: "USERS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_EXTERNALLOGINS_ADMINS_ADMINID",
                table: "EXTERNALLOGINS",
                column: "ADMINID",
                principalTable: "ADMINS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_EXTERNALLOGINS_IDENTITYPROVIDERS_IDENTITYPROVIDERID",
                table: "EXTERNALLOGINS",
                column: "IDENTITYPROVIDERID",
                principalTable: "IDENTITYPROVIDERS",
                principalColumn: "ID",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_EXTERNALLOGINS_USERS_USERID",
                table: "EXTERNALLOGINS",
                column: "USERID",
                principalTable: "USERS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_IDENTITYPROVIDERS_TENANTS_TENANTID",
                table: "IDENTITYPROVIDERS",
                column: "TENANTID",
                principalTable: "TENANTS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_LOGINTHEMEPURCHASES_LOGINTHEMES_LOGINTHEMEID",
                table: "LOGINTHEMEPURCHASES",
                column: "LOGINTHEMEID",
                principalTable: "LOGINTHEMES",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_MENUITEMS_MENUITEMS_PARENTMENUITEMID",
                table: "MENUITEMS",
                column: "PARENTMENUITEMID",
                principalTable: "MENUITEMS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_MENUITEMS_WORKSPACES_WORKSPACEID",
                table: "MENUITEMS",
                column: "WORKSPACEID",
                principalTable: "WORKSPACES",
                principalColumn: "ID",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_OAUTHAPPLICATIONS_TENANTS_TENANTID",
                table: "OAUTHAPPLICATIONS",
                column: "TENANTID",
                principalTable: "TENANTS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_OTPCODES_ADMINS_ADMINID",
                table: "OTPCODES",
                column: "ADMINID",
                principalTable: "ADMINS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_OTPCODES_USERS_USERID",
                table: "OTPCODES",
                column: "USERID",
                principalTable: "USERS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_QRLOGINSESSIONS_ADMINS_APPROVEDBYADMINID",
                table: "QRLOGINSESSIONS",
                column: "APPROVEDBYADMINID",
                principalTable: "ADMINS",
                principalColumn: "ID",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_REFRESHTOKENS_ADMINS_ADMINID",
                table: "REFRESHTOKENS",
                column: "ADMINID",
                principalTable: "ADMINS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_REFRESHTOKENS_USERS_USERID",
                table: "REFRESHTOKENS",
                column: "USERID",
                principalTable: "USERS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_ROLEMENUITEMS_MENUITEMS_MENUITEMID",
                table: "ROLEMENUITEMS",
                column: "MENUITEMID",
                principalTable: "MENUITEMS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_ROLEMENUITEMS_ROLES_ROLEID",
                table: "ROLEMENUITEMS",
                column: "ROLEID",
                principalTable: "ROLES",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_ROLEPERMISSIONS_PERMISSIONS_PERMISSIONID",
                table: "ROLEPERMISSIONS",
                column: "PERMISSIONID",
                principalTable: "PERMISSIONS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_ROLEPERMISSIONS_ROLES_ROLEID",
                table: "ROLEPERMISSIONS",
                column: "ROLEID",
                principalTable: "ROLES",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_ROLES_TENANTS_TENANTID",
                table: "ROLES",
                column: "TENANTID",
                principalTable: "TENANTS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SCOPEGRANTS_ADMINS_ADMINID",
                table: "SCOPEGRANTS",
                column: "ADMINID",
                principalTable: "ADMINS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_SCOPEGRANTS_PERMISSIONS_PERMISSIONID",
                table: "SCOPEGRANTS",
                column: "PERMISSIONID",
                principalTable: "PERMISSIONS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_SETTINGSAUDITLOGS_ADMINS_CHANGEDBYADMINID",
                table: "SETTINGSAUDITLOGS",
                column: "CHANGEDBYADMINID",
                principalTable: "ADMINS",
                principalColumn: "ID");

            migrationBuilder.AddForeignKey(
                name: "FK_SETTINGSAUDITLOGS_TENANTS_TENANTID",
                table: "SETTINGSAUDITLOGS",
                column: "TENANTID",
                principalTable: "TENANTS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_TENANTDOMAINS_TENANTS_TENANTID",
                table: "TENANTDOMAINS",
                column: "TENANTID",
                principalTable: "TENANTS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_TENANTMEMBERSHIPS_ADMINS_ADMINID",
                table: "TENANTMEMBERSHIPS",
                column: "ADMINID",
                principalTable: "ADMINS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_TENANTMEMBERSHIPS_TENANTS_MEMBERTENANTID",
                table: "TENANTMEMBERSHIPS",
                column: "MEMBERTENANTID",
                principalTable: "TENANTS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_TENANTMENUOVERRIDES_MENUITEMS_MENUITEMID",
                table: "TENANTMENUOVERRIDES",
                column: "MENUITEMID",
                principalTable: "MENUITEMS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_TENANTPERMISSIONS_PERMISSIONS_PERMISSIONID",
                table: "TENANTPERMISSIONS",
                column: "PERMISSIONID",
                principalTable: "PERMISSIONS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_TENANTPERMISSIONS_TENANTS_TENANTID",
                table: "TENANTPERMISSIONS",
                column: "TENANTID",
                principalTable: "TENANTS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_TENANTS_TENANTS_PARENTTENANTID",
                table: "TENANTS",
                column: "PARENTTENANTID",
                principalTable: "TENANTS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_TENANTSETTINGS_TENANTS_TENANTID",
                table: "TENANTSETTINGS",
                column: "TENANTID",
                principalTable: "TENANTS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_TENANTTHEMEFAVORITES_ADMINS_ADMINID",
                table: "TENANTTHEMEFAVORITES",
                column: "ADMINID",
                principalTable: "ADMINS",
                principalColumn: "ID");

            migrationBuilder.AddForeignKey(
                name: "FK_TENANTTHEMEFAVORITES_LOGINTHEMES_LOGINTHEMEID",
                table: "TENANTTHEMEFAVORITES",
                column: "LOGINTHEMEID",
                principalTable: "LOGINTHEMES",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_TENANTTHEMEFAVORITES_TENANTS_TENANTID",
                table: "TENANTTHEMEFAVORITES",
                column: "TENANTID",
                principalTable: "TENANTS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_THEMEAPPLYLOGS_ADMINS_ADMINID",
                table: "THEMEAPPLYLOGS",
                column: "ADMINID",
                principalTable: "ADMINS",
                principalColumn: "ID");

            migrationBuilder.AddForeignKey(
                name: "FK_THEMEAPPLYLOGS_LOGINTHEMES_LOGINTHEMEID",
                table: "THEMEAPPLYLOGS",
                column: "LOGINTHEMEID",
                principalTable: "LOGINTHEMES",
                principalColumn: "ID");

            migrationBuilder.AddForeignKey(
                name: "FK_THEMEAPPLYLOGS_TENANTS_TENANTID",
                table: "THEMEAPPLYLOGS",
                column: "TENANTID",
                principalTable: "TENANTS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_USERGROUPRESTRICTIONS_USERGROUPS_USERGROUPID",
                table: "USERGROUPRESTRICTIONS",
                column: "USERGROUPID",
                principalTable: "USERGROUPS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_USERGROUPROLES_ROLES_ROLEID",
                table: "USERGROUPROLES",
                column: "ROLEID",
                principalTable: "ROLES",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_USERGROUPROLES_USERGROUPS_USERGROUPID",
                table: "USERGROUPROLES",
                column: "USERGROUPID",
                principalTable: "USERGROUPS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_USERGROUPS_TENANTS_TENANTID",
                table: "USERGROUPS",
                column: "TENANTID",
                principalTable: "TENANTS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_USERS_TENANTS_TENANTID",
                table: "USERS",
                column: "TENANTID",
                principalTable: "TENANTS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_WEBAUTHNCHALLENGES_ADMINS_ADMINID",
                table: "WEBAUTHNCHALLENGES",
                column: "ADMINID",
                principalTable: "ADMINS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
