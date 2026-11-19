using Core.Infrastructure.Architecture;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Deterministic tenant hierarchy definitions for multi-tenant development environments.
/// </summary>
public partial class IdentityDevDataSeeder
{
    private sealed record TenantSeedDefinition
    {
        public required Guid Id { get; init; }
        public required string Code { get; init; }
        public required string Name { get; init; }
        public required string Description { get; init; }
        public required string Address { get; init; }
        public required string CountryCode { get; init; }
        public required string Timezone { get; init; }
        public required string Currency { get; init; }
        public required string Language { get; init; }
        public required string DateFormat { get; init; }
        public required string EditionName { get; init; }
        public required string CompanyName { get; init; }
        public required string PrimaryColor { get; init; }
        public required string SecondaryColor { get; init; }
        public required string LoginHeadline { get; init; }
        public required string LoginSubtitle { get; init; }
        public required string LogoUrl { get; init; }
        public required string FaviconUrl { get; init; }
        public required string TermsOfServiceUrl { get; init; }
        public required string PrivacyPolicyUrl { get; init; }
        public string IdentityProviderMode { get; init; } = "inherit";
    }

    private static IReadOnlyList<TenantSeedDefinition> GetTenantDefinitions() =>
        [
            new TenantSeedDefinition
            {
                Id = DevSeedConstants.AhlyTenantId,
                Code = "AHLY",
                Name = "Al-Ahly Sports Academy / أكاديمية الأهلي الرياضية",
                Description =
                    "Premier multi-sport academy and Olympic facility operations in Egypt",
                Address = "Gezira Sporting District, Cairo, Egypt",
                CountryCode = "EG",
                Timezone = "Africa/Cairo",
                Currency = "EGP",
                Language = "ar",
                DateFormat = "yyyy-MM-dd",
                EditionName = "Enterprise",
                CompanyName = "Al-Ahly Sporting Club",
                PrimaryColor = "#C4122F",
                SecondaryColor = "#800A1D",
                LoginHeadline = "Al-Ahly Club Sports Platform",
                LoginSubtitle = "Olympic Academy & Facility Operations OS",
                LogoUrl =
                    "https://images.unsplash.com/photo-1541534741688-6078c6bfb5c5?w=200&h=200&fit=crop",
                FaviconUrl =
                    "https://images.unsplash.com/photo-1541534741688-6078c6bfb5c5?w=32&h=32&fit=crop",
                TermsOfServiceUrl = "https://alahlyclub.com/terms",
                PrivacyPolicyUrl = "https://alahlyclub.com/privacy",
            },
            new TenantSeedDefinition
            {
                Id = DevSeedConstants.CityTenantId,
                Code = "CITY",
                Name = "City Football Performance Club",
                Description = "Professional training ground and performance pitch center",
                Address = "Etihad Campus Way, Manchester, UK",
                CountryCode = "GB",
                Timezone = "Europe/London",
                Currency = "GBP",
                Language = "en",
                DateFormat = "dd/MM/yyyy",
                EditionName = "Pro",
                CompanyName = "City Football Group",
                PrimaryColor = "#6CABDD",
                SecondaryColor = "#1C2C5B",
                LoginHeadline = "City Football Training Operations",
                LoginSubtitle = "Elite Player Development & Pitch Booking",
                LogoUrl =
                    "https://images.unsplash.com/photo-1574629810360-7efbbe195018?w=200&h=200&fit=crop",
                FaviconUrl =
                    "https://images.unsplash.com/photo-1574629810360-7efbbe195018?w=32&h=32&fit=crop",
                TermsOfServiceUrl = "https://cityfootball.com/terms",
                PrivacyPolicyUrl = "https://cityfootball.com/privacy",
            },
            new TenantSeedDefinition
            {
                Id = DevSeedConstants.FalconTenantId,
                Code = "FALCON",
                Name = "Desert Falcons Tennis & Padel Club",
                Description =
                    "Premier racquet facility with panoramic padel courts and clay tennis courts",
                Address = "Al Barsha South Sports Boulevard, Dubai, UAE",
                CountryCode = "AE",
                Timezone = "Asia/Dubai",
                Currency = "AED",
                Language = "en",
                DateFormat = "dd-MM-yyyy",
                EditionName = "Ultra",
                CompanyName = "Desert Falcons Racquet Club",
                PrimaryColor = "#E5A93C",
                SecondaryColor = "#1E293B",
                LoginHeadline = "Desert Falcons Racquet Performance",
                LoginSubtitle = "Premier Padel & Tennis Scheduling",
                LogoUrl =
                    "https://images.unsplash.com/photo-1554068865-24cecd4e34b8?w=200&h=200&fit=crop",
                FaviconUrl =
                    "https://images.unsplash.com/photo-1554068865-24cecd4e34b8?w=32&h=32&fit=crop",
                TermsOfServiceUrl = "https://desertfalcons.ae/terms",
                PrivacyPolicyUrl = "https://desertfalcons.ae/privacy",
                IdentityProviderMode = "custom",
            },
            new TenantSeedDefinition
            {
                Id = DevSeedConstants.ApexTenantId,
                Code = "APEX",
                Name = "Apex Aquatics & Fitness Complex",
                Description =
                    "Olympic indoor aquatic center, recovery suites, and fitness gymnasium",
                Address = "100 Champions Way, Austin, TX, USA",
                CountryCode = "US",
                Timezone = "America/Chicago",
                Currency = "USD",
                Language = "en",
                DateFormat = "MM/dd/yyyy",
                EditionName = "Pro",
                CompanyName = "Apex Aquatics & Fitness",
                PrimaryColor = "#0D9488",
                SecondaryColor = "#111827",
                LoginHeadline = "Apex Aquatics Center",
                LoginSubtitle = "State-of-the-art Aquatics & Wellness",
                LogoUrl =
                    "https://images.unsplash.com/photo-1519315901367-f34ff9154487?w=200&h=200&fit=crop",
                FaviconUrl =
                    "https://images.unsplash.com/photo-1519315901367-f34ff9154487?w=32&h=32&fit=crop",
                TermsOfServiceUrl = "https://apexcomplex.com/terms",
                PrivacyPolicyUrl = "https://apexcomplex.com/privacy",
            },
            new TenantSeedDefinition
            {
                Id = DevSeedConstants.CommunityTenantId,
                Code = "COMMUNITY",
                Name = "Community Youth Sports Hub",
                Description = "Grassroots youth sports charity and athletic talent development",
                Address = "Community Park Road, Alexandria, Egypt",
                CountryCode = "EG",
                Timezone = "Africa/Cairo",
                Currency = "EGP",
                Language = "ar",
                DateFormat = "yyyy-MM-dd",
                EditionName = "Free",
                CompanyName = "Alexandria Youth Community",
                PrimaryColor = "#16A34A",
                SecondaryColor = "#14532D",
                LoginHeadline = "Community Youth Sports",
                LoginSubtitle = "Empowering the Next Generation of Athletes",
                LogoUrl =
                    "https://images.unsplash.com/photo-1517649763962-0c623266ddc0?w=200&h=200&fit=crop",
                FaviconUrl =
                    "https://images.unsplash.com/photo-1517649763962-0c623266ddc0?w=32&h=32&fit=crop",
                TermsOfServiceUrl = "https://communitysports.org/terms",
                PrivacyPolicyUrl = "https://communitysports.org/privacy",
            },
            new TenantSeedDefinition
            {
                Id = DevSeedConstants.ArabContractorsTenantId,
                Code = "ACFC",
                Name = "Arab Contractors FC / نادي المقاولون العرب",
                Description =
                    "Arab Contractors Sporting Club (El-Mokawloon El-Arab) — Premier multi-sport club and football academy in Cairo, Egypt",
                Address =
                    "Othman Ahmed Othman Stadium, El-Gabal El-Akhdar, Nasr City, Cairo, Egypt",
                CountryCode = "EG",
                Timezone = "Africa/Cairo",
                Currency = "EGP",
                Language = "ar",
                DateFormat = "yyyy-MM-dd",
                EditionName = "Enterprise",
                CompanyName = "Arab Contractors FC (نادي المقاولون العرب)",
                PrimaryColor = "#FACC15",
                SecondaryColor = "#111827",
                LoginHeadline = "Arab Contractors FC Operations",
                LoginSubtitle = "نادي المقاولون العرب • Football Academy & Stadium Operations OS",
                LogoUrl =
                    "https://encrypted-tbn0.gstatic.com/images?q=tbn:ANd9GcTKNO2YJAHPQRSoUjwD_gpvhZvFJ4FKF9YmVC480jvRuA&s=10",
                FaviconUrl =
                    "https://encrypted-tbn0.gstatic.com/images?q=tbn:ANd9GcTKNO2YJAHPQRSoUjwD_gpvhZvFJ4FKF9YmVC480jvRuA&s=10",
                TermsOfServiceUrl = "https://arabcontractorsfc.com/terms",
                PrivacyPolicyUrl = "https://arabcontractorsfc.com/privacy",
            },
        ];
}
