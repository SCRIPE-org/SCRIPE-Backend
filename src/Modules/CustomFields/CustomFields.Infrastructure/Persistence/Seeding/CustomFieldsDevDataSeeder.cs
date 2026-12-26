using Core.Infrastructure.Architecture;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CustomFields.Infrastructure.Persistence.Seeding;

/// <summary>
/// Development data seeder for CustomFields module.
/// Seeds field groups, option sets, custom field definitions, and extensible entity values
/// for sports parties, venue facilities, CRM, and B2B Admin dossiers across multi-tenant test scenarios.
/// </summary>
public class CustomFieldsDevDataSeeder : IModuleDevDataSeeder
{
    public string ModuleName => "CustomFields";
    public int Order => 60;

    public async Task SeedDevAsync(IServiceProvider serviceProvider, CancellationToken ct = default)
    {
        var logger = serviceProvider
            .GetRequiredService<ILoggerFactory>()
            .CreateLogger("CustomFieldsDevDataSeeder");
        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<CustomFieldsDbContext>();

        logger.LogInformation("🌱 Seeding CustomFields development test data...");

        var utcNow = DateTime.UtcNow;

        // ── 1. Extensible Entity Types (Platform Registry) ──
        var existingTypes = await context
            .ExtensibleEntityTypes.IgnoreQueryFilters()
            .Select(t => t.Key)
            .ToListAsync(ct);

        var extensibleTypes = new List<ExtensibleEntityType>
        {
            new()
            {
                Id = Guid.NewGuid(),
                Key = "identity.user",
                OwningModule = "Identity",
                DisplayNameEn = "User",
                DisplayNameAr = "المستخدم",
                PermissionResource = "users",
                HasFrontendScreen = true,
                CreatedAt = utcNow,
            },
            new()
            {
                Id = Guid.NewGuid(),
                Key = "contacts.person",
                OwningModule = "Contacts",
                DisplayNameEn = "Person",
                DisplayNameAr = "شخص",
                PermissionResource = "contacts",
                HasFrontendScreen = true,
                CreatedAt = utcNow,
            },
            new()
            {
                Id = Guid.NewGuid(),
                Key = "venue.facility",
                OwningModule = "Venue",
                DisplayNameEn = "Facility",
                DisplayNameAr = "منشأة",
                PermissionResource = "venues",
                HasFrontendScreen = true,
                CreatedAt = utcNow,
            },
            new()
            {
                Id = Guid.NewGuid(),
                Key = "crm.lead",
                OwningModule = "CRM",
                DisplayNameEn = "Lead",
                DisplayNameAr = "العميل المحتمل",
                PermissionResource = "crm.leads",
                HasFrontendScreen = true,
                CreatedAt = utcNow,
            },
            new()
            {
                Id = Guid.NewGuid(),
                Key = "crm.account",
                OwningModule = "CRM",
                DisplayNameEn = "Account",
                DisplayNameAr = "الحساب التجاري",
                PermissionResource = "crm.accounts",
                HasFrontendScreen = true,
                CreatedAt = utcNow,
            },
            new()
            {
                Id = Guid.NewGuid(),
                Key = "crm.contact",
                OwningModule = "CRM",
                DisplayNameEn = "Contact",
                DisplayNameAr = "جهة الاتصال",
                PermissionResource = "crm.contacts",
                HasFrontendScreen = true,
                CreatedAt = utcNow,
            },
            new()
            {
                Id = Guid.NewGuid(),
                Key = "crm.opportunity",
                OwningModule = "CRM",
                DisplayNameEn = "Opportunity",
                DisplayNameAr = "الفرصة البيعية",
                PermissionResource = "crm.opportunities",
                HasFrontendScreen = true,
                CreatedAt = utcNow,
            },
        };

        foreach (var t in extensibleTypes.Where(t => !existingTypes.Contains(t.Key)))
        {
            context.ExtensibleEntityTypes.Add(t);
        }

        // ── 2. Field Groups (Platform Global) ──
        var existingGroups = await context
            .FieldGroups.IgnoreQueryFilters()
            .Where(g => g.TenantId == null)
            .ToListAsync(ct);

        var adminDossierGroup = existingGroups.FirstOrDefault(g =>
            g.StableKey == "b2b_admin_dossier"
        );
        if (adminDossierGroup == null)
        {
            adminDossierGroup = new FieldGroup
            {
                Id = Guid.NewGuid(),
                TenantId = null,
                EntityTypeKey = "identity.user",
                StableKey = "b2b_admin_dossier",
                LabelEn = "B2B Executive Governance",
                LabelAr = "الحوكمة التنفيذية",
                SortOrder = 1,
                CreatedAt = utcNow,
            };
            context.FieldGroups.Add(adminDossierGroup);
        }

        var athleticGroup = existingGroups.FirstOrDefault(g => g.StableKey == "athletic_profile");
        if (athleticGroup == null)
        {
            athleticGroup = new FieldGroup
            {
                Id = Guid.NewGuid(),
                TenantId = null,
                EntityTypeKey = "contacts.person",
                StableKey = "athletic_profile",
                LabelEn = "Athletic Profile",
                LabelAr = "الملف الرياضي",
                SortOrder = 1,
                CreatedAt = utcNow,
            };
            context.FieldGroups.Add(athleticGroup);
        }

        var medicalGroup = existingGroups.FirstOrDefault(g => g.StableKey == "medical_safety");
        if (medicalGroup == null)
        {
            medicalGroup = new FieldGroup
            {
                Id = Guid.NewGuid(),
                TenantId = null,
                EntityTypeKey = "contacts.person",
                StableKey = "medical_safety",
                LabelEn = "Medical & Safety",
                LabelAr = "الطبية والسلامة",
                SortOrder = 2,
                CreatedAt = utcNow,
            };
            context.FieldGroups.Add(medicalGroup);
        }

        var facilityGroup = existingGroups.FirstOrDefault(g => g.StableKey == "facility_specs");
        if (facilityGroup == null)
        {
            facilityGroup = new FieldGroup
            {
                Id = Guid.NewGuid(),
                TenantId = null,
                EntityTypeKey = "venue.facility",
                StableKey = "facility_specs",
                LabelEn = "Facility Technical Specs",
                LabelAr = "المواصفات الفنية للمنشأة",
                SortOrder = 1,
                CreatedAt = utcNow,
            };
            context.FieldGroups.Add(facilityGroup);
        }

        var crmAccountGroup = existingGroups.FirstOrDefault(g =>
            g.StableKey == "crm_account_commercial"
        );
        if (crmAccountGroup == null)
        {
            crmAccountGroup = new FieldGroup
            {
                Id = Guid.NewGuid(),
                TenantId = null,
                EntityTypeKey = "crm.account",
                StableKey = "crm_account_commercial",
                LabelEn = "Commercial Sponsorship Profile",
                LabelAr = "ملف الرعاية التجارية",
                SortOrder = 1,
                CreatedAt = utcNow,
            };
            context.FieldGroups.Add(crmAccountGroup);
        }

        var crmContactGroup = existingGroups.FirstOrDefault(g =>
            g.StableKey == "crm_contact_preferences"
        );
        if (crmContactGroup == null)
        {
            crmContactGroup = new FieldGroup
            {
                Id = Guid.NewGuid(),
                TenantId = null,
                EntityTypeKey = "crm.contact",
                StableKey = "crm_contact_preferences",
                LabelEn = "Stakeholder Engagement",
                LabelAr = "تواصل أصحاب المصلحة",
                SortOrder = 1,
                CreatedAt = utcNow,
            };
            context.FieldGroups.Add(crmContactGroup);
        }

        var crmLeadGroup = existingGroups.FirstOrDefault(g =>
            g.StableKey == "crm_lead_attribution"
        );
        if (crmLeadGroup == null)
        {
            crmLeadGroup = new FieldGroup
            {
                Id = Guid.NewGuid(),
                TenantId = null,
                EntityTypeKey = "crm.lead",
                StableKey = "crm_lead_attribution",
                LabelEn = "Campaign Attribution",
                LabelAr = "مصدر الحملة التسويقية",
                SortOrder = 1,
                CreatedAt = utcNow,
            };
            context.FieldGroups.Add(crmLeadGroup);
        }

        var crmOpportunityGroup = existingGroups.FirstOrDefault(g =>
            g.StableKey == "crm_opportunity_governance"
        );
        if (crmOpportunityGroup == null)
        {
            crmOpportunityGroup = new FieldGroup
            {
                Id = Guid.NewGuid(),
                TenantId = null,
                EntityTypeKey = "crm.opportunity",
                StableKey = "crm_opportunity_governance",
                LabelEn = "Deal Governance & Terms",
                LabelAr = "حوكمة وشروط الصفقة",
                SortOrder = 1,
                CreatedAt = utcNow,
            };
            context.FieldGroups.Add(crmOpportunityGroup);
        }

        // ── 3. Option Sets ──
        var positionSet = await context
            .OptionSets.IgnoreQueryFilters()
            .FirstOrDefaultAsync(s => s.TenantId == null && s.StableKey == "player_position", ct);

        if (positionSet == null)
        {
            positionSet = new OptionSet
            {
                Id = Guid.NewGuid(),
                TenantId = null,
                StableKey = "player_position",
                LabelEn = "Playing Position",
                LabelAr = "مركز اللعب",
                IsSystemManaged = false,
                CreatedAt = utcNow,
            };
            context.OptionSets.Add(positionSet);

            var positionVersion = new OptionSetVersion
            {
                Id = Guid.NewGuid(),
                TenantId = null,
                OptionSetId = positionSet.Id,
                VersionNumber = 1,
                Status = FieldVersionStatus.Published,
                PublishedAtUtc = utcNow,
                CreatedAt = utcNow,
            };
            context.OptionSetVersions.Add(positionVersion);

            var positionItems = new (string key, string en, string ar, int sort)[]
            {
                ("gk", "Goalkeeper", "حارس مرمى", 0),
                ("def", "Defender", "مدافع", 1),
                ("mid", "Midfielder", "لاعب وسط", 2),
                ("fwd", "Forward", "مهاجم", 3),
            };

            foreach (var item in positionItems)
            {
                context.OptionSetItems.Add(
                    new OptionSetItem
                    {
                        Id = Guid.NewGuid(),
                        TenantId = null,
                        OptionSetVersionId = positionVersion.Id,
                        Key = item.key,
                        LabelEn = item.en,
                        LabelAr = item.ar,
                        SortOrder = item.sort,
                        Status = FieldOptionStatus.Active,
                        CreatedAt = utcNow,
                    }
                );
            }
        }

        await context.SaveChangesAsync(ct);

        // ── 4. CustomField Definitions (Platform-wide Global) ──
        var existingCustomFields = await context
            .CustomFields.IgnoreQueryFilters()
            .Where(f => f.TenantId == null)
            .ToListAsync(ct);

        var fieldSpecs = new DevFieldSpec[]
        {
            new(
                Key: "employee_badge_number",
                EntityTypeKey: "identity.user",
                LabelEn: "Corporate Employee Badge ID",
                LabelAr: "رقم البطاقة المؤسسية للموظف",
                Type: CustomFieldValueType.Text,
                Required: true,
                PlaceholderEn: "e.g. EMP-HQ-2026-001",
                PlaceholderAr: "مثال: EMP-HQ-2026-001",
                Options: null,
                OptionsAr: null,
                SortOrder: 1,
                GroupId: adminDossierGroup?.Id
            ),
            new(
                Key: "executive_department",
                EntityTypeKey: "identity.user",
                LabelEn: "Executive Division / Cost Center",
                LabelAr: "القسم التنفيذي / مركز التكلفة",
                Type: CustomFieldValueType.Text,
                Required: true,
                PlaceholderEn: "e.g. Enterprise Operations & Governance (CC-HQ-4100)",
                PlaceholderAr: "مثال: العمليات التنفيذية والحوكمة (CC-HQ-4100)",
                Options: null,
                OptionsAr: null,
                SortOrder: 2,
                GroupId: adminDossierGroup?.Id
            ),
            new(
                Key: "office_location",
                EntityTypeKey: "identity.user",
                LabelEn: "Office Location / Primary Desk",
                LabelAr: "موقع المكتب / المقر الرئيسي",
                Type: CustomFieldValueType.Text,
                Required: false,
                PlaceholderEn: "e.g. Tower A, Floor 14 — Executive Suite",
                PlaceholderAr: "مثال: البرج أ، الطابق 14 — الجناح التنفيذي",
                Options: null,
                OptionsAr: null,
                SortOrder: 3,
                GroupId: adminDossierGroup?.Id
            ),
            new(
                Key: "emergency_contact",
                EntityTypeKey: "identity.user",
                LabelEn: "Emergency Contact Name & Phone",
                LabelAr: "جهة اتصال الطوارئ ورقم الهاتف",
                Type: CustomFieldValueType.Text,
                Required: false,
                PlaceholderEn: "e.g. Nadia Morgan • +20 100 987 6543",
                PlaceholderAr: "مثال: نادية مورغان • +20 100 987 6543",
                Options: null,
                OptionsAr: null,
                SortOrder: 4,
                GroupId: adminDossierGroup?.Id
            ),
            new(
                Key: "jersey_number",
                EntityTypeKey: "contacts.person",
                LabelEn: "Jersey Number",
                LabelAr: "رقم القميص",
                Type: CustomFieldValueType.Number,
                Required: false,
                PlaceholderEn: "e.g. 10",
                PlaceholderAr: "مثال: 10",
                Options: null,
                OptionsAr: null,
                SortOrder: 1,
                GroupId: athleticGroup?.Id
            ),
            new(
                Key: "playing_position",
                EntityTypeKey: "contacts.person",
                LabelEn: "Playing Position",
                LabelAr: "مركز اللعب",
                Type: CustomFieldValueType.Select,
                Required: false,
                PlaceholderEn: "Select position",
                PlaceholderAr: "اختر المركز",
                Options: "Goalkeeper\nDefender\nMidfielder\nForward",
                OptionsAr: "حارس مرمى\nمدافع\nلاعب وسط\nمهاجم",
                SortOrder: 2,
                GroupId: athleticGroup?.Id
            ),
            new(
                Key: "emergency_contact_phone",
                EntityTypeKey: "contacts.person",
                LabelEn: "Emergency Contact Phone",
                LabelAr: "هاتف الطوارئ",
                Type: CustomFieldValueType.Phone,
                Required: true,
                PlaceholderEn: "+201001234567",
                PlaceholderAr: "+201001234567",
                Options: null,
                OptionsAr: null,
                SortOrder: 3,
                GroupId: medicalGroup?.Id
            ),
            new(
                Key: "floodlights_lux",
                EntityTypeKey: "venue.facility",
                LabelEn: "Floodlights Illuminance (Lux)",
                LabelAr: "شدة الإضاءة بالكشافات",
                Type: CustomFieldValueType.Number,
                Required: false,
                PlaceholderEn: "e.g. 1500",
                PlaceholderAr: "مثال: 1500",
                Options: null,
                OptionsAr: null,
                SortOrder: 1,
                GroupId: facilityGroup?.Id
            ),
            new(
                Key: "wifi_access_available",
                EntityTypeKey: "venue.facility",
                LabelEn: "Public Wi-Fi Available",
                LabelAr: "واي فاي عام متاح",
                Type: CustomFieldValueType.Boolean,
                Required: false,
                PlaceholderEn: null,
                PlaceholderAr: null,
                Options: null,
                OptionsAr: null,
                SortOrder: 2,
                GroupId: facilityGroup?.Id
            ),
            new(
                Key: "sponsorship_category",
                EntityTypeKey: "crm.account",
                LabelEn: "Sponsorship Category",
                LabelAr: "فئة الرعاية",
                Type: CustomFieldValueType.Select,
                Required: false,
                PlaceholderEn: "Select sponsorship tier",
                PlaceholderAr: "اختر فئة الرعاية",
                Options: "Official Partner\nMain Kit Sponsor\nBroadcast Sponsor\nAcademy Partner",
                OptionsAr: "شريك رسمي\nراعي القميص الرئيسي\nراعي البث\nشريك الأكاديمية",
                SortOrder: 1,
                GroupId: crmAccountGroup?.Id
            ),
            new(
                Key: "annual_sponsorship_budget",
                EntityTypeKey: "crm.account",
                LabelEn: "Annual Sponsorship Budget (USD)",
                LabelAr: "ميزانية الرعاية السنوية (دولار)",
                Type: CustomFieldValueType.Number,
                Required: false,
                PlaceholderEn: "e.g. 250000",
                PlaceholderAr: "مثال: 250000",
                Options: null,
                OptionsAr: null,
                SortOrder: 2,
                GroupId: crmAccountGroup?.Id
            ),
            new(
                Key: "preferred_contact_channel",
                EntityTypeKey: "crm.contact",
                LabelEn: "Preferred Contact Channel",
                LabelAr: "قناة التواصل المفضلة",
                Type: CustomFieldValueType.Select,
                Required: false,
                PlaceholderEn: "Select channel",
                PlaceholderAr: "اختر قناة التواصل",
                Options: "WhatsApp\nDirect Email\nExecutive Call\nIn-Person",
                OptionsAr: "واتساب\nبريد إلكتروني مباشر\nمكالمة تنفيذية\nلقاء شخصي",
                SortOrder: 1,
                GroupId: crmContactGroup?.Id
            ),
            new(
                Key: "campaign_source_code",
                EntityTypeKey: "crm.lead",
                LabelEn: "Campaign Source Code",
                LabelAr: "رمز الحملة التسويقية",
                Type: CustomFieldValueType.Text,
                Required: false,
                PlaceholderEn: "e.g. Q4-SPONSOR-SUMMIT",
                PlaceholderAr: "مثال: Q4-SPONSOR-SUMMIT",
                Options: null,
                OptionsAr: null,
                SortOrder: 1,
                GroupId: crmLeadGroup?.Id
            ),
            new(
                Key: "contract_term_months",
                EntityTypeKey: "crm.opportunity",
                LabelEn: "Contract Term (Months)",
                LabelAr: "مدة العقد (بالأشهر)",
                Type: CustomFieldValueType.Number,
                Required: false,
                PlaceholderEn: "e.g. 24",
                PlaceholderAr: "مثال: 24",
                Options: null,
                OptionsAr: null,
                SortOrder: 1,
                GroupId: crmOpportunityGroup?.Id
            ),
            new(
                Key: "board_approval_reference",
                EntityTypeKey: "crm.opportunity",
                LabelEn: "Board Approval Reference",
                LabelAr: "مرجع موافقة مجلس الإدارة",
                Type: CustomFieldValueType.Text,
                Required: false,
                PlaceholderEn: "e.g. BRD-2026-09",
                PlaceholderAr: "مثال: BRD-2026-09",
                Options: null,
                OptionsAr: null,
                SortOrder: 2,
                GroupId: crmOpportunityGroup?.Id
            ),
        };

        var createdFields = new Dictionary<string, CustomField>();

        foreach (var spec in fieldSpecs)
        {
            var cf = existingCustomFields.FirstOrDefault(f =>
                f.EntityTypeKey == spec.EntityTypeKey && f.Key == spec.Key
            );
            if (cf == null)
            {
                cf = new CustomField
                {
                    Id = Guid.NewGuid(),
                    TenantId = null,
                    IsGloballyAvailable = true,
                    EntityTypeKey = spec.EntityTypeKey,
                    Key = spec.Key,
                    LabelEn = spec.LabelEn,
                    LabelAr = spec.LabelAr,
                    PlaceholderEn = spec.PlaceholderEn,
                    PlaceholderAr = spec.PlaceholderAr,
                    ValueType = spec.Type,
                    IsRequired = spec.Required,
                    Options = spec.Options,
                    OptionsAr = spec.OptionsAr,
                    SortOrder = spec.SortOrder,
                    IsActive = true,
                    IsExportable = true,
                    Sensitivity = FieldSensitivity.None,
                    CreatedAt = utcNow,
                };
                context.CustomFields.Add(cf);
            }
            createdFields[$"{spec.EntityTypeKey}:{spec.Key}"] = cf;

            // Also ensure FieldDefinition twin is present
            var existingTwin = await context
                .FieldDefinitions.IgnoreQueryFilters()
                .FirstOrDefaultAsync(
                    d =>
                        d.TenantId == null
                        && d.EntityTypeKey == spec.EntityTypeKey
                        && d.StableKey == spec.Key,
                    ct
                );

            if (existingTwin == null)
            {
                var twin = new FieldDefinition
                {
                    Id = Guid.NewGuid(),
                    TenantId = null,
                    EntityTypeKey = spec.EntityTypeKey,
                    StableKey = spec.Key,
                    LabelEn = spec.LabelEn,
                    LabelAr = spec.LabelAr,
                    IsRequired = spec.Required,
                    IsSearchable = true,
                    IsExportable = true,
                    Sensitivity = FieldSensitivity.None,
                    SortOrder = spec.SortOrder,
                    FieldGroupId = spec.GroupId,
                    Status = FieldDefinitionStatus.Published,
                    IsActive = true,
                    CreatedAt = utcNow,
                };
                context.FieldDefinitions.Add(twin);
            }
        }

        await context.SaveChangesAsync(ct);

        // ── 5. Seed CustomFieldValues for B2B Admins, Test Athletes, Coaches, and Facilities ──
        var existingValues = await context.CustomFieldValues.IgnoreQueryFilters().ToListAsync(ct);

        void EnsureValue(
            Guid? tenantId,
            Guid ownerId,
            string entityTypeKey,
            string fieldKey,
            Action<CustomFieldValue> populate
        )
        {
            var fullKey = $"{entityTypeKey}:{fieldKey}";
            if (!createdFields.TryGetValue(fullKey, out var field))
                return;

            var exists = existingValues.Any(v =>
                v.TenantId == tenantId && v.OwnerEntityId == ownerId && v.CustomFieldId == field.Id
            );

            if (!exists)
            {
                var val = new CustomFieldValue
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    OwnerEntityId = ownerId,
                    EntityTypeKey = entityTypeKey,
                    CustomFieldId = field.Id,
                    CreatedAt = utcNow,
                };
                populate(val);
                context.CustomFieldValues.Add(val);
            }
        }

        // B2B Admins ("identity.user")
        EnsureValue(
            DevSeedConstants.AhlyTenantId,
            DevSeedConstants.AhlySuperAdminId,
            "identity.user",
            "employee_badge_number",
            v => v.ValueText = "EMP-AHLY-1042"
        );
        EnsureValue(
            DevSeedConstants.AhlyTenantId,
            DevSeedConstants.AhlySuperAdminId,
            "identity.user",
            "executive_department",
            v => v.ValueText = "Executive Commercial & Venue Operations"
        );
        EnsureValue(
            DevSeedConstants.AhlyTenantId,
            DevSeedConstants.AhlySuperAdminId,
            "identity.user",
            "office_location",
            v => v.ValueText = "Cairo HQ — Tower A, Floor 4"
        );
        EnsureValue(
            DevSeedConstants.AhlyTenantId,
            DevSeedConstants.AhlySuperAdminId,
            "identity.user",
            "emergency_contact",
            v => v.ValueText = "Nadia Morgan (+20 100 555 8899)"
        );

        EnsureValue(
            DevSeedConstants.CityTenantId,
            DevSeedConstants.CitySuperAdminId,
            "identity.user",
            "employee_badge_number",
            v => v.ValueText = "EMP-CITY-2010"
        );
        EnsureValue(
            DevSeedConstants.CityTenantId,
            DevSeedConstants.CitySuperAdminId,
            "identity.user",
            "executive_department",
            v => v.ValueText = "Multi-Branch Facility Administration"
        );
        EnsureValue(
            DevSeedConstants.CityTenantId,
            DevSeedConstants.CitySuperAdminId,
            "identity.user",
            "office_location",
            v => v.ValueText = "New Cairo Campus — Admin Wing"
        );
        EnsureValue(
            DevSeedConstants.CityTenantId,
            DevSeedConstants.CitySuperAdminId,
            "identity.user",
            "emergency_contact",
            v => v.ValueText = "Karim Hassan (+20 100 777 3322)"
        );

        // Omar Farouk (Athlete at Ahly)
        EnsureValue(
            DevSeedConstants.AhlyTenantId,
            DevSeedConstants.AthleteOmarContactId,
            "contacts.person",
            "jersey_number",
            v => v.ValueNumber = 10
        );
        EnsureValue(
            DevSeedConstants.AhlyTenantId,
            DevSeedConstants.AthleteOmarContactId,
            "contacts.person",
            "playing_position",
            v => v.ValueText = "Forward"
        );
        EnsureValue(
            DevSeedConstants.AhlyTenantId,
            DevSeedConstants.AthleteOmarContactId,
            "contacts.person",
            "emergency_contact_phone",
            v => v.ValueText = "+201009876543"
        );

        // Captain Tarek (Coach at Ahly & City)
        EnsureValue(
            DevSeedConstants.AhlyTenantId,
            DevSeedConstants.CoachTarekContactId,
            "contacts.person",
            "playing_position",
            v => v.ValueText = "Midfielder"
        );
        EnsureValue(
            DevSeedConstants.AhlyTenantId,
            DevSeedConstants.CoachTarekContactId,
            "contacts.person",
            "emergency_contact_phone",
            v => v.ValueText = "+201001122334"
        );

        // Ahly Main Pitch Facility
        EnsureValue(
            DevSeedConstants.AhlyTenantId,
            DevSeedConstants.AhlyMainFacilityId,
            "venue.facility",
            "floodlights_lux",
            v => v.ValueNumber = 1500
        );
        EnsureValue(
            DevSeedConstants.AhlyTenantId,
            DevSeedConstants.AhlyMainFacilityId,
            "venue.facility",
            "wifi_access_available",
            v => v.ValueBoolean = true
        );

        // City Performance Pitch Facility
        EnsureValue(
            DevSeedConstants.CityTenantId,
            DevSeedConstants.CityPitchFacilityId,
            "venue.facility",
            "floodlights_lux",
            v => v.ValueNumber = 1200
        );
        EnsureValue(
            DevSeedConstants.CityTenantId,
            DevSeedConstants.CityPitchFacilityId,
            "venue.facility",
            "wifi_access_available",
            v => v.ValueBoolean = true
        );

        // Falcon Racquet Facility
        EnsureValue(
            DevSeedConstants.FalconTenantId,
            DevSeedConstants.FalconRacquetFacilityId,
            "venue.facility",
            "floodlights_lux",
            v => v.ValueNumber = 1000
        );
        EnsureValue(
            DevSeedConstants.FalconTenantId,
            DevSeedConstants.FalconRacquetFacilityId,
            "venue.facility",
            "wifi_access_available",
            v => v.ValueBoolean = false
        );

        // Arab Contractors FC (Admin, Coach Ahmed Hassan, Main Stadium Facility)
        EnsureValue(
            DevSeedConstants.ArabContractorsTenantId,
            DevSeedConstants.ArabContractorsSuperAdminId,
            "identity.user",
            "emergency_contact",
            v => v.ValueText = "Coach Ahmed Hassan (+20 110 000 0001)"
        );
        EnsureValue(
            DevSeedConstants.ArabContractorsTenantId,
            DevSeedConstants.AcfcCoachAhmedHassanPartyId,
            "contacts.person",
            "playing_position",
            v => v.ValueText = "Midfielder"
        );
        EnsureValue(
            DevSeedConstants.ArabContractorsTenantId,
            DevSeedConstants.ArabContractorsStadiumFacilityId,
            "venue.facility",
            "floodlights_lux",
            v => v.ValueNumber = 1500
        );
        EnsureValue(
            DevSeedConstants.ArabContractorsTenantId,
            DevSeedConstants.ArabContractorsStadiumFacilityId,
            "venue.facility",
            "wifi_access_available",
            v => v.ValueBoolean = true
        );

        await context.SaveChangesAsync(ct);
        logger.LogInformation("✅ CustomFields dev data seeded successfully.");
    }

    private sealed record DevFieldSpec(
        string Key,
        string EntityTypeKey,
        string LabelEn,
        string LabelAr,
        CustomFieldValueType Type,
        bool Required,
        string? PlaceholderEn,
        string? PlaceholderAr,
        string? Options,
        string? OptionsAr,
        int SortOrder,
        Guid? GroupId
    );
}
