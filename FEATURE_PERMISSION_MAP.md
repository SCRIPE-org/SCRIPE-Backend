# Feature → Permission Mapping Reference

> **Source of truth**: This document maps edition **Features** (from `FeatureSeeder`) to the **Permissions** (from `PermissionSeeder`) that become available when those features are enabled.
>
> When an edition is assigned to a tenant, the `SubscriptionChangedEvent` handler:
> 1. Reads the edition's features and finds which **modules** are enabled (features with value `"true"`)
> 2. Extracts the module name from the feature name's first segment (e.g., `Identity.Admins.Enabled` → module `Identity`)
> 3. Calls `SyncPermissionsForModulesAsync` which grants all permissions tagged with that `RequiredModule`
> 4. Auto-syncs the tenant's super admin role to have ALL granted permissions

---

## Module → Permission Mapping

### Module: `Identity` (default)

All permissions below have `RequiredModule = "Identity"`. They are granted when **any** `Identity.*` feature has value `"true"`.

| Category | Permission Code | Display Name (EN) | Display Name (AR) |
|----------|----------------|-------------------|-------------------|
| **Admin Management** | `admins.view` | View Admins | عرض المشرفين |
| | `admins.view_details` | View Admin Details | عرض تفاصيل المشرف |
| | `admins.create` | Create Admin | إنشاء مشرف |
| | `admins.update` | Update Admin | تعديل المشرف |
| | `admins.delete` | Delete Admin | حذف المشرف |
| | `admins.assign_roles` | Assign Roles | تعيين الأدوار |
| | `admins.reset_password` | Reset Password | إعادة تعيين كلمة المرور |
| | `admins.bulk_activate` | Bulk Activate | تفعيل بالجملة |
| | `admins.bulk_deactivate` | Bulk Deactivate | إلغاء التفعيل بالجملة |
| | `admins.bulk_delete` | Bulk Delete | حذف بالجملة |
| | `admins.impersonate` | Impersonate Admin | انتحال صفة مشرف |
| | `admins.transfer` | Transfer Admin | نقل مشرف |
| **Role Management** | `roles.view` | View Roles | عرض الأدوار |
| | `roles.create` | Create Role | إنشاء دور |
| | `roles.update` | Update Role | تعديل الدور |
| | `roles.delete` | Delete Role | حذف الدور |
| | `roles.manage_permissions` | Manage Permissions | إدارة الصلاحيات |
| | `roles.clone` | Clone Role | نسخ دور |
| **User Group Management** | `user_groups.view` | View User Groups | عرض مجموعات المستخدمين |
| | `user_groups.create` | Create User Group | إنشاء مجموعة مستخدمين |
| | `user_groups.update` | Update User Group | تعديل مجموعة المستخدمين |
| | `user_groups.delete` | Delete User Group | حذف مجموعة المستخدمين |
| **Permission Management** | `permissions.view` | View Permissions | عرض الصلاحيات |
| **Tenant Management** | `tenants.view` | View Tenants | عرض المستأجرين |
| | `tenants.view_details` | View Tenant Details | عرض تفاصيل المستأجر |
| | `tenants.view_subTenants` | View Sub-Tenants | عرض المستأجرين الفرعيين |
| | `tenants.drill_down` | Drill Down | الدخول للمستأجر |
| | `tenants.view_admins` | View Tenant Admins | عرض مشرفي المستأجر |
| | `tenants.view_roles` | View Tenant Roles | عرض أدوار المستأجر |
| | `tenants.create` | Create Tenant | إنشاء مستأجر |
| | `tenants.update` | Update Tenant | تعديل المستأجر |
| | `tenants.delete` | Delete Tenant | حذف المستأجر |
| | `tenants.cascade_delete` | Cascade Delete Tenant | حذف متتالي للمستأجر |
| | `tenants.manage_quotas` | Manage Quotas | إدارة الحصص |
| | `tenants.manage_settings` | Manage Settings | إدارة الإعدادات |
| **Menu Management** | `menus.view` | View Menus | عرض القوائم |
| | `menus.create` | Create Menu | إنشاء قائمة |
| | `menus.update` | Update Menu | تعديل القائمة |
| | `menus.delete` | Delete Menu | حذف القائمة |
| | `menus.manage_links` | Manage Link Pages | إدارة صفحات الروابط |
| | `menus.customize` | Customize Own Menu | تخصيص القائمة الخاصة |
| | `menus.customize_tenant` | Customize Tenant Menu | تخصيص قائمة المستأجر |
| **Audit Management** | `audit.view` | View Audit Logs | عرض سجلات التدقيق |
| | `audit.export` | Export Audit Logs | تصدير سجلات التدقيق |
| | `audit.view_children` | View Children Audit | عرض تدقيق الأبناء |
| | `audit.export_pdf` | Export Audit PDF | تصدير تدقيق PDF |
| **Dashboard** | `dashboard.view` | View Dashboard | عرض لوحة التحكم |
| | `dashboard.view_system` | View System Dashboard | عرض لوحة التحكم الشاملة |
| **Security Monitoring** | `security.view` | View Security Dashboard | عرض لوحة الأمان |
| | `security.manage_settings` | Manage Security Settings | إدارة إعدادات الأمان |
| **Analytics** | `analytics.view` | View Analytics | عرض التحليلات |
| | `analytics.view_children` | View Children Analytics | عرض تحليلات الأبناء |
| | `analytics.export` | Export Analytics | تصدير التحليلات |
| **System Management** | `system.impersonate` | System Impersonation | انتحال صفة النظام |
| | `system.manage_settings` | System Settings | إعدادات النظام |
| **Tenant Settings** | `tenant_settings.view` | View Tenant Settings | عرض إعدادات المستأجر |
| | `tenant_settings.update` | Update Tenant Settings | تعديل إعدادات المستأجر |
| **Recycle Bin** | `recycle_bin.view` | View Recycle Bin | عرض سلة المحذوفات |
| | `recycle_bin.restore` | Restore Deleted Items | استعادة العناصر المحذوفة |

**Total: 55 Identity permissions**

---

### Module: `Communication`

These permissions require `RequiredModule = "Communication"`. They are granted when any `Communication.*` feature has value `"true"`.

| Category | Permission Code | Display Name (EN) | Display Name (AR) |
|----------|----------------|-------------------|-------------------|
| **Notification Management** | `notifications.view` | View Notifications | عرض الإشعارات |
| | `notifications.create` | Send Notifications | إرسال الإشعارات |
| | `notifications.update` | Update Notifications | تحديث الإشعارات |
| | `notifications.delete` | Delete Notifications | حذف الإشعارات |
| **Messaging** | `message-templates.view` | View Templates | عرض القوالب |
| | `message-templates.create` | Create Template | إنشاء قالب |
| | `message-templates.update` | Update Template | تعديل قالب |
| | `message-templates.delete` | Delete Template | حذف قالب |
| | `emails.view` | View Emails | عرض الرسائل |
| | `emails.create` | Send Email | إرسال بريد إلكتروني |
| **Webhooks** | `webhooks.view` | View Webhooks | عرض الويب هوك |
| | `webhooks.create` | Create Webhook | إنشاء ويب هوك |
| | `webhooks.update` | Update Webhook | تعديل ويب هوك |
| | `webhooks.delete` | Delete Webhook | حذف ويب هوك |

**Total: 14 Communication permissions**

---

### Module: `Entitlements`

These permissions require `RequiredModule = "Entitlements"`. They are granted when any `Entitlements.*` feature has value `"true"`.

| Category | Permission Code | Display Name (EN) | Display Name (AR) |
|----------|----------------|-------------------|-------------------|
| **Feature Management** | `features.view` | View Features | عرض Features |
| | `features.create` | Create Feature | إنشاء Feature |
| | `features.update` | Update Feature | تعديل Feature |
| | `features.delete` | Delete Feature | حذف Feature |
| | `features.override` | Override Features | تجاوز الميزات |
| | `features.resolve` | Resolve Features | حساب الميزات |
| **Edition Management** | `editions.view` | View Editions | عرض الإصدارات |
| | `editions.create` | Create Edition | إنشاء إصدار |
| | `editions.update` | Update Edition | تعديل إصدار |
| | `editions.delete` | Delete Edition | حذف إصدار |
| | `editions.assign` | Assign Edition | تعيين إصدار |
| **Bundle Management** | `bundles.view` | View Bundles | عرض الحزم |
| | `bundles.view_details` | View Bundle Details | عرض تفاصيل الحزمة |
| | `bundles.create` | Create Bundle | إنشاء حزمة |
| | `bundles.update` | Update Bundle | تعديل الحزمة |
| | `bundles.delete` | Delete Bundle | حذف الحزمة |

**Total: 16 Entitlements permissions**

---

## Feature → Module Activation Map

The `SyncPermissionsForModulesAsync` extracts the module name from the **first segment** of each feature name. A module is considered **enabled** if ANY of its features has value `"true"`.

| Feature Name | Module Extracted | When `"true"`, Grants Permissions From |
|-------------|-----------------|---------------------------------------|
| `Identity.Admins.Enabled` | `Identity` | All 55 Identity permissions |
| `Identity.Users.Enabled` | `Identity` | (same — module-level) |
| `Identity.Roles.Enabled` | `Identity` | (same) |
| `Identity.UserGroups.Enabled` | `Identity` | (same) |
| `Identity.*` (any) | `Identity` | (same) |
| `Communication.Enabled` | `Communication` | All 14 Communication permissions |
| `Communication.EmailTemplates.Enabled` | `Communication` | (same) |
| `Communication.Webhooks.Enabled` | `Communication` | (same) |
| `Communication.*` (any) | `Communication` | (same) |
| `Entitlements.Enabled` | `Entitlements` | All 16 Entitlements permissions |
| `Entitlements.Editions.Enabled` | `Entitlements` | (same) |
| `Entitlements.*` (any) | `Entitlements` | (same) |

> **Note**: `Tenancy.*` and `Media.*` features do NOT have their own permissions module — tenancy and media management are bundled under `Identity` permissions (e.g., `tenants.*`).

---

## Edition Tier Summary

| Module | Free (permissions granted) | Standard | Enterprise |
|--------|--------------------------|----------|------------|
| **Identity** | ✅ 55 | ✅ 55 | ✅ 55 |
| **Communication** | ❌ 0 | ✅ 14 | ✅ 14 |
| **Entitlements** | ❌ 0 | ❌ 0 | ✅ 16 |
| **Total** | **55** | **69** | **85** |

> Free edition has `Identity.Admins.Enabled = "true"` which activates the `Identity` module → all 55 Identity permissions are granted.
> Communication and Entitlements modules are controlled by their `*.Enabled` features.
